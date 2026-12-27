using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Profiles;

namespace Tappy.Core.Execution;

public sealed partial class MappingEngine
{
    private ChordHub _chords = new();
    private GestureRule[] _rules = [];
    private readonly Dictionary<ControllerSessionId, GestureState> _gestures = [];

    private sealed class Stroke(ControlSignal input, GestureRule[] rules, long start)
    {
        internal readonly ControlSignal Input = input;
        internal readonly GestureRule[] Rules = rules;
        internal long Start = start;
        internal bool Waiting;
        internal bool Second;
        internal bool Committed;
        internal GestureRule? Find(GestureKind kind) => Rules.FirstOrDefault(r => r.Kind == kind);
    }

    private sealed class GestureState(string bank)
    {
        internal readonly string Bank = bank;
        internal readonly Dictionary<ControlId, Stroke> Strokes = [];
        internal readonly HashSet<ControlId> Toggles = [];
        internal GestureRule? Overlay;
        internal string? OneShot;
        internal GestureRule[] Leaders = [];
        internal ControlSignal? LeaderPress;
        internal int TokenIndex;
        internal long? LeaderStart;
        internal readonly HashSet<ControlId> Consumed = [];
        internal readonly Dictionary<ControlId, (ControlSignal Input, ChordHub.Ticket Ticket)> Chords = [];
    }

    public void ConfigureGestures(IEnumerable<GestureRule> rules, ChordHub? hub = null)
    {
        var supplied = rules.ToArray();
        GestureRule.Validate(supplied);
        var copy = supplied.Select(r => r with { Tokens = r.Tokens?.ToArray() }).ToArray();
        lock (_gate)
        {
            if (!_rehearsalMode || _activePresses.Count != 0)
            { throw new InvalidOperationException("Enter Rehearsal and release all controls before editing gestures."); }
            CancelGestures();
            if (hub is not null) { _chords = hub; }
            _rules = copy;
        }
    }

    private void CancelGestures(ControllerSessionId? session = null)
    {
        if (_rules.Length > 0)
        {
            foreach (var (key, controller) in _connected)
            {
                if ((session is null || key == session) && controller.Identity.PersistentId is { } device)
                { _chords.Cancel(device.Value); }
            }
        }
        if (session is { } id) { _gestures.Remove(id); }
        else { _gestures.Clear(); }
    }

    private bool Due(long now, long start, int ms) =>
        (decimal)(now - start) * 1000 >= (decimal)ms * _clock.TimestampFrequency;

    private static MappingResult Pending(string message = "Gesture pending.") =>
        Result(MappingDisposition.Tracked, message);

    private MappingResult Pulse(ControllerSessionId id, ControlSignal signal, string layer, string target)
    {
        // Use a private press identity so a gesture cannot release a physically held target.
        var virtualKey = new ControlId($"gesture:{++_executionSequence}");
        var press = ProcessPress(id, signal with { ControlId = virtualKey }, layer, new ControlId(target));
        var release = ProcessRelease(id, virtualKey, press.Disposition == MappingDisposition.OutputFailed);
        return release.Disposition == MappingDisposition.OutputFailed ? release : press;
    }

    private static string TapTarget(Stroke stroke) =>
        stroke.Find(GestureKind.Tap)?.Target ?? stroke.Input.ControlId.Value;

    private MappingResult? Advance(ControllerSessionId id, GestureState state, long now)
    {
        MappingResult? result = null;
        if (state.LeaderStart is { } start && Due(now, start, 750)) { EndLeader(state); }
        foreach (var key in state.Chords.Keys.ToArray())
        {
            result = ResolveChord(id, state, key, now, release: false) ?? result;
            if (result?.Disposition == MappingDisposition.OutputFailed) { return result; }
        }
        foreach (var (key, stroke) in state.Strokes.ToArray())
        {
            if (stroke.Committed) { continue; }
            if (stroke.Waiting)
            {
                if (!Due(now, stroke.Start, 250)) { continue; }
                state.Strokes.Remove(key);
                result = Pulse(id, stroke.Input, state.Bank, TapTarget(stroke));
            }
            else if (stroke.Find(GestureKind.DualRole) is { } dual && Due(now, stroke.Start, 200))
            {
                stroke.Committed = true;
                state.Overlay = dual;
            }
            else if (stroke.Find(GestureKind.Long) is { } hold && Due(now, stroke.Start, 500))
            {
                stroke.Committed = true;
                result = Pulse(id, stroke.Input, state.Bank, hold.Target);
            }
            if (result?.Disposition == MappingDisposition.OutputFailed) { return result; }
        }
        return result;
    }

