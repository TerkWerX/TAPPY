using Tappy.Core.Abstractions;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Output;
using Tappy.Core.Profiles;
using Tappy.Core.Safety;

namespace Tappy.Core.Execution;

public sealed class MappingEngineOptions
{
    public Func<string, string?>? SceneBank { get; init; }
    public ulong SelfInjectionMarker { get; init; }
    public int MaximumAncestryDepth { get; init; } = 8;
    public int MaximumOutputTransitionsPerWindow { get; init; } = 200;
    public TimeSpan OutputRateWindow { get; init; } = TimeSpan.FromSeconds(1);

    internal void Validate()
    {
        if (SelfInjectionMarker == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(SelfInjectionMarker),
                "The self-injection marker must be nonzero.");
        }


        if (SelfInjectionMarker > uint.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(SelfInjectionMarker),
                "The marker must fit the 32-bit Raw Input ExtraInformation field.");
        }

        if (MaximumAncestryDepth < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaximumAncestryDepth));
        }

        if (MaximumOutputTransitionsPerWindow < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaximumOutputTransitionsPerWindow));
        }

        if (OutputRateWindow <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(OutputRateWindow));
        }
    }
}

public enum MappingDisposition
{
    Handled,
    Tracked,
    Rehearsal,
    ActivationPending,
    UnselectedController,
    DeviceLessRejected,
    SelfInjectedRejected,
    InvalidTransition,
    NoControllerProfile,
    NoBinding,
    SourceNeedsAttention,
    CycleRejected,
    DepthRejected,
    RateLimited,
    OutputFailed
}

public sealed record MappingResult(
    MappingDisposition Disposition,
    string Message,
    string? FrozenLayerId = null,
    EffectiveSourceMode? FrozenSourceMode = null,
    ExecutionAncestry? OutputAncestry = null,
    BankControlBinding? BankControl = null,
    ControlId? TriggeredCombination = null)
{
    public bool ProducedOutput => Disposition == MappingDisposition.Handled;
}

public readonly record struct OutputCleanupResult(
    int ActivePressCount,
    bool OutputReleaseSucceeded);

public sealed partial class MappingEngine : IOutputOwnership
{
    private readonly Dictionary<(ControllerSessionId Session, string Bank, string Control, string Port, string Value), int> _pickup = [];
    private readonly Dictionary<ControllerSessionId, string> _pickupBank = [];

    private ControllerActionSequenceSnapshot Pickup(ControllerSessionId session, string layer, ControlSignal signal, ControllerActionSequenceSnapshot original)
    {
        if (_pickupBank.GetValueOrDefault(session) != layer)
        {
            ResetPickup(session);
            _pickupBank[session] = layer;
        }
        if (!original.Steps.Any(s => s.Type == ControllerActionStepType.Midi && s.Arguments == "Tappy.Pickup.v1")) return original;
        var copy = original.ToEditable();
        var id = signal.ControlId.Value;
        var suffix = id.LastIndexOf(':');
        if (suffix > 0 && id[(suffix + 1)..] is "increase" or "decrease") id = id[..suffix];
        foreach (var step in copy.Steps.ToArray())
        {
            if (step.Type != ControllerActionStepType.Midi || step.Arguments != "Tappy.Pickup.v1") continue;
            if (signal.AbsoluteMidiValue is not int value || value is < 0 or > 127)
            { copy.Steps.Remove(step); continue; }
            MidiShortMessage message;
            try { message = MidiMessageParser.Parse(step.Value); }
            catch (ArgumentException) { copy.Steps.Remove(step); continue; }
            if (message.Kind != MidiShortMessageKind.ControlChange) { copy.Steps.Remove(step); continue; }
            var key = (session, layer, id, step.Target, step.Value);
            var prior = _pickup.GetValueOrDefault(key, value);
            if (prior >= 0 && (value - message.Data2) * (prior - message.Data2) > 0)
            {
                _pickup[key] = value;
                copy.Steps.Remove(step);
                continue;
            }
            _pickup[key] = -1;
            step.Value = $"cc:{message.Channel}:{message.Data1}:{value}";
            step.Arguments = "";
        }
        return new ControllerActionSequenceSnapshot(copy);
    }

