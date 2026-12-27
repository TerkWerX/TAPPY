using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Tappy.Core.Models;
using Tappy.Core.Output;
using Tappy.Core.Profiles;

namespace Tappy.Windows.Output;

public sealed class WindowsControllerActionOutput : IControllerActionOutput, IDisposable
{
    private readonly ConcurrentDictionary<string, ActiveExecution> _active = new(StringComparer.Ordinal);
    private readonly object _dispatchGate = new();
    private readonly OwnedKeyboardOutput _keyboard;
    private readonly IMidiOutput _midi;
    private readonly Func<int, CancellationToken, Task> _delay;
    private readonly Dictionary<MidiNoteId, HashSet<ActiveExecution>> _midiOwners = [];
    private readonly UdpClient _osc = new();
    public static volatile bool ProtectFocus;
    public enum Retrigger { Allow, Ignore, Restart, QueueOne }
    public static volatile Retrigger Policy;
    internal Retrigger? PolicyOverride { get; init; }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    internal Action<ProcessStartInfo>? Launch { get; init; }

    private static void StartProgram(ProcessStartInfo info)
    {
        using var process = Process.Start(info) ??
            throw new InvalidOperationException("Windows could not start the requested action.");
    }
    private readonly Dictionary<string, int> _mouseOwners = new(StringComparer.Ordinal);
    internal Action<string, bool, ulong> MouseTransition { get; init; } = (button, pressed, marker) =>
    {
        var (down, up, data) = MouseButtonFlags(button);
        SendMouse(pressed ? down : up, data, 0, 0, marker);
    };
    internal int MaximumWorkers { get; init; } = 64;
    internal int TransitionsPerSecond { get; init; } = SequenceLimits.TransitionsPerSecond;
    private readonly Queue<long> _traffic = new();
    private int _disposed;

    private async Task ReserveAsync(int units, CancellationToken token)
    {
        if (units == 0) { return; }
        if (units > TransitionsPerSecond) { throw new InvalidOperationException("Action exceeds the sequence budget."); }
        while (true)
        {
            token.ThrowIfCancellationRequested();
            int wait;
            lock (_traffic)
            {
                long now = Environment.TickCount64;
                while (_traffic.TryPeek(out var first) && now - first >= 1000) { _traffic.Dequeue(); }
                if (_traffic.Count + units <= TransitionsPerSecond)
                {
                    for (var i = 0; i < units; i++) { _traffic.Enqueue(now); }
                    return;
                }
                wait = (int)(1000 - (now - _traffic.Peek()));
            }
            await Task.Delay(wait, token).ConfigureAwait(false);
        }
    }

    public WindowsControllerActionOutput(IKeyboardOutput? keyboard = null, IMidiOutput? midi = null)
        : this(keyboard, midi, Task.Delay)
    {
    }

    internal WindowsControllerActionOutput(IKeyboardOutput? keyboard, IMidiOutput? midi,
        Func<int, CancellationToken, Task> delay)
    {
        _keyboard = keyboard as OwnedKeyboardOutput ??
                    new OwnedKeyboardOutput(keyboard ?? new SendInputKeyboardOutput());
        _midi = midi ?? new SequenceMidiOutput(() => new WinMmMidiOutput());
        _delay = delay ?? throw new ArgumentNullException(nameof(delay));
    }

    public event EventHandler<ControllerActionOutputFault>? Faulted;

    internal bool HasPendingOwnership
    {
        get
        {
            lock (_dispatchGate)
            {
                // Executions stay registered until their last owned keyboard key is released.
                return !_active.IsEmpty || _mouseOwners.Count != 0 || _midiOwners.Count != 0;
            }
        }
    }

    internal Task CurrentExecutionsCompletion
    {
        get
        {
            lock (_dispatchGate)
            {
                return Task.WhenAll(_active.Values.Distinct().Select(execution => execution.Completion.Task));
            }
        }
    }

    public bool Start(ControllerActionOutputRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.InjectionMarker != InjectedInputMarker.Value || request.Sequence.IsEmpty ||
            SequenceLimits.Validate(request.Sequence.Mode, request.Sequence.Steps.Select(s => (s.Type, s.DurationMs, s.Value.Length))) is not null)
        {
            return false;
        }

