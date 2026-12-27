using Tappy.Core.Models;
using Tappy.Core.Profiles;
using Tappy.Windows.Profiles;

namespace Tappy.App.Runtime;

public sealed partial class DeviceAwareControllerRuntime
{
    internal Func<Task>? BeforeProfileWrite { set => _profiles.BeforeWrite = value; }
    private bool _restoring;

    private static string PrepareProfile(TappyProfile profile, string loadStatus)
    {
        foreach (var binding in profile.Controllers.SelectMany(c => c.Layers).SelectMany(l => l.Bindings))
        {
            var issue = SequenceLimits.Validate(binding.PressSequence.Mode,
                binding.PressSequence.Steps.Select(s => (s.Type, s.DurationMs, s.Value.Length))) ??
                SequenceLimits.Validate(binding.ReleaseSequence.Mode,
                    binding.ReleaseSequence.Steps.Select(s => (s.Type, s.DurationMs, s.Value.Length)));
            if (issue is null) { continue; }
            binding.Enabled = false;
            loadStatus = $"Saved assignment disabled. {issue} Review it before enabling output.";
        }
        EnforceAvailableSourceModes(profile);
        return loadStatus;
    }

    internal Task<IReadOnlyList<ProfileVersion>> HistoryAsync() => _profiles.HistoryAsync();

    internal Task<RuntimeOperation> RestoreAsync(ProfileVersion version) =>
        _profiles.RestoreAsync(commit => RestoreCoreAsync(version, commit));

    private async Task<RuntimeOperation> RestoreCoreAsync(ProfileVersion version,
        CommitRestore commit)
    {
        try
        {
            var restored = version.Snapshot.ToEditableProfile();
            restored.RememberedReconnectPersistentId = null;
            var message = PrepareProfile(restored, "Profile restored in Rehearsal. Identify and confirm the controller again.");
            var snapshot = restored.CreateSnapshot();
            lock (_gate)
            {
                if (!_profileLoaded || _disposed || _session.Suspended || _session.Locked)
                { return RuntimeOperation.Failed("This profile is unavailable for restoration."); }
                _restoring = true;
            }
            if (!EmergencyStop("profile restore").Succeeded)
            { return RuntimeOperation.Failed("Restore canceled because output cleanup failed."); }

            // Preserve unsaved work as a rollback point before replacing the primary.
            TappyProfileSnapshot before;
            lock (_gate) { before = _editableProfile.CreateSnapshot(); }
            await commit(before, snapshot).ConfigureAwait(false);
            lock (_gate)
            {
                if (_disposed) { return RuntimeOperation.Ok("Profile restored on disk during shutdown."); }
                _editableProfile = restored;
                _observedControls.Clear();
                _controlLabels.Clear();
                _confirmationGeneration++;
                if (!RecordCleanupResultLocked(OutputOwnership.SetProfile(snapshot)))
                { return RuntimeOperation.Failed("Profile restored. Restart before enabling output."); }
            }
            RaiseState(status: message, mappingStatus: message);
            return RuntimeOperation.Ok(message);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        { return RuntimeOperation.Failed("Restore failed. Check profile access and try again. " + error.Message); }
        finally
        {
            lock (_gate) { _restoring = false; }
        }
    }

    internal Task ExportBackupAsync(string path)
    {
        TappyProfileSnapshot snapshot;
        lock (_gate)
        {
            if (_disposed || !_profileLoaded || _restoring)
            { throw new InvalidOperationException("Wait until the slot has finished loading or restoring."); }
            snapshot = _editableProfile.CreateSnapshot();
        }
        return SlotBackup.WriteAsync(path, snapshot);
    }
}
