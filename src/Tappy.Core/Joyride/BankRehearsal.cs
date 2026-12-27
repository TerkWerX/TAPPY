using System.Diagnostics;
using Tappy.Core.Execution;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Output;

namespace Tappy.Core.Joyride;

// No physical activation or output sink is exposed to the designer.
public sealed class BankRehearsal : IDisposable
{
    private sealed class Silent : IKeyboardOutput
    {
        public void KeyDown(KeyboardOutputRequest request) => throw new InvalidOperationException("Rehearsal only.");
        public void KeyUp(KeyboardOutputRequest request) => throw new InvalidOperationException("Rehearsal only.");
    }

    private readonly MappingEngine engine = new(new Silent(), new() { SelfInjectionMarker = 1 });
    private readonly ControllerSessionId session = new(Guid.NewGuid().ToString("N"));
    private readonly string slot;
    private bool disposed;

    public BankRehearsal(string slot, Deck deck, InputLayerDefinition bank)
    {
        this.slot = slot;
        var identity = new ControllerIdentity(session, new ControllerPersistentId(session.Value),
            ControllerIdentityConfidence.SessionOnly, slot, "joyride-rehearsal");
        var controls = deck.Controls.Select(k => new ControlId(k)).ToArray();
        var controller = ControllerProfile.Create(identity, controls, 1);
        controller.Layers[0].Bindings.AddRange(bank.Bindings.Where(b => b.Enabled));
        engine.SetProfile(new TappyProfile { Controllers = [controller] }.CreateSnapshot());
        engine.SetRehearsalMode(true);
        if (!engine.ConnectController(identity)) throw new InvalidOperationException("Unknown rehearsal slot.");
        engine.Activation.SelectCandidate(session);
        foreach (var edge in new[] { ControlSignalKind.Press, ControlSignalKind.Release })
            engine.Process(ControlSignal.Physical(session, controls[0], edge, Stopwatch.GetTimestamp()));
        engine.Activation.Confirm();
        if (!engine.Activation.IsActive(session)) throw new InvalidOperationException("Rehearsal slot unavailable.");
    }

    public MappingResult Process(Change change)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (change.Slot != slot) throw new InvalidOperationException("Wrong rehearsal slot.");
        return engine.Process(ControlSignal.Physical(session, new ControlId(change.Control),
            change.Down ? ControlSignalKind.Press : ControlSignalKind.Release, Stopwatch.GetTimestamp()));
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        engine.DisconnectController(session);
    }
}
