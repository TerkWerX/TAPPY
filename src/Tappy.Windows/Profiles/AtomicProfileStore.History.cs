using Tappy.Core.Profiles;

namespace Tappy.Windows.Profiles;

public sealed record ProfileVersion(DateTime SavedUtc, TappyProfileSnapshot Snapshot)
{
    public int BankCount => Snapshot.Controllers.Sum(c => c.Layers.Count);
    public int AssignmentCount => Snapshot.Controllers.Sum(c => c.BankControls.Count +
        c.Layers.Sum(layer => layer.Bindings.Count));
}

public sealed partial class AtomicProfileStore
{
    private const int HistoryLimit = 20;
    private string HistoryFolder(string id) => Path.Combine(_rootDirectory, "history", id);

    private IEnumerable<string> Versions(string id)
    {
        var folder = HistoryFolder(id);
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.version").Where(path =>
                System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path), @"^[0-9]{19}-[a-f0-9]{32}\.version$"))
                .OrderDescending(StringComparer.Ordinal)
            : [];
    }

    private async Task ArchiveAsync(string id, byte[] previous, CancellationToken token)
    {
        var folder = HistoryFolder(id);
        Directory.CreateDirectory(folder);
        var latest = Versions(id).FirstOrDefault();
        if (latest is not null && previous.AsSpan().SequenceEqual(File.ReadAllBytes(latest))) { return; }
        var path = Path.Combine(folder, $"{DateTime.UtcNow.Ticks:D19}-{Guid.NewGuid():N}.version");
        var temporary = path + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporary, previous, token).ConfigureAwait(false);
            File.Move(temporary, path);
        }
        finally { File.Delete(temporary); }
        foreach (var expired in Versions(id).Skip(HistoryLimit)) { File.Delete(expired); }
    }

    public async Task<IReadOnlyList<ProfileVersion>> HistoryAsync(string profileId, CancellationToken token = default)
    {
        var id = NormalizeProfileId(profileId);
        var gate = _profileLocks.GetOrAdd(id, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            List<ProfileVersion> result = [];
            foreach (var path in Versions(id).Take(HistoryLimit))
            {
                try
                {
                    var snapshot = await ReadSnapshotAsync(path, token).ConfigureAwait(false);
                    result.Add(new ProfileVersion(File.GetLastWriteTimeUtc(path), snapshot));
                }
                catch (InvalidDataException) { /* Skip a damaged version without hiding older valid copies. */ }
            }
            return result;
        }
        finally { gate.Release(); }
    }
}