    private void ResetPickup(ControllerSessionId session)
    {
        _pickupBank.Remove(session);
        foreach (var key in _pickup.Keys.Where(k => k.Session == session).ToArray()) _pickup.Remove(key);
    }

    private readonly Dictionary<(string Bank, ControlId Control), ControlId> _requirements = [];
    public void SetRequirement(string bank, ControlId trigger, ControlId? required)
    {
        lock (_gate)
        {
            if (required is { } key) _requirements[(bank, trigger)] = key;
            else _requirements.Remove((bank, trigger));
        }
    }

    public void ClearRequirements()
    {
        lock (_gate) _requirements.Clear();
    }

    public int MaximumHoldSeconds { get; set; }
    public (string Bank, ControlId Target)? LastRehearsalRoute { get; private set; }

    private sealed record ActivePress(
        string OwnerId,
        ControllerProfileSnapshot Controller,
        ControlBindingSnapshot Binding,
        string LayerId,
        SourceModeSnapshot SourceMode,
        ExecutionAncestry Ancestry,
        bool Rehearsal,
        bool HeldOutputAcquired,
        bool ActionOutputStarted,
        BankControlBinding? BankControl = null, bool SequenceSuppressed = false, long Started = 0);

    private readonly object _gate = new();
    private readonly OwnedKeyboardOutput _keyboardOutput;
    // The Core ledger represents direct mappings as one owner in the shared native-output ledger.
    private readonly string _keyboardOwnerId = $"mapping-engine:{Guid.NewGuid():N}";
    private readonly IControllerActionOutput _actionOutput;
    private readonly IMonotonicClock _clock;
    private readonly MappingEngineOptions _options;
    private readonly HeldOutputLedger _heldOutputs = new();
    private readonly OutputRateGuard _rateGuard;
    private readonly Dictionary<ControllerSessionId, ControllerProfileSnapshot> _connected = [];
    private readonly Dictionary<ControllerSessionId, string> _activeLayers = [];
    private readonly Dictionary<(ControllerSessionId SessionId, ControlId ControlId), ActivePress> _activePresses = [];
    private TappyProfileSnapshot _profile = new TappyProfile().CreateSnapshot();
    private long _executionSequence;
    private bool _rehearsalMode;

    public MappingEngine(
        IKeyboardOutput keyboardOutput,
        MappingEngineOptions options,
        IMonotonicClock? clock = null,
        IControllerActionOutput? actionOutput = null)
    {
        ArgumentNullException.ThrowIfNull(keyboardOutput);
        _keyboardOutput = keyboardOutput as OwnedKeyboardOutput ?? new OwnedKeyboardOutput(keyboardOutput);
        _actionOutput = actionOutput ?? NullControllerActionOutput.Instance;
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _options.Validate();
        _clock = clock ?? new SystemMonotonicClock();
        if (_clock.TimestampFrequency <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(clock), "The clock frequency must be positive.");
        }

