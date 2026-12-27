using System.Globalization;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Output;
using Tappy.Core.Profiles;

namespace Tappy.Core.Joyride;

// Each route owns its scheduler scope. The designer only calls Plan.
public sealed record CreativeRoute(string MidiDevice, int Channel, int Controller, string Address, int Port)
{
    public (MidiShortMessage Coarse, MidiShortMessage Fine) HighResolution(double value)
    {
        if (Controller is < 0 or > 31 || Channel is < 1 or > 16 || !double.IsFinite(value) || Math.Abs(value) > 1)
            throw new ArgumentOutOfRangeException(nameof(value));
        int level = (int)Math.Round((value + 1) * 8191.5);
        return (MidiMessageParser.Create(MidiShortMessageKind.ControlChange, Channel, Controller, level >> 7),
            MidiMessageParser.Create(MidiShortMessageKind.ControlChange, Channel, Controller + 32, level & 127));
    }

    public ControllerActionSequenceSnapshot Plan(double value)
    {
        if (string.IsNullOrWhiteSpace(MidiDevice) || MidiDevice.Length > 128 || MidiDevice.Any(char.IsControl) ||
            MidiDevice != MidiDevice.Trim() || Port is < 1 or > 65535 || string.IsNullOrEmpty(Address) ||
            Address.Length is < 2 or > 255 || Address[0] != '/' || Address.EndsWith('/') || Address.Contains("//") ||
            Address.Any(c => !char.IsAsciiLetterOrDigit(c) && !"/_-.".Contains(c)))
            throw new ArgumentException("Supply a named MIDI device, literal OSC path and loopback port.");
        var packet = Workspace.Route(value, Channel, Controller, Address);
        return new(ControllerActionSequenceDefinition.Once("Joyride",
            new ControllerActionStepDefinition
            {
                Type = ControllerActionStepType.Midi,
                Target = MidiDevice,
                Value = $"cc:{Channel}:{Controller}:{packet.Midi.Data2}"
            },
            new ControllerActionStepDefinition
            {
                Type = ControllerActionStepType.Osc,
                Target = "127.0.0.1",
                Amount = Port,
                Value = Address,
                Arguments = ((value + 1) / 2).ToString("0.000000", CultureInfo.InvariantCulture)
            }));
    }
}

public sealed class AxisDispatcher : IDisposable
{
    private readonly string scope = "joyride-" + Guid.NewGuid().ToString("N");
    private readonly CreativeRoute route;
    private readonly IControllerActionOutput output;
    private readonly ulong marker;
    private volatile bool halted;
    private long? last;
    private string? previous;

    public AxisDispatcher(CreativeRoute route, IControllerActionOutput output, ulong marker)
    {
        if (marker == 0) throw new ArgumentOutOfRangeException(nameof(marker));
        route.Plan(0);
        this.route = route;
        this.output = output;
        this.marker = marker;
        output.Faulted += Fault;
    }

    private void Fault(object? sender, ControllerActionOutputFault fault)
    {
        if (fault.ScopeId == scope) halted = true;
    }

    private double? pending;
    private long observed = -1;

    public bool Flush(long milliseconds)
    {
        if (halted || pending == null) return false;
        return Forward(pending.Value, milliseconds);
    }

    public bool Forward(double value, long milliseconds)
    {
        if (halted) throw new InvalidOperationException("Route stopped.");
        if (milliseconds < 0 || milliseconds < observed) throw new ArgumentOutOfRangeException(nameof(milliseconds));
        if (!double.IsFinite(value) || Math.Abs(value) > 1) throw new ArgumentOutOfRangeException(nameof(value));
        observed = milliseconds;
        if (last.HasValue && milliseconds - last.Value < 50)
        {
            pending = value;
            return false;
        }
        pending = null;
        var plan = route.Plan(value);
        var key = plan.Steps[0].Value + "/" + plan.Steps[1].Arguments;
        if (key == previous) return false;
        var id = Guid.NewGuid().ToString("N");
        try
        {
            if (!output.Start(new(id, scope, plan, marker, new ExecutionAncestry(id))))
            {
                Dispose();
                return false;
            }
        }
        catch
        {
            Dispose();
            throw;
        }
        last = milliseconds;
        previous = key;
        return true;
    }

    private bool released;
    public void Dispose()
    {
        halted = true;
        pending = null;
        if (released) return;
        output.Faulted -= Fault;
        if (!output.ReleaseScope(scope)) throw new InvalidOperationException("Route cleanup unconfirmed.");
        released = true;
    }
}
