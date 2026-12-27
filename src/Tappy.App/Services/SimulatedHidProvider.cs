using System.Diagnostics;
using Tappy.Core.Abstractions;
using Tappy.Core.Input;

namespace Tappy.App.Services;

// Offline fixture only. No Windows device registration or output connection.
internal sealed class SimulatedHidProvider : IInputDeviceProvider
{
    private readonly ControllerIdentity _device;
    private readonly byte[] _idle;
    private HashSet<string> _pressed = [];
    public event Action<ControlSignal>? SignalReceived;
    public event Action? DevicesChanged;
    public IReadOnlyList<ControllerIdentity> ConnectedControllers { get; private set; } = [];

    internal SimulatedHidProvider(string id, byte[] idle)
    {
        _ = HardwareLab.Learn(id, idle, idle);
        _idle = [.. idle];
        _device = new(new ControllerSessionId("simulation-" + id), null,
            ControllerIdentityConfidence.SessionOnly, id, "simulated-hid", usagePage: 0xff00, usage: 1);
    }

    public ValueTask StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ConnectedControllers = [_device];
        DevicesChanged?.Invoke();
        return ValueTask.CompletedTask;
    }

    internal void Receive(string id, byte[] report)
    {
        if (ConnectedControllers.Count == 0 || _device.DisplayName != id)
            throw new InvalidOperationException("Inactive or mismatched device.");
        var current = HardwareLab.Learn(id, _idle, report).ToHashSet();
        var previous = _pressed;
        _pressed = current;
        foreach (var key in previous.Except(current)) Emit(key, ControlSignalKind.Release);
        foreach (var key in current.Except(previous)) Emit(key, ControlSignalKind.Press);
    }

    private void Emit(string key, ControlSignalKind kind, bool cleanup = false) =>
        SignalReceived?.Invoke(new ControlSignal(_device.SessionId, new ControlId(key), kind, Stopwatch.GetTimestamp(),
            InputInjectionMetadata.Injected(0, "simulation"))
        { IsCleanup = cleanup });

    public ValueTask StopAsync(CancellationToken cancellationToken = default)
    {
        if (ConnectedControllers.Count == 0) return ValueTask.CompletedTask;
        ConnectedControllers = [];
        foreach (var key in _pressed) Emit(key, ControlSignalKind.Release, true);
        _pressed.Clear();
        DevicesChanged?.Invoke();
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => StopAsync();
}
