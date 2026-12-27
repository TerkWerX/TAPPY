using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using Tappy.Core.Abstractions;
using Tappy.Core.Models;
using Tappy.Core.Profiles;

namespace Tappy.Windows.Profiles;

public enum ProfileRecoveryState
{
    Primary,
    LastKnownGood,
    History,
}

public sealed record ProfileLoadResult(
    TappyProfileSnapshot Snapshot,
    ProfileRecoveryState RecoveryState,
    string? QuarantinedFileName);

/// <summary>
/// Stores immutable Core snapshots using same-directory atomic replacement. The
/// serialized byte snapshot is created before asynchronous file work begins, so the
/// store never revisits shared mutable profile state while writing.
/// </summary>
public sealed partial class AtomicProfileStore : IProfileStore
{
    internal Action? BeforeCommit { get; init; }
    public const string DefaultProfileId = "default";
    private readonly string _rootDirectory;
    private readonly string _quarantineDirectory;
    private readonly ProfileSerializer _serializer;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _profileLocks =
        new(StringComparer.OrdinalIgnoreCase);

    public AtomicProfileStore(string? rootDirectory = null, ProfileSerializer? serializer = null)
    {
        _rootDirectory = Path.GetFullPath(rootDirectory ?? ProductIdentity.LocalDataRoot);
        _quarantineDirectory = Path.Combine(_rootDirectory, "quarantine");
        _serializer = serializer ?? new ProfileSerializer();
    }

    public string RootDirectory => _rootDirectory;

    public async ValueTask<TappyProfileSnapshot> LoadAsync(
        CancellationToken cancellationToken = default) =>
        await LoadAsync(DefaultProfileId, cancellationToken).ConfigureAwait(false);

    public ValueTask SaveAsync(
        TappyProfileSnapshot snapshot,
        CancellationToken cancellationToken = default) =>
        new(SaveAsync(DefaultProfileId, snapshot, cancellationToken));

    public Task SaveAsync(
        string profileId,
        TappyProfile profile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return SaveAsync(profileId, profile.CreateSnapshot(), cancellationToken);
    }

    public Task SaveAsync(
        string profileId,
        TappyProfileSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var normalizedId = NormalizeProfileId(profileId);
        var serializedSnapshot = Encoding.UTF8.GetBytes(_serializer.Serialize(snapshot));
        return SaveSerializedSnapshotAsync(normalizedId, serializedSnapshot, cancellationToken);
    }

    public async Task<TappyProfileSnapshot> LoadAsync(
        string profileId,
        CancellationToken cancellationToken = default) =>
        (await LoadWithRecoveryAsync(profileId, cancellationToken).ConfigureAwait(false)).Snapshot;