        InputStates = new ControllerInputStateTracker();
        Activation = new ControllerActivationGate(InputStates);
        _rateGuard = new OutputRateGuard(_options, _clock.TimestampFrequency);
    }

    public ControllerInputStateTracker InputStates { get; }
    public ControllerActivationGate Activation { get; }

    public bool RehearsalMode
    {
        get { lock (_gate) return _rehearsalMode; }
    }

    public OutputCleanupResult SetProfile(TappyProfileSnapshot profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        lock (_gate)
        {
            LastRehearsalRoute = null;
            var cleanup = ReleaseAllOwnedOutputs("profile-change");
            InputStates.Clear();
            _profile = profile;
            _connected.Clear();
            _activeLayers.Clear();
            foreach (var controller in profile.Controllers)
            {
                _connected[controller.Identity.SessionId] = controller;
                _activeLayers[controller.Identity.SessionId] = controller.ActiveLayerId;
            }

            return cleanup;
        }
    }

    public bool ConnectController(ControllerIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        lock (_gate)
        {
            var controller = _profile.FindController(identity);
            if (controller is null)
            {
                return false;
            }

            _connected[identity.SessionId] = controller;
            _activeLayers[identity.SessionId] = controller.ActiveLayerId;
            return true;
        }
    }

    public bool SetActiveLayer(ControllerSessionId sessionId, string layerId)
    {
        if (string.IsNullOrWhiteSpace(layerId))
        {
            return false;
        }

        lock (_gate)
        {
            if (!_connected.TryGetValue(sessionId, out var controller) || controller.FindLayer(layerId) is null)
            {
                return false;
            }

            if (_gestures.TryGetValue(sessionId, out var current) && current.Toggles.Count > 0) { return false; }
            CancelGestures(sessionId);
            ResetPickup(sessionId);
            _activeLayers[sessionId] = layerId.Trim();
            return true;
        }
    }

    public OutputCleanupResult SetRehearsalMode(bool enabled)
    {
        lock (_gate)
        {
            if (_rehearsalMode == enabled)
            {
                return new OutputCleanupResult(0, true);
            }

            LastRehearsalRoute = null;
            var cleanup = ReleaseAllOwnedOutputs(enabled ? "enter-rehearsal" : "leave-rehearsal");
            _rehearsalMode = enabled;
            return cleanup;
        }
    }

    public MappingResult Process(ControlSignal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        lock (_gate)
        {
            if (signal.ControllerSessionId is not { } sessionId || sessionId.IsEmpty)
            {
                return Result(MappingDisposition.DeviceLessRejected,
                    "Input without an originating physical controller was rejected.");
            }

            if (signal.Injection.ExtraInfo == _options.SelfInjectionMarker)
            {
                return Result(MappingDisposition.SelfInjectedRejected,
                    "Tappy's self-injected input marker was rejected.");
            }

            var isActive = Activation.IsActive(sessionId);
            var isCandidate = Activation.Candidate == sessionId;
            if (!isActive && !isCandidate)
            {
                return Result(MappingDisposition.UnselectedController,
                    "Input from an unselected controller was discarded before state tracking.");
            }


            if (isActive && signal.Kind == ControlSignalKind.Press && signal.Ancestry is { } inboundAncestry)
            {
                var inboundRoute = RouteNode(sessionId, signal.ControlId);
                if (inboundAncestry.Contains(inboundRoute))
                {
                    return new MappingResult(MappingDisposition.CycleRejected,
                        "The execution ancestry contains this mapping already.",
                        OutputAncestry: inboundAncestry);
                }

                if (inboundAncestry.Depth >= _options.MaximumAncestryDepth)
                {
                    return new MappingResult(MappingDisposition.DepthRejected,
                        "The execution ancestry depth limit was reached.",
                        OutputAncestry: inboundAncestry);
                }
            }

            var state = InputStates.Apply(signal);
            Activation.Observe(state);
            if (!state.Accepted)
            {
                return Result(MappingDisposition.InvalidTransition,
                    "The signal did not describe a valid physical state transition.");
            }

            if (!Activation.IsActive(sessionId))
            {
                return Result(MappingDisposition.ActivationPending,
                    "The controller has not completed explicit select-identify-release-confirm activation.");
            }

            if (state.EffectiveKind == ControlSignalKind.Repeat)
            {
                return Result(MappingDisposition.Tracked,
                    "Hardware or operating-system repeat was tracked without inventing a new tap.");
            }

            var bank = state.EffectiveKind == ControlSignalKind.Press && _connected.TryGetValue(sessionId, out var attached)
                ? ResolveBank(sessionId, attached) : null;
            if (ProcessGesture(sessionId, signal, bank) is { } gesture) { return gesture; }
            if (ProcessCombination(sessionId, signal, bank) is { } combinationResult) { return combinationResult; }
            return state.EffectiveKind == ControlSignalKind.Release
                ? ProcessRelease(sessionId, signal.ControlId, signal.IsCleanup)
                : ProcessPress(sessionId, signal, bank);
        }
    }

    public OutputCleanupResult DisconnectController(ControllerSessionId sessionId)
    {
        lock (_gate)
        {
            InputStates.Disconnect(sessionId);
            Activation.Deactivate(sessionId);
            CancelGestures(sessionId);
            _connected.Remove(sessionId);
            _activeLayers.Remove(sessionId);
            return ReleaseControllerOutputs(sessionId, "disconnect");
        }
    }

    public OutputCleanupResult EmergencyStop()
    {
        lock (_gate)
        {
            LastRehearsalRoute = null;
            var cleanup = ReleaseAllOwnedOutputs("emergency-stop");
            InputStates.Clear();
            return cleanup;
        }
    }

    public OutputCleanupResult ReleaseAll()
    {
        lock (_gate)
        {
            LastRehearsalRoute = null;
            var cleanup = ReleaseAllOwnedOutputs("release-all");
            InputStates.Clear();
            return cleanup;
        }
    }

    public OutputCleanupResult ResetForLifecycleTransition()
    {
        lock (_gate)
        {
            LastRehearsalRoute = null;
            var cleanup = ReleaseAllOwnedOutputs("lifecycle-transition");
            InputStates.Clear();
            return cleanup;
        }
    }

    private string ResolveBank(ControllerSessionId session, ControllerProfileSnapshot controller)
    {
        var scene = _options.SceneBank?.Invoke(session.Value);
        return scene != null && controller.FindLayer(scene) != null ? scene :
            _activeLayers.GetValueOrDefault(session, controller.ActiveLayerId);
    }

    private MappingResult ProcessPress(ControllerSessionId sessionId, ControlSignal signal, string? frozenLayer = null, ControlId? assignment = null)
    {
        if (!_connected.TryGetValue(sessionId, out var controller))
        {
            return Result(MappingDisposition.NoControllerProfile,
                "The active physical controller is not attached to a profile.");
        }

        var layerId = frozenLayer ?? ResolveBank(sessionId, controller);
        var layer = controller.FindLayer(layerId);
        var bankControl = assignment is null ? controller.BankControls.FirstOrDefault(control => control.ControlId == signal.ControlId) : null;
        var binding = bankControl is null ? layer?.FindBinding(assignment ?? signal.ControlId) :
            new ControlBindingSnapshot(new ControlBindingDefinition { ControlId = signal.ControlId, Name = bankControl.Label });
        if (layer is null || binding is null || !binding.Enabled)
        {
            return new MappingResult(MappingDisposition.NoBinding, "No enabled binding matched the control.",
                layerId, controller.SourceMode.Effective);
        }


        if (bankControl == null && _requirements.TryGetValue((layerId, binding.ControlId), out var required) &&
            !InputStates.GetPressedControls(sessionId).Contains(required))
            return new MappingResult(MappingDisposition.NoBinding, "Held control condition not met.", layerId);

        if (controller.SourceMode.Effective == EffectiveSourceMode.NeedsAttention)
        {
            return new MappingResult(MappingDisposition.SourceNeedsAttention,
                "The controller source backend needs attention, so the binding is not armed.",
                layerId, controller.SourceMode.Effective);
        }

        var routeNode = RouteNode(sessionId, signal.ControlId);
        var ancestry = signal.Ancestry ?? new ExecutionAncestry(
            $"{sessionId.Value}:{signal.Timestamp}:{++_executionSequence}");
        if (ancestry.Contains(routeNode))
        {
            return new MappingResult(MappingDisposition.CycleRejected,
                "The execution ancestry contains this mapping already.", layerId,
                controller.SourceMode.Effective, ancestry);
        }

        if (ancestry.Depth >= _options.MaximumAncestryDepth)
        {
            return new MappingResult(MappingDisposition.DepthRejected,
                "The execution ancestry depth limit was reached.", layerId,
                controller.SourceMode.Effective, ancestry);
        }

        var outputAncestry = ancestry.Append(routeNode);
        var ownerId = $"press:{sessionId.Value}:{signal.ControlId.Value}:{++_executionSequence}";
        var activeKey = (sessionId, signal.ControlId);
        var press = new ActivePress(ownerId, controller, binding, layerId, controller.SourceMode,
            outputAncestry, _rehearsalMode, false, false, bankControl, Started: _clock.GetTimestamp());
        if (_rehearsalMode) LastRehearsalRoute = (layerId, binding.ControlId);
        _activePresses[activeKey] = press;

        if (bankControl is not null)
        { return new MappingResult(MappingDisposition.Tracked, "Bank control armed for physical release.", layerId); }

        if (_rehearsalMode)
        {
            return new MappingResult(MappingDisposition.Rehearsal,
                "The binding was recognized and output was suppressed by Rehearsal Mode.",
                layerId, controller.SourceMode.Effective, outputAncestry);
        }

        var disposition = ExecutePressAction(press, _clock.GetTimestamp(), out var heldAcquired);
        var sequenceDisposition = ExecuteSequenceAction(
            press.OwnerId,
            sessionId.Value,
            Pickup(sessionId, layerId, signal, press.Binding.PressSequence),
            press.Ancestry,
            context: press,
            retainMidiUntilFollowUp: press.Binding.PressSequence.Mode == ControllerActionSequenceMode.RunOnce &&
                                     !press.Binding.ReleaseSequence.IsEmpty);
        var sequenceStarted = sequenceDisposition == MappingDisposition.Handled &&
                              press.Binding.PressSequence.Mode != ControllerActionSequenceMode.RunOnce;
        disposition = Combine(disposition, sequenceDisposition);
        if (heldAcquired || sequenceStarted || sequenceDisposition == MappingDisposition.RateLimited)
        {
            _activePresses[activeKey] = press with
            {
                HeldOutputAcquired = heldAcquired,
                ActionOutputStarted = sequenceStarted,
                SequenceSuppressed = sequenceDisposition == MappingDisposition.RateLimited
            };
        }

        return new MappingResult(disposition,
            disposition == MappingDisposition.Handled ? "The frozen press binding was dispatched." :
            disposition == MappingDisposition.RateLimited ? "The output rate limit suppressed the binding." :
            disposition == MappingDisposition.OutputFailed ? "An output backend rejected the binding." :
            "The binding was tracked without output.",
            layerId, controller.SourceMode.Effective, outputAncestry);
    }

    private MappingResult ProcessRelease(ControllerSessionId sessionId, ControlId controlId, bool isCleanup)
    {
        if (!_activePresses.Remove((sessionId, controlId), out var press))
        {
            return Result(MappingDisposition.Tracked,
                "The physical release was tracked; no frozen press was active.");
        }

        var outputFailed = false;
        var heldReleaseDispatched = false;
        if (press.ActionOutputStarted || isCleanup)
        {
            heldReleaseDispatched = true;
            outputFailed = !TryReleaseActionOwner(press.OwnerId);
        }

        if (press.HeldOutputAcquired)
        {
            var heldRelease = _heldOutputs.ReleaseOwner(press.OwnerId);
            heldReleaseDispatched |= !heldRelease.IsEmpty;
            outputFailed |= !TryDispatchDelta(press.OwnerId, heldRelease, press.Ancestry);
        }

        if (isCleanup)
        {
            return new MappingResult(outputFailed ? MappingDisposition.OutputFailed : MappingDisposition.Tracked,
                "Device cleanup released owned outputs without running a user release action.",
                press.LayerId, press.SourceMode.Effective, press.Ancestry);
        }

        // Navigation is internal state, not an output macro. Allow it in rehearsal,
        // but never on repeats, orphan releases, disconnect cleanup or lifecycle reset.
        if (press.BankControl is { } bankControl)
        { return new MappingResult(MappingDisposition.Tracked, "Bank control released.", press.LayerId, BankControl: bankControl); }

        if (press.Rehearsal || _rehearsalMode)
        {
            return new MappingResult(MappingDisposition.Rehearsal,
                "The frozen release was recognized and output was suppressed by Rehearsal Mode.",
                press.LayerId, press.SourceMode.Effective, press.Ancestry);
        }

        if (press.SequenceSuppressed && !outputFailed)
        {
            return new MappingResult(MappingDisposition.RateLimited, "Sequence capacity reached. Paired release action skipped.");
        }

        var releaseDisposition = MappingDisposition.OutputFailed;
        if (!outputFailed)
        {
            releaseDisposition = ExecuteTapAction(
                $"{press.OwnerId}:release", press.Binding.ReleaseAction, _clock.GetTimestamp(), press.Ancestry);
            releaseDisposition = Combine(releaseDisposition, ExecuteSequenceAction(
                $"{press.OwnerId}:release",
                sessionId.Value,
                press.Binding.ReleaseSequence,
                press.Ancestry,
                context: press,
                previousOwnerId: !press.Binding.PressSequence.IsEmpty &&
                                 press.Binding.PressSequence.Mode == ControllerActionSequenceMode.RunOnce
                    ? press.OwnerId
                    : null));
        }

        if (outputFailed || releaseDisposition == MappingDisposition.OutputFailed)
        {
            releaseDisposition = MappingDisposition.OutputFailed;
        }
        else if (releaseDisposition == MappingDisposition.Tracked && heldReleaseDispatched)
        {
            releaseDisposition = MappingDisposition.Handled;
        }

        return new MappingResult(releaseDisposition,
            releaseDisposition == MappingDisposition.Handled ? "The frozen release binding was dispatched." :
            releaseDisposition == MappingDisposition.RateLimited ? "The output rate limit suppressed the release action." :
            releaseDisposition == MappingDisposition.OutputFailed ? "A release output failed." :
            "The frozen release completed without a separate release action.",
            press.LayerId, press.SourceMode.Effective, press.Ancestry);
    }

    private MappingDisposition ExecutePressAction(ActivePress press, long timestamp, out bool heldAcquired)
    {
        heldAcquired = false;
        var action = press.Binding.PressAction;
        if (action.Mode == KeyboardActionMode.None || action.Keys.Count == 0)
        {
            return MappingDisposition.Tracked;
        }

        if (action.Mode == KeyboardActionMode.Tap)
        {
            return ExecuteTapAction(press.OwnerId, action, timestamp, press.Ancestry);
        }

        if (!_rateGuard.TryConsume(timestamp, action.Keys.Count))
        {
            return MappingDisposition.RateLimited;
        }

        var delta = _heldOutputs.Acquire(press.OwnerId, action.Keys);
        heldAcquired = true;
        if (TryDispatchDelta(press.OwnerId, delta, press.Ancestry))
        {
            return delta.IsEmpty ? MappingDisposition.Tracked : MappingDisposition.Handled;
        }

        var cleanup = _heldOutputs.ReleaseOwner(press.OwnerId);
        TryDispatchDelta(press.OwnerId, cleanup, press.Ancestry);
        heldAcquired = false;
        return MappingDisposition.OutputFailed;
    }

    private MappingDisposition ExecuteTapAction(
        string ownerId,
        KeyboardActionSnapshot action,
        long timestamp,
        ExecutionAncestry ancestry)
    {
        if (action.Mode == KeyboardActionMode.None || action.Keys.Count == 0)
        {
            return MappingDisposition.Tracked;
        }

        if (!_rateGuard.TryConsume(timestamp, checked(action.Keys.Count * 2)))
        {
            return MappingDisposition.RateLimited;
        }

        var down = _heldOutputs.Acquire(ownerId, action.Keys);
        if (!TryDispatchDelta(ownerId, down, ancestry))
        {
            var cleanup = _heldOutputs.ReleaseOwner(ownerId);
            TryDispatchDelta(ownerId, cleanup, ancestry);
            return MappingDisposition.OutputFailed;
        }

        var up = _heldOutputs.ReleaseOwner(ownerId);
        return TryDispatchDelta(ownerId, up, ancestry)
            ? down.IsEmpty && up.IsEmpty ? MappingDisposition.Tracked : MappingDisposition.Handled
            : MappingDisposition.OutputFailed;
    }

    private MappingDisposition ExecuteSequenceAction(
        string ownerId,
        string scopeId,
        ControllerActionSequenceSnapshot sequence,
        ExecutionAncestry ancestry,
        string? previousOwnerId = null,
        bool retainMidiUntilFollowUp = false, ActivePress? context = null)
    {
        if (sequence.IsEmpty)
        {
            return MappingDisposition.Tracked;
        }

        try
        {
            return _actionOutput.Start(new ControllerActionOutputRequest(
                    ownerId, scopeId, sequence, _options.SelfInjectionMarker, ancestry,
                    previousOwnerId, retainMidiUntilFollowUp, context?.Binding.ControlId.Value ?? "", context?.LayerId ?? ""))
                ? MappingDisposition.Handled
                : MappingDisposition.OutputFailed;
        }
        catch (SequenceCapacityException)
        {
            return MappingDisposition.RateLimited;
        }
        catch
        {
            return MappingDisposition.OutputFailed;
        }
    }

    private static MappingDisposition Combine(MappingDisposition first, MappingDisposition second)
    {
        if (first == MappingDisposition.OutputFailed || second == MappingDisposition.OutputFailed)
        {
            return MappingDisposition.OutputFailed;
        }

        if (first == MappingDisposition.RateLimited || second == MappingDisposition.RateLimited)
        {
            return MappingDisposition.RateLimited;
        }

        return first == MappingDisposition.Handled || second == MappingDisposition.Handled
            ? MappingDisposition.Handled
            : MappingDisposition.Tracked;
    }

    private bool TryDispatchDelta(string ownerId, HeldOutputDelta delta, ExecutionAncestry ancestry)
    {
        try
        {
            if (delta.KeysDown.Count > 0)
            {
                _keyboardOutput.KeyDown(Request(ownerId, delta.KeysDown, ancestry));
            }

            if (delta.KeysUp.Count > 0)
            {
                _keyboardOutput.KeyUp(Request(ownerId, delta.KeysUp.Reverse().ToArray(), ancestry));
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private OutputCleanupResult ReleaseControllerOutputs(ControllerSessionId sessionId, string reason)
    {
        ResetPickup(sessionId);
        _combinationGestures.Remove(sessionId);
        var active = _activePresses
            .Where(pair => pair.Key.SessionId == sessionId)
            .Select(pair => (pair.Key, pair.Value))
            .ToArray();
        var releaseSucceeded = true;
        foreach (var (key, press) in active)
        {
            _activePresses.Remove(key);
            releaseSucceeded &= TryDispatchDelta(
                press.OwnerId,
                _heldOutputs.ReleaseOwner(press.OwnerId),
                press.Ancestry);
        }

        releaseSucceeded &= TryReleaseActionScope(sessionId.Value);

        _ = reason;
        return new OutputCleanupResult(active.Length, releaseSucceeded);
    }

    private OutputCleanupResult ReleaseAllOwnedOutputs(string reason)
    {
        CancelGestures();
        _pickup.Clear();
        _pickupBank.Clear();
        _combinationGestures.Clear();
        var count = _activePresses.Count;
        _activePresses.Clear();
        _ = _heldOutputs.ReleaseAll();
        var releaseSucceeded = true;
        try
        {
            _keyboardOutput.ReleaseOwner(_keyboardOwnerId);
        }
        catch
        {
            releaseSucceeded = false;
        }
        releaseSucceeded &= TryReleaseAllActions();
        _rateGuard.Clear();
        return new OutputCleanupResult(count, releaseSucceeded);
    }

    private KeyboardOutputRequest Request(
        string ownerId,
        IReadOnlyList<KeyboardOutputKey> keys,
        ExecutionAncestry ancestry) =>
        new(_keyboardOwnerId, keys, _options.SelfInjectionMarker, ancestry);

    private bool TryReleaseActionOwner(string ownerId)
    {
        try
        {
            return _actionOutput.ReleaseOwner(ownerId);
        }
        catch
        {
            return false;
        }
    }

    private bool TryReleaseActionScope(string scopeId)
    {
        try
        {
            return _actionOutput.ReleaseScope(scopeId);
        }
        catch
        {
            return false;
        }
    }

    private bool TryReleaseAllActions()
    {
        try
        {
            return _actionOutput.ReleaseAll();
        }
        catch
        {
            return false;
        }
    }

    private static string RouteNode(ControllerSessionId sessionId, ControlId controlId) =>
        $"{sessionId.Value}|{controlId.Value}";

    private static MappingResult Result(MappingDisposition disposition, string message) =>
        new(disposition, message);

    private sealed class OutputRateGuard
    {
        private readonly int _maximum;
        private readonly long _windowTicks;
        private readonly Queue<(long Timestamp, int Count)> _events = [];
        private int _currentCount;

        public OutputRateGuard(MappingEngineOptions options, long timestampFrequency)
        {
            _maximum = options.MaximumOutputTransitionsPerWindow;
            _windowTicks = Math.Max(1, checked((long)Math.Ceiling(
                options.OutputRateWindow.TotalSeconds * timestampFrequency)));
        }

        public bool TryConsume(long timestamp, int count)
        {
            while (_events.TryPeek(out var entry) &&
                   (timestamp < entry.Timestamp || timestamp - entry.Timestamp >= _windowTicks))
            {
                _events.Dequeue();
                _currentCount -= entry.Count;
            }

            if (count <= 0)
            {
                return true;
            }

            if (_currentCount > _maximum - count)
            {
                return false;
            }

            _events.Enqueue((timestamp, count));
            _currentCount += count;
            return true;
        }

        public void Clear()
        {
            _events.Clear();
            _currentCount = 0;
        }
    }
}