        lock (_dispatchGate)
        {
            ObjectDisposedException.ThrowIf(_disposed != 0, this);
            if (request.PreviousOwnerId is { } previousOwnerId)
            {
                if (request.Sequence.Mode != ControllerActionSequenceMode.RunOnce ||
                    _active.ContainsKey(request.OwnerId) ||
                    !_active.TryGetValue(previousOwnerId, out var previous) ||
                    !previous.TryQueueFollowUpLocked(request))
                {
                    return false;
                }
                // Both request IDs address the same physical lifetime, including queued cancellation.
                _active.TryAdd(request.OwnerId, previous);
                return true;
            }

            if (request.RetainMidiUntilFollowUp && request.Sequence.Mode != ControllerActionSequenceMode.RunOnce)
            {
                return false;
            }

            Task? predecessor = null;
            var policy = PolicyOverride ?? Policy;
            if (policy != Retrigger.Allow && request.Control.Length > 0 &&
                !request.OwnerId.EndsWith(":release", StringComparison.Ordinal))
            {
                var matches = _active.Values.Distinct().Where(x =>
                    !x.Stopped && x.Request.ScopeId == request.ScopeId && x.Request.Control == request.Control &&
                    x.Request.Layer == request.Layer).ToArray();
                if (matches.Length > 0)
                {
                    if (matches.Length != 1 || policy == Retrigger.Ignore || request.RetainMidiUntilFollowUp ||
                        request.Sequence.Mode != ControllerActionSequenceMode.RunOnce ||
                        matches[0].Request.RetainMidiUntilFollowUp || matches[0].Request.Sequence.Mode != ControllerActionSequenceMode.RunOnce)
                        throw new SequenceCapacityException();
                    var previous = matches[0];
                    predecessor = previous.Completion.Task;
                    if (policy == Retrigger.Restart)
                    {
                        previous.Stopped = true;
                        var released = previous.ReleaseHeldLocked();
                        _ = Task.Run(previous.Cancel);
                        if (!released) return false;
                    }
                }
            }
            // Follow-ups above reuse their existing worker and must always be admitted.
            if (_active.Values.Distinct().Count() >= MaximumWorkers)
            {
                throw new SequenceCapacityException();
            }
            var execution = new ActiveExecution(this, request) { Predecessor = predecessor };
            if (!_active.TryAdd(request.OwnerId, execution))
            {
                execution.Dispose();
                return false;
            }

            execution.Start();
            return true;
        }
    }

    public bool ReleaseOwner(string ownerId)
    {
        if (!_active.TryGetValue(ownerId, out var execution))
        {
            return true;
        }

        return execution.CancelAndRelease();
    }

    public bool ReleaseScope(string scopeId)
    {
        return CancelExecutions(scopeId);
    }

    public bool ReleaseAll()
    {
        return CancelExecutions(scopeId: null);
    }

    private bool CancelExecutions(string? scopeId)
    {
        ActiveExecution[] executions;
        var success = true;
        lock (_dispatchGate)
        {
            executions = _active.Values.Distinct().Where(item => scopeId is null ||
                item.Request.ScopeId.Equals(scopeId, StringComparison.Ordinal)).ToArray();
            // Mark every matching execution stopped before releasing the dispatch gate.
            foreach (var execution in executions)
            {
                execution.Stopped = true;
                success &= execution.ReleaseHeldLocked();
                execution.RemoveIfFinishedLocked();
            }

            if (scopeId is null)
            {
                try
                {
                    _midi.Reset();
                }
                catch
                {
                    success = false;
                }
            }
        }

        foreach (var execution in executions)
        {
            execution.Cancel();
        }
        return success;
    }

    public void Dispose()
    {
        lock (_dispatchGate)
        {
            if (_disposed != 0)
            {
                return;
            }
            _disposed = 1;
        }

        _ = ReleaseAll();
        lock (_dispatchGate)
        {
            _osc.Dispose();
            _midi.Dispose();
        }
    }

    private async Task RunAsync(ActiveExecution execution)
    {
        Exception? failure = null;
        try
        {
            if (execution.Predecessor != null) await execution.Predecessor.WaitAsync(execution.Token).ConfigureAwait(false);
            execution.Token.ThrowIfCancellationRequested();
            var sequence = execution.Request.Sequence;
            switch (sequence.Mode)
            {
                case ControllerActionSequenceMode.RepeatWhileHeld:
                    execution.CancelAfter(TimeSpan.FromMilliseconds(SequenceLimits.RepeatMilliseconds));
                    do
                    {
                        await ExecuteStepsAsync(execution).ConfigureAwait(false);
                        await Task.Delay(10, execution.Token).ConfigureAwait(false);
                    } while (!execution.Token.IsCancellationRequested);
                    break;
                case ControllerActionSequenceMode.WhileHeld:
                    await ExecuteStepsAsync(execution).ConfigureAwait(false);
                    await Task.Delay(Timeout.InfiniteTimeSpan, execution.Token).ConfigureAwait(false);
                    break;
                default:
                    await ExecuteStepsAsync(execution).ConfigureAwait(false);
                    if (execution.Request.RetainMidiUntilFollowUp)
                    {
                        lock (_dispatchGate)
                        {
                            if (!execution.ReleaseHeldLocked(retainMidi: true))
                            {
                                throw new InvalidOperationException("A completed press sequence could not release its held output.");
                            }
                        }
                        var followUp = await execution.FollowUp.Task.WaitAsync(execution.Token)
                            .ConfigureAwait(false);
                        lock (_dispatchGate)
                        {
                            execution.ThrowIfStoppedLocked();
                            execution.Request = followUp;
                        }
                        await ExecuteStepsAsync(execution).ConfigureAwait(false);
                    }
                    break;
            }
        }
        catch (OperationCanceledException) when (execution.Stopped || execution.Token.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            lock (_dispatchGate)
            {
                execution.Stopped = true;
                execution.WorkerFinished = true;
                if (!execution.ReleaseHeldLocked())
                {
                    failure ??= new InvalidOperationException(
                        "Windows rejected an owned-output release. Output remains tracked for cleanup retry.");
                }
                execution.RemoveIfFinishedLocked();
            }
        }

        // Runtime subscribers may take locks or initiate another cleanup. Never call them under an output lock.
        try
        {
            if (failure is not null)
            {
                Faulted?.Invoke(this, new ControllerActionOutputFault(
                    execution.OwnerId, execution.Request.ScopeId, failure.Message, failure));
            }
        }
        finally
        {
            execution.Completion.TrySetResult();
        }
    }

    private async Task ExecuteStepsAsync(ActiveExecution execution)
    {
        var steps = execution.Request.Sequence.Steps;
        if (steps.Count > 500)
        {
            throw new InvalidOperationException("An action sequence cannot exceed 500 steps.");
        }

        using var duration = CancellationTokenSource.CreateLinkedTokenSource(execution.Token);
        duration.CancelAfter(TimeSpan.FromMilliseconds(SequenceLimits.PassMilliseconds));
        foreach (var step in steps)
        {
            try
            {
                duration.Token.ThrowIfCancellationRequested();
                execution.ThrowIfStoppedLocked();
                await ExecuteStepAsync(execution, step, duration.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (duration.IsCancellationRequested && !execution.Token.IsCancellationRequested)
            {
                // Stop the entire lifetime, including queued continuations. Cleanup still reports failed releases.
                execution.Cancel();
                throw;
            }
        }
    }

    private async Task ExecuteStepAsync(
        ActiveExecution execution,
        ControllerActionStepSnapshot step,
        CancellationToken cancellationToken)
    {
        var cost = step.Type switch
        {
            ControllerActionStepType.Delay or ControllerActionStepType.Text or ControllerActionStepType.KeyUp => 0,
            ControllerActionStepType.KeyboardChord => step.Keys.Count * 2,
            ControllerActionStepType.KeyDown => step.Keys.Count,
            ControllerActionStepType.MouseButton => step.Value.TrimEnd().EndsWith("up", StringComparison.OrdinalIgnoreCase) ? 0 : 2,
            ControllerActionStepType.Midi when execution.IsOwnedRelease(step) => 0,
            _ => 1
        };
        await ReserveAsync(cost, cancellationToken).ConfigureAwait(false);
        var owner = execution.OwnerId;
        var keyboardRequest = new KeyboardOutputRequest(
            owner, step.Keys, execution.Request.InjectionMarker, execution.Request.Ancestry);
        switch (step.Type)
        {
            case ControllerActionStepType.KeyboardChord:
                execution.KeyDown(keyboardRequest);
                if (execution.Request.Sequence.Mode == ControllerActionSequenceMode.WhileHeld)
                {
                    return;
                }
                try
                {
                    await _delay(Math.Clamp(step.DurationMs, 1, 5_000), cancellationToken)
                        .ConfigureAwait(false);
                }
                finally
                {
                    execution.KeyUp(keyboardRequest);
                }
                break;
            case ControllerActionStepType.KeyDown:
                execution.KeyDown(keyboardRequest);
                break;
            case ControllerActionStepType.KeyUp:
                execution.KeyUp(keyboardRequest);
                break;
            case ControllerActionStepType.Text:
                var text = step.Target == "Tappy.Text.Context.v1"
                    ? ControllerActionOutputRequest.ExpandContext(step.Value, execution.Request.Control, execution.Request.Layer)
                    : step.Value;
                await SendTextAsync(execution, text, cancellationToken).ConfigureAwait(false);
                break;
            case ControllerActionStepType.Delay:
                await _delay(Math.Clamp(step.DurationMs, 1, 600_000), cancellationToken)
                    .ConfigureAwait(false);
                break;
            case ControllerActionStepType.MouseButton:
                execution.Mouse(step.Value);
                break;
            case ControllerActionStepType.MouseMove:
                Dispatch(execution, () => SendMouse(
                    MouseFlags.Move, 0, step.X, step.Y, execution.Request.InjectionMarker));
                break;
            case ControllerActionStepType.MouseWheel:
                Dispatch(execution, () => SendMouse(
                    step.Value.Equals("horizontal", StringComparison.OrdinalIgnoreCase)
                        ? MouseFlags.HorizontalWheel
                        : MouseFlags.VerticalWheel,
                    unchecked((uint)step.Amount), 0, 0, execution.Request.InjectionMarker));
                break;
            case ControllerActionStepType.LaunchProgram:
            case ControllerActionStepType.PowerShellCommand:
                // Preparation can block on a network path. Commit under the gate,
                // then allow emergency releases during an irrevocable OS launch.
                var info = step.Type == ControllerActionStepType.LaunchProgram
                    ? BuildProgramStartInfo(step) : BuildPowerShellStartInfo(step);
                lock (_dispatchGate)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    execution.ThrowIfStoppedLocked();
                }
                if (Launch != null) Launch(info);
                else if (step.Type == ControllerActionStepType.PowerShellCommand)
                    await ShellResult.RunAsync(info, cancellationToken).ConfigureAwait(false);
                else StartProgram(info);
                break;
            case ControllerActionStepType.Midi:
                execution.SendMidi(step);
                break;
            case ControllerActionStepType.Osc:
                await SendOscAsync(execution, step, cancellationToken).ConfigureAwait(false);
                break;
            default:
                throw new NotSupportedException($"Unsupported controller action step: {step.Type}.");
        }
    }

    private static ProcessStartInfo BuildProgramStartInfo(ControllerActionStepSnapshot step)
    {
        var path = Environment.ExpandEnvironmentVariables(step.Value.Trim());
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("The program step has no path or document.");
        }

        var info = new ProcessStartInfo
        {
            FileName = path,
            Arguments = step.Arguments,
            UseShellExecute = true
        };
        var workingDirectory = Environment.ExpandEnvironmentVariables(step.WorkingDirectory);
        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            if (!Directory.Exists(workingDirectory))
            {
                throw new DirectoryNotFoundException($"The working directory does not exist: {workingDirectory}");
            }

            info.WorkingDirectory = workingDirectory;
        }

        return info;
    }

    public static ProcessStartInfo BuildPowerShellStartInfo(ControllerActionStepSnapshot step)
    {
        if (string.IsNullOrWhiteSpace(step.Value))
        {
            throw new InvalidOperationException("The PowerShell step has no command.");
        }

        var executable = step.Target switch
        {
            "PowerShell 7" or "pwsh" or "pwsh.exe" => "pwsh.exe",
            "" or "Windows PowerShell 5.1" or "powershell" or "powershell.exe" => "powershell.exe",
            _ => throw new InvalidOperationException("The PowerShell host must be Windows PowerShell 5.1 or PowerShell 7.")
        };
        var result = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        result.ArgumentList.Add("-NoLogo");
        result.ArgumentList.Add("-NoProfile");
        result.ArgumentList.Add("-NonInteractive");
        result.ArgumentList.Add("-Command");
        result.ArgumentList.Add(step.Value);
        var workingDirectory = Environment.ExpandEnvironmentVariables(step.WorkingDirectory);
        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            if (!Directory.Exists(workingDirectory))
            {
                throw new DirectoryNotFoundException($"The PowerShell working directory does not exist: {workingDirectory}");
            }

            result.WorkingDirectory = workingDirectory;
        }

        return result;
    }

    private async Task SendOscAsync(ActiveExecution execution, ControllerActionStepSnapshot step, CancellationToken cancellationToken)
    {
        var packet = OscPacketBuilder.Build(step.Value, step.Arguments);
        var host = string.IsNullOrWhiteSpace(step.Target) ? "127.0.0.1" : step.Target;
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
        var address = addresses.FirstOrDefault(candidate => candidate.AddressFamily == AddressFamily.InterNetwork)
                      ?? addresses.FirstOrDefault()
                      ?? throw new InvalidOperationException($"OSC host could not be resolved: {host}");
        var endpoint = new IPEndPoint(address, Math.Clamp(step.Amount == 0 ? 8000 : step.Amount, 1, 65535));
        cancellationToken.ThrowIfCancellationRequested();
        Dispatch(execution, cancellationToken, () => _osc.Send(packet, endpoint));
    }

    private async Task SendTextAsync(ActiveExecution execution, string text, CancellationToken token)
    {
        foreach (var character in text)
        {
            await ReserveAsync(2, token).ConfigureAwait(false);
            Dispatch(execution, token, () => SendNative([
                NativeInput.Unicode(character, false, execution.Request.InjectionMarker),
                NativeInput.Unicode(character, true, execution.Request.InjectionMarker)
            ]));
        }
    }

    private void Dispatch(ActiveExecution execution, Action action) =>
        Dispatch(execution, execution.Token, action);

    private void Dispatch(ActiveExecution? execution, CancellationToken cancellationToken, Action action)
    {
        lock (_dispatchGate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            execution?.ThrowIfStoppedLocked();
            action();
        }
    }

    private static void SendMouse(MouseFlags flags, uint data, int x, int y, ulong marker) =>
        SendNative([NativeInput.Mouse(flags, data, x, y, marker)]);

    private static void SendNative(NativeInput[] inputs)
    {
        if (inputs.Length == 0)
        {
            return;
        }

        var inserted = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeInput>());
        if (inserted != inputs.Length)
        {
            throw new InvalidOperationException(
                $"Windows accepted {inserted} of {inputs.Length} action output events.");
        }
    }

    private readonly record struct MidiNoteId(string Device, int Channel, int Note)
    {
        internal static MidiNoteId Create(string device, MidiShortMessage message) =>
            new(device.Trim().ToUpperInvariant(), message.Channel, message.Data1);
    }

    private sealed class ActiveExecution : IDisposable
    {
        private readonly WindowsControllerActionOutput _owner;
        private readonly CancellationTokenSource _cancellation = new();
        private readonly HashSet<string> _heldMouseButtons = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<MidiNoteId, (string Device, MidiShortMessage NoteOff)> _heldMidi = [];

        internal ActiveExecution(WindowsControllerActionOutput owner, ControllerActionOutputRequest request)
        {
            _owner = owner;
            if (ProtectFocus) _foreground = GetForegroundWindow();
            Request = request;
            OwnerId = request.OwnerId;
            Token = _cancellation.Token;
        }

        internal string OwnerId { get; }
        internal ControllerActionOutputRequest Request { get; set; }
        internal CancellationToken Token { get; }
        internal Task? Predecessor { get; init; }
        internal bool Stopped { get; set; }
        internal bool WorkerFinished { get; set; }
        internal TaskCompletionSource<ControllerActionOutputRequest> FollowUp { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal bool TryQueueFollowUpLocked(ControllerActionOutputRequest request) =>
            !Stopped && !Token.IsCancellationRequested && Request.RetainMidiUntilFollowUp &&
            request.ScopeId.Equals(Request.ScopeId, StringComparison.Ordinal) &&
            FollowUp.TrySetResult(request);

        private readonly IntPtr? _foreground;
        internal void ThrowIfStoppedLocked()
        {
            if (_foreground is { } window && (window == IntPtr.Zero || GetForegroundWindow() != window))
                throw new InvalidOperationException("Window changed. Remaining macro steps cancelled.");
            if (Stopped)
            {
                throw new OperationCanceledException(Token);
            }
            Token.ThrowIfCancellationRequested();
        }

        internal void CancelAfter(TimeSpan timeout) => _cancellation.CancelAfter(timeout);

        internal void Start() => _ = Task.Run(() => _owner.RunAsync(this));

        internal void KeyDown(KeyboardOutputRequest request)
        {
            if (request.Keys.Count == 0)
            {
                throw new InvalidOperationException("A keyboard action requires at least one key.");
            }

            _owner.Dispatch(this, () => _owner._keyboard.KeyDown(request));
        }

        internal void KeyUp(KeyboardOutputRequest request)
        {
            // Releases are allowed after cancellation and remain owned when a native release fails.
            lock (_owner._dispatchGate)
            {
                _owner._keyboard.KeyUp(request with { Keys = request.Keys.Reverse().ToArray() });
            }
        }

        internal void Mouse(string description)
        {
            var normalized = description.Replace(" ", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
            var button = normalized switch
            {
                var x when x.EndsWith("click", StringComparison.Ordinal) => x[..^5],
                var x when x.EndsWith("down", StringComparison.Ordinal) => x[..^4],
                var x when x.EndsWith("up", StringComparison.Ordinal) => x[..^2],
                _ => normalized
            };
            if (button is not ("left" or "right" or "middle" or "x1" or "x2"))
            {
                throw new InvalidOperationException("Unknown mouse button.");
            }
            if (normalized.EndsWith("up", StringComparison.Ordinal))
            {
                lock (_owner._dispatchGate) { ReleaseMouseLocked(button); }
                return;
            }
            _owner.Dispatch(this, () =>
            {
                if (!_heldMouseButtons.Add(button)) { return; }
                var count = _owner._mouseOwners.GetValueOrDefault(button);
                _owner._mouseOwners[button] = count + 1;
                if (count == 0)
                {
                    _owner.MouseTransition(button, true, Request.InjectionMarker);
                }
                // Even a click owns its accepted down until its up succeeds.
                if (!normalized.EndsWith("down", StringComparison.Ordinal) &&
                    Request.Sequence.Mode != ControllerActionSequenceMode.WhileHeld)
                {
                    ReleaseMouseLocked(button);
                }
            });
        }

        internal bool IsOwnedRelease(ControllerActionStepSnapshot step)
        {
            if (step.Arguments == "Tappy.Pickup.v1") return false;
            var message = MidiMessageParser.Parse(step.Value);
            if (message.IsNoteOn || message.Kind is not (MidiShortMessageKind.NoteOff or MidiShortMessageKind.NoteOn))
            { return false; }
            lock (_owner._dispatchGate) { return _heldMidi.ContainsKey(MidiNoteId.Create(step.Target, message)); }
        }

        internal void SendMidi(ControllerActionStepSnapshot step)
        {
            if (step.Arguments == "Tappy.Pickup.v1") return;
            var message = MidiMessageParser.Parse(step.Value);
            _owner.Dispatch(this, () =>
            {
                var key = MidiNoteId.Create(step.Target, message);
                if (message.IsNoteOn)
                {
                    if (!_heldMidi.ContainsKey(key))
                    {
                        if (!_owner._midiOwners.TryGetValue(key, out var owners))
                        {
                            owners = [];
                            _owner._midiOwners.Add(key, owners);
                        }
                        _heldMidi.Add(key, (step.Target, message.ToNoteOff()));
                        owners.Add(this);
                        if (owners.Count == 1)
                        {
                            _owner._midi.Send(step.Target, message);
                        }
                    }
                }
                else if (message.Kind is MidiShortMessageKind.NoteOff or MidiShortMessageKind.NoteOn)
                {
                    if (_heldMidi.ContainsKey(key))
                    {
                        ReleaseMidiLocked(key, message);
                    }
                    else if (!_owner._midiOwners.ContainsKey(key))
                    {
                        _owner._midi.Send(step.Target, message);
                    }
                }
                else
                {
                    _owner._midi.Send(step.Target, message);
                }
            });
        }

        internal bool CancelAndRelease()
        {
            bool success;
            lock (_owner._dispatchGate)
            {
                Stopped = true;
                success = ReleaseHeldLocked();
                RemoveIfFinishedLocked();
            }
            Cancel();
            return success;
        }

        internal void Cancel()
        {
            try
            {
                _cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

        }

        internal bool ReleaseHeldLocked(bool retainMidi = false)
        {
            var success = true;
            try
            {
                _owner._keyboard.ReleaseOwner(OwnerId);
            }
            catch
            {
                success = false;
            }

            foreach (var button in _heldMouseButtons.ToArray())
            {
                try
                {
                    ReleaseMouseLocked(button);
                }
                catch
                {
                    success = false;
                }

            }

            if (!retainMidi)
            {
                foreach (var key in _heldMidi.Keys.ToArray())
                {
                    try
                    {
                        ReleaseMidiLocked(key, _heldMidi[key].NoteOff);
                    }
                    catch
                    {
                        success = false;
                    }
                }

            }

            return success;
        }

        private void ReleaseMouseLocked(string button)
        {
            if (_heldMouseButtons.Contains(button))
            {
                var count = _owner._mouseOwners[button];
                if (count == 1)
                {
                    _owner.MouseTransition(button, false, Request.InjectionMarker);
                    _owner._mouseOwners.Remove(button);
                }
                else { _owner._mouseOwners[button] = count - 1; }
                _heldMouseButtons.Remove(button);
            }
        }

        private void ReleaseMidiLocked(MidiNoteId key, MidiShortMessage message)
        {
            var owners = _owner._midiOwners[key];
            if (owners.Count == 1)
            {
                _owner._midi.Send(_heldMidi[key].Device, message);
            }
            owners.Remove(this);
            _heldMidi.Remove(key);
            if (owners.Count == 0)
            {
                _owner._midiOwners.Remove(key);
            }
        }

        internal void RemoveIfFinishedLocked()
        {
            if (WorkerFinished && !_owner._keyboard.HasOwner(OwnerId) &&
                _heldMouseButtons.Count == 0 && _heldMidi.Count == 0 &&
                _owner._active.TryGetValue(OwnerId, out var current) && ReferenceEquals(current, this))
            {
                foreach (var key in _owner._active.Where(pair => ReferenceEquals(pair.Value, this))
                             .Select(pair => pair.Key).ToArray())
                {
                    _owner._active.TryRemove(key, out _);
                }
                Dispose();
            }
        }

        public void Dispose() => _cancellation.Dispose();
    }

    private static (MouseFlags Down, MouseFlags Up, uint Data) MouseButtonFlags(string button) =>
        button.Trim().ToLowerInvariant() switch
        {
            "right" => (MouseFlags.RightDown, MouseFlags.RightUp, 0),
            "middle" => (MouseFlags.MiddleDown, MouseFlags.MiddleUp, 0),
            "x1" => (MouseFlags.XDown, MouseFlags.XUp, 1),
            "x2" => (MouseFlags.XDown, MouseFlags.XUp, 2),
            _ => (MouseFlags.LeftDown, MouseFlags.LeftUp, 0)
        };

    [Flags]
    private enum MouseFlags : uint
    {
        Move = 0x0001,
        LeftDown = 0x0002,
        LeftUp = 0x0004,
        RightDown = 0x0008,
        RightUp = 0x0010,
        MiddleDown = 0x0020,
        MiddleUp = 0x0040,
        XDown = 0x0080,
        XUp = 0x0100,
        VerticalWheel = 0x0800,
        HorizontalWheel = 0x1000
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeInput
    {
        public uint Type;
        public NativeInputUnion Data;

        public static NativeInput Unicode(char character, bool keyUp, ulong marker) => new()
        {
            Type = 1,
            Data = new NativeInputUnion
            {
                Keyboard = new NativeKeyboardInput
                {
                    ScanCode = character,
                    Flags = (uint)(KeyboardInjectionFlags.Unicode |
                                   (keyUp ? KeyboardInjectionFlags.KeyUp : KeyboardInjectionFlags.None)),
                    ExtraInformation = checked((nuint)marker)
                }
            }
        };

        public static NativeInput Mouse(MouseFlags flags, uint data, int x, int y, ulong marker) => new()
        {
            Type = 0,
            Data = new NativeInputUnion
            {
                Mouse = new NativeMouseInput
                {
                    X = x,
                    Y = y,
                    MouseData = data,
                    Flags = (uint)flags,
                    ExtraInformation = checked((nuint)marker)
                }
            }
        };
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct NativeInputUnion
    {
        [FieldOffset(0)] public NativeMouseInput Mouse;
        [FieldOffset(0)] public NativeKeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMouseInput
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nuint ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeKeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public nuint ExtraInformation;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint inputCount, NativeInput[] inputs, int structureSize);
}