    public MappingResult? TickGestures()
    {
        lock (_gate)
        {
            MappingResult? result = null;
            if (MaximumHoldSeconds > 0 && !_rehearsalMode && _activePresses.Values.Any(p =>
                _clock.GetTimestamp() - p.Started >= (long)MaximumHoldSeconds * _clock.TimestampFrequency))
            {
                var cleanup = SetRehearsalMode(true);
                return Result(cleanup.OutputReleaseSucceeded ? MappingDisposition.Rehearsal : MappingDisposition.OutputFailed,
                    "Hold timeout. Output stopped. Release all controls.");
            }
            foreach (var (id, state) in _gestures)
            {
                if (!Activation.IsActive(id)) { continue; }
                result = Advance(id, state, _clock.GetTimestamp()) ?? result;
                if (result?.Disposition == MappingDisposition.OutputFailed) { break; }
            }
            return result;
        }
    }

    private static bool Reserved(ControllerProfileSnapshot controller, ControlId key) =>
        controller.BankControls.Any(b => b.ControlId == key) ||
        controller.Combinations.Any(c => c.Members.Contains(key));

    private MappingResult? ProcessGesture(ControllerSessionId id, ControlSignal signal, string? pressedBank)
    {
        if (_rules.Length == 0 || !_connected.TryGetValue(id, out var controller) ||
            controller.SourceMode.Effective == EffectiveSourceMode.NeedsAttention ||
            controller.Identity.PersistentId is not { } persistent ||
            controller.Identity.Confidence is ControllerIdentityConfidence.Ambiguous or ControllerIdentityConfidence.SessionOnly)
        { return null; }
        if (signal.IsCleanup)
        {
            if (!_gestures.ContainsKey(id)) { return null; }
            CancelGestures(id);
            var released = ReleaseControllerOutputs(id, "gesture-cleanup");
            return released.OutputReleaseSucceeded ? Pending("Gesture cleanup.") :
                Result(MappingDisposition.OutputFailed, "A gesture release failed.");
        }
        var device = persistent.Value;
        var bank = pressedBank ?? _activeLayers.GetValueOrDefault(id, controller.ActiveLayerId);
        if (_gestures.TryGetValue(id, out var pending) && pending.Bank != bank)
        {
            if (pressedBank != null && pending.Strokes.Count == 0 && pending.Chords.Count == 0 && pending.Toggles.Count == 0 &&
                pending.Consumed.Count == 0 && pending.LeaderPress == null && pending.Overlay == null && pending.OneShot == null)
                _gestures.Remove(id);
            else bank = pending.Bank;
        }
        if (!_gestures.TryGetValue(id, out var state))
        {
            if (!_rules.Any(r => (r.Device == device && r.Bank == bank) ||
                (r.IsChord && r.PartnerDevice == device && r.PartnerBank == bank))) { return null; }
            _gestures[id] = state = new GestureState(bank);
        }
        var key = signal.ControlId;
        var now = _clock.GetTimestamp();
        var due = Advance(id, state, now);
        if (due?.Disposition == MappingDisposition.OutputFailed) { return due; }
        if (signal.Kind == ControlSignalKind.Release)
        {
            if (state.Consumed.Remove(key))
            {
                if (state.LeaderPress?.ControlId == key && state.LeaderStart is null) { state.LeaderStart = now; }
                return Pending("Leader input released.");
            }
            if (state.Chords.ContainsKey(key))
            {
                var resolution = ResolveChord(id, state, key, now, release: true);
                if (resolution is not null) { return resolution; }
            }
            if (state.Toggles.Contains(key)) { return Pending("Toggle remains active."); }
            if (!state.Strokes.TryGetValue(key, out var stroke)) { return null; }
            if (state.Overlay?.Source == key.Value) { state.Overlay = null; }
            if (!stroke.Committed && !stroke.Second && stroke.Find(GestureKind.Double) is not null)
            {
                stroke.Waiting = true;
                stroke.Start = now;
                return Pending("Waiting for a second tap.");
            }
            state.Strokes.Remove(key);
            if (stroke.Committed) { return due ?? Pending("Gesture finished."); }
            var target = stroke.Second ? stroke.Find(GestureKind.Double)!.Target : TapTarget(stroke);
            return Pulse(id, stroke.Input, bank, target);
        }

        if (state.Toggles.Remove(key)) { EndLeader(state); return ProcessRelease(id, key, false); }
        if (Reserved(controller, key)) { EndLeader(state); return null; }
        if (state.LeaderPress is { } leader)
        {
            if (state.LeaderStart is not null)
            {
                var matches = state.Leaders.Where(r => r.Tokens![state.TokenIndex] == key.Value).ToArray();
                if (matches.Length != 0)
                {
                    state.Consumed.Add(key);
                    state.TokenIndex++;
                    state.Leaders = matches;
                    var winner = matches.FirstOrDefault(r => r.Tokens!.Length == state.TokenIndex);
                    if (winner is null) { return Pending("Next leader step."); }
                    EndLeader(state);
                    return Pulse(id, leader, bank, winner.Target);
                }
            }
            // A mismatch drops the leader only. Unrelated controls keep their usual meaning.
            EndLeader(state);
        }
        if (state.Strokes.TryGetValue(key, out var previous) && previous.Waiting)
        {
            previous.Waiting = false;
            previous.Second = true;
            previous.Start = now;
            return Pending();
        }
        foreach (var held in state.Strokes.Values)
        {
            if (!held.Committed && held.Find(GestureKind.DualRole) is { } dual)
            {
                held.Committed = true;
                state.Overlay = dual;
            }
        }
        if ((state.Overlay?.Target ?? state.OneShot) is { } temporary)
        {
            state.OneShot = null;
            return ProcessPress(id, signal, temporary);
        }
        var chord = _rules.FirstOrDefault(r => r.IsChord &&
            ((r.Device == device && r.Bank == bank && r.Source == key.Value) ||
             (r.PartnerDevice == device && r.PartnerBank == bank && r.Tokens![0] == key.Value)));
        if (chord is not null)
        {
            if (state.Chords.Remove(key, out var prior))
            {
                _chords.Abandon(prior.Ticket);
                return chord.Kind == GestureKind.Consuming ? Pending("Ambiguous chord cancelled.") : null;
            }
            var ticket = _chords.Join(chord, chord.Device == device, now, _clock.TimestampFrequency, _rehearsalMode);
            state.Chords[key] = (signal, ticket);
            return chord.Kind == GestureKind.Consuming ? Pending("Chord window: 60 ms.") : null;
        }
        var rules = _rules.Where(r => r.Device == device && r.Bank == bank && r.Source == key.Value).ToArray();
        if (rules.Length == 0) { return null; }
        var first = rules[0];
        if (first.Kind == GestureKind.Leader)
        {
            state.LeaderPress = signal;
            state.Leaders = rules;
            state.Consumed.Add(key);
            return Pending("Release the leader to begin the sequence.");
        }
        if (first.Kind == GestureKind.Toggle)
        {
            var binding = controller.FindLayer(bank)?.FindBinding(new ControlId(first.Target));
            if (binding is null || !binding.Enabled ||
                (binding.PressAction.Mode != KeyboardActionMode.HoldUntilRelease &&
                (binding.PressSequence.IsEmpty || binding.PressSequence.Mode == ControllerActionSequenceMode.RunOnce)))
            { return Result(MappingDisposition.SourceNeedsAttention, "Toggle requires an enabled held assignment."); }
            var press = ProcessPress(id, signal, bank, new ControlId(first.Target));
            if (_activePresses.ContainsKey((id, key))) { state.Toggles.Add(key); }
            return press;
        }
        var next = new Stroke(signal, rules, now);
        state.Strokes.Add(key, next);
        if (first.IsBank)
        {
            if (controller.FindLayer(first.Target) is null)
            {
                state.Strokes.Remove(key);
                return Pending("Temporary bank unavailable.");
            }
            if (first.Kind == GestureKind.Momentary) { next.Committed = true; state.Overlay = first; }
            if (first.Kind == GestureKind.OneShot) { next.Committed = true; state.OneShot = first.Target; }
        }
        return Pending();
    }