    public async Task<ProfileLoadResult> LoadWithRecoveryAsync(
        string profileId,
        CancellationToken cancellationToken = default)
    {
        var normalizedId = NormalizeProfileId(profileId);
        var profileLock = _profileLocks.GetOrAdd(normalizedId, static _ => new SemaphoreSlim(1, 1));
        await profileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var primaryPath = GetProfilePathCore(normalizedId);
            var lastKnownGoodPath = GetLastKnownGoodPathCore(normalizedId);
            string? quarantine = null;
            foreach (var (path, state) in new[]
            {
                (primaryPath, ProfileRecoveryState.Primary),
                (lastKnownGoodPath, ProfileRecoveryState.LastKnownGood)
            })
            {
                if (!File.Exists(path)) { continue; }
                try
                {
                    var snapshot = await ReadSnapshotAsync(path, cancellationToken).ConfigureAwait(false);
                    return new ProfileLoadResult(snapshot, state, quarantine);
                }
                catch (InvalidDataException e) when (e.InnerException is not NotSupportedException)
                {
                    var kind = state == ProfileRecoveryState.Primary ? "primary" : "last-known-good";
                    var moved = Quarantine(path, normalizedId, kind);
                    quarantine ??= moved;
                }
            }

            // Only committed archives are eligible. A flushed .tmp may belong to an aborted save.
            var damaged = quarantine is not null;
            foreach (var version in Versions(normalizedId).Take(HistoryLimit))
            {
                try
                {
                    var snapshot = await ReadSnapshotAsync(version, cancellationToken).ConfigureAwait(false);
                    return new ProfileLoadResult(snapshot, ProfileRecoveryState.History, quarantine);
                }
                catch (InvalidDataException e) when (e.InnerException is not NotSupportedException) { damaged = true; }
            }
            if (damaged) { throw new InvalidDataException("No readable profile copy remains. Restore a trusted backup."); }
            throw new FileNotFoundException("The Tappy profile does not exist.", primaryPath);
        }
        finally
        {
            profileLock.Release();
        }
    }

    public string GetProfilePath(string profileId) =>
        GetProfilePathCore(NormalizeProfileId(profileId));

    public string GetLastKnownGoodPath(string profileId) =>
        GetLastKnownGoodPathCore(NormalizeProfileId(profileId));

    private async Task SaveSerializedSnapshotAsync(
        string normalizedId,
        byte[] serializedSnapshot,
        CancellationToken cancellationToken)
    {
        var profileLock = _profileLocks.GetOrAdd(normalizedId, static _ => new SemaphoreSlim(1, 1));
        await profileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        string? temporaryPath = null;
        try
        {
            Directory.CreateDirectory(_rootDirectory);
            var primaryPath = GetProfilePathCore(normalizedId);
            var lastKnownGoodPath = GetLastKnownGoodPathCore(normalizedId);
            temporaryPath = Path.Combine(
                _rootDirectory,
                $".{normalizedId}.{Guid.NewGuid():N}.tmp");

            await using (var stream = new FileStream(
                             temporaryPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 16 * 1024,
                             FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await stream.WriteAsync(serializedSnapshot, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(primaryPath))
            {
                var previous = await File.ReadAllBytesAsync(primaryPath, cancellationToken).ConfigureAwait(false);
                if (previous.AsSpan().SequenceEqual(serializedSnapshot) && File.Exists(lastKnownGoodPath)) { return; }
                // A damaged primary must never displace a valid fallback during a save.
                _ = await ReadSnapshotAsync(primaryPath, cancellationToken).ConfigureAwait(false);
                if (File.Exists(lastKnownGoodPath))
                {
                    try { _ = await ReadSnapshotAsync(lastKnownGoodPath, cancellationToken).ConfigureAwait(false); }
                    catch (InvalidDataException e) when (e.InnerException is not NotSupportedException)
                    { Quarantine(lastKnownGoodPath, normalizedId, "last-known-good"); }
                }
                await ArchiveAsync(normalizedId, previous, cancellationToken).ConfigureAwait(false);
                BeforeCommit?.Invoke();
                cancellationToken.ThrowIfCancellationRequested();
                File.Replace(temporaryPath, primaryPath, lastKnownGoodPath, ignoreMetadataErrors: true);
            }
            else
            {
                BeforeCommit?.Invoke();
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporaryPath, primaryPath);
                if (!File.Exists(lastKnownGoodPath)) { File.Copy(primaryPath, lastKnownGoodPath); }
            }

            temporaryPath = null;
        }
        finally
        {
            try
            {
                if (temporaryPath is not null) { File.Delete(temporaryPath); }
            }
            finally { profileLock.Release(); }
        }
    }

    private async Task<TappyProfileSnapshot> ReadSnapshotAsync(
        string path,
        CancellationToken cancellationToken)
    {
        try
        {
            var json = await File.ReadAllTextAsync(path, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
            return _serializer.Deserialize(json);
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception exception) when (exception is DecoderFallbackException or
            NotSupportedException or
            ArgumentException or
            FormatException or
            OverflowException)
        {
            throw new InvalidDataException("The Tappy profile could not be decoded.", exception);
        }
    }

    private string Quarantine(string path, string normalizedId, string kind)
    {
        Directory.CreateDirectory(_quarantineDirectory);
        var fileName = $"{normalizedId}.{kind}.{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}.{Guid.NewGuid():N}.corrupt";
        File.Move(path, Path.Combine(_quarantineDirectory, fileName));
        return fileName;
    }

    private string GetProfilePathCore(string normalizedId) =>
        Path.Combine(_rootDirectory, normalizedId + ProductIdentity.ProfileExtension);

    private string GetLastKnownGoodPathCore(string normalizedId) =>
        GetProfilePathCore(normalizedId) + ".lkg";

    private static string NormalizeProfileId(string profileId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        var normalized = profileId.EndsWith(ProductIdentity.ProfileExtension, StringComparison.OrdinalIgnoreCase)
            ? profileId[..^ProductIdentity.ProfileExtension.Length]
            : profileId;
        if (!ProfileIdRegex().IsMatch(normalized))
        {
            throw new ArgumentException(
                "A profile id must begin with a letter or digit and contain only letters, digits, '.', '-', or '_'.",
                nameof(profileId));
        }

        return normalized;
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex ProfileIdRegex();
}
