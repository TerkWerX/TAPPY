using Tappy.Core.Execution;
using Tappy.Core.Input;
using Tappy.Core.Models;

namespace Tappy.App.Runtime;

public sealed partial class DeviceAwareControllerRuntime
{
    private System.Threading.Timer? _gestureTimer;

    internal void InstallGestures(GestureRule[] rules, ChordHub hub)
    {
        lock (_gate)
        {
            if (_disposed || !_isRehearsal || _session.Retention is not null ||
                (_session.Confirmed is { } current &&
                 _engine.InputStates.GetPressedControls(new ControllerSessionId(current.SessionId)).Count != 0))
            { throw new InvalidOperationException("Release all controls and enter Rehearsal before changing gestures."); }
            _engine.ConfigureGestures(rules, hub);
        }
    }

    internal string? GestureControl(string physicalId, bool requireMapping = false, bool held = false)
    {
        lock (_gate)
        {
            if (_session.Confirmed is not { IsAmbiguous: false } device ||
                FindEditableController(device.PersistentId) is not { } profile ||
                AssignmentReportLocked(physicalId) is not { } report) { return null; }
            var key = new ControlId(report);
            if (key.Value.StartsWith("combination:", StringComparison.Ordinal) ||
                profile.BankControls.Any(b => b.ControlId == key) ||
                profile.Combinations.Any(c => c.Members.Contains(key))) { return null; }
            if (requireMapping && !profile.Layers.Any(l => l.Id == profile.ActiveLayerId &&
                l.Bindings.Any(b => b.ControlId == key && b.Enabled && (!held || ControlCombination.RequiresHold(b))))) { return null; }
            return key.Value;
        }
    }

    internal void SetHoldLimit(int seconds)
    {
        lock (_gate)
        {
            _engine.MaximumHoldSeconds = seconds;
            if (_engine.NeedsGestureTick) ScheduleGestureTickLocked();
        }
    }

    private void ScheduleGestureTickLocked()
    {
        _gestureTimer ??= new System.Threading.Timer(_ => TickGestureTimer());
        _gestureTimer.Change(15, System.Threading.Timeout.Infinite);
    }

    private void TickGestureTimer()
    {
        try
        {
            MappingResult? result;
            bool changed;
            lock (_gate)
            {
                if (_disposed || _session.Confirmed is null || _session.Locked || _session.Suspended ||
                    _outputSafetyNeedsAttention || IsProtectedKeyboard(_session.Confirmed)) { return; }
                var previous = _engine.GestureStatus;
                result = _engine.TickGestures();
                if (_engine.RehearsalMode) _isRehearsal = true;
                changed = previous != _engine.GestureStatus;
                if (result?.Disposition == MappingDisposition.OutputFailed)
                {
                    _outputSafetyNeedsAttention = true;
                    _isRehearsal = true;
                    RecordCleanupResultLocked(OutputOwnership.SetRehearsalMode(true));
                }
                else if (_engine.NeedsGestureTick) { ScheduleGestureTickLocked(); }
            }
            if (result?.Disposition == MappingDisposition.OutputFailed) { RaiseOutputSafetyFailureState(); }
            else if (changed || result is not null) { RaiseState(status: result?.Message); }
        }
        catch (Exception error) { Provider_OnFaulted(this, error); }
    }
}