    private MappingResult? ResolveChord(ControllerSessionId id, GestureState state, ControlId key, long now, bool release)
    {
        var (input, ticket) = state.Chords[key];
        var outcome = _chords.Check(ticket, release, Due(now, ticket.Timestamp, 60));
        var consuming = ticket.Rule.Kind == GestureKind.Consuming;
        if (outcome == ChordHub.Outcome.Pending) { return consuming && release ? Pending() : null; }
        state.Chords.Remove(key);
        if (outcome == ChordHub.Outcome.Fire)
        {
            // Additive controls still require their original release, even on the winning edge.
            if (!consuming && release)
            {
                var original = ProcessRelease(id, key, false);
                if (original.Disposition == MappingDisposition.OutputFailed) { return original; }
            }
            return Pulse(id, input, state.Bank, ticket.Rule.Target);
        }
        if (!consuming) { return null; }
        if (outcome != ChordHub.Outcome.Solo) { return Pending("Chord consumed or cancelled."); }
        var press = ProcessPress(id, input, state.Bank);
        if (!release) { return press; }
        var end = ProcessRelease(id, key, press.Disposition == MappingDisposition.OutputFailed);
        return end.Disposition == MappingDisposition.OutputFailed ? end : press;
    }

    private static void EndLeader(GestureState state)
    {
        state.Leaders = [];
        state.LeaderPress = null;
        state.LeaderStart = null;
        state.TokenIndex = 0;
    }

    public bool NeedsGestureTick
    {
        get
        {
            lock (_gate)
            {
                return (MaximumHoldSeconds > 0 && !_rehearsalMode && _activePresses.Count > 0) || _gestures.Values.Any(s => s.LeaderStart is not null || s.Chords.Count != 0 ||
                    s.Strokes.Values.Any(t => !t.Committed && (t.Waiting || t.Find(GestureKind.Long) is not null ||
                        t.Find(GestureKind.DualRole) is not null)));
            }
        }
    }

    public string? GestureStatus
    {
        get
        {
            lock (_gate)
            {
                foreach (var state in _gestures.Values)
                {
                    if (state.Overlay is { } temporary) { return $"Temporary bank · {temporary.Target}"; }
                    if (state.OneShot is { } oneShot) { return $"Next control · {oneShot}"; }
                    if (state.LeaderPress is not null) { return "Leader sequence pending"; }
                    if (state.Toggles.Count > 0) { return $"Active toggles · {state.Toggles.Count}"; }
                }
                return null;
            }
        }
    }

    public bool HasLatchedToggle(ControllerSessionId id)
    {
        lock (_gate) { return _gestures.TryGetValue(id, out var state) && state.Toggles.Count != 0; }
    }

    public IReadOnlyList<GestureKind> GesturesFor(string device, string bank, ControlId key)
    {
        lock (_gate)
        {
            return _rules.Where(r => (r.Device == device && r.Bank == bank && r.Source == key.Value) ||
                (r.IsChord && r.PartnerDevice == device && r.PartnerBank == bank && r.Tokens![0] == key.Value))
                .Select(r => r.Kind).Distinct().ToArray();
        }
    }
}
