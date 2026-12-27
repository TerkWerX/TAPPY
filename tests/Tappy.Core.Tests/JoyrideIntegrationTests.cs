using Tappy.Core.Execution;
using Tappy.Core.Input;
using Tappy.Core.Joyride;
using Tappy.Core.Models;

namespace Tappy.Core.Tests;

public sealed class JoyrideIntegrationTests
{
    private static ReportLayout Sample => new("fixture", 3, 7, [new("L4", 8, 1), new("Yaw", 9, 12, -2048, 2047)]);

    [Fact]
    public void SignedAndUnaligned()
    {
        var data = Sample.Decode(Deck.Steam, "fixture", [7, 1, 16]);
        Assert.Equal(1000, data["L4"]);
        Assert.Equal(0, data["Yaw"]);
        Assert.Equal(1000, Sample.Decode(Deck.Steam, "fixture", [7, 254, 15])["Yaw"]);
    }

    [Theory]
    [InlineData("other", "070000")]
    [InlineData("fixture", "080000")]
    [InlineData("fixture", "0700")]
    [InlineData("fixture", "07000000")]
    public void RejectsMismatchedReport(string device, string hex) =>
        Assert.Throws<InvalidDataException>(() => Sample.Decode(Deck.Steam, device, Convert.FromHexString(hex)));

    [Theory]
    [InlineData("L4", 10, 1)]
    [InlineData("R4", 8, 1)]
    [InlineData("R4", 7, 1)]
    [InlineData("R4", 24, 1)]
    [InlineData("R4", 10, 2)]
    [InlineData("Unknown", 10, 1)]
    public void RejectsInvalidFields(string key, int offset, int bits)
    {
        var layout = Sample with { Fields = [new("L4", 8, 1), new(key, offset, bits)] };
        Assert.Throws<InvalidDataException>(() => layout.Decode(Deck.Steam, "fixture", [7, 0, 0]));
    }

    [Fact]
    public void ExtendedPanel()
    {
        var layout = new ReportLayout("panel", 16, null, [new("Button128", 127, 1)]);
        var bytes = new byte[16];
        bytes[15] = 128;
        Assert.Equal(1000, layout.Decode(Deck.Catalog.Last(), "panel", bytes)["Button128"]);
    }

    [Fact]
    public void DualTouch()
    {
        var rig = new Workspace();
        var frame = new Dictionary<string, int>
        {
            ["LeftTouch"] = 1,
            ["RightTouch"] = 1,
            ["LeftPadX"] = 1000,
            ["LeftPadY"] = 500,
            ["RightPadX"] = 0,
            ["RightPadY"] = 500
        };
        var settings = new Dictionary<string, Calibration>();
        rig.Update("pad", Deck.Steam, frame, settings);
        Assert.True(rig.Active("pad", "LeftSector0"));
        Assert.True(rig.Active("pad", "RightSector4"));
        frame.Remove("LeftTouch");
        Assert.Equal("LeftSector0", rig.Update("pad", Deck.Steam, frame, settings).Single(x => x.Control.StartsWith("LeftSector", StringComparison.Ordinal)).Control);
        Assert.True(rig.Active("pad", "RightSector4"));
    }

    private sealed class Port : IFeedbackPort
    {
        public string Slot => "A";
        public bool SupportsTimedPulse { get; set; } = true;
        public bool Fail { get; set; }
        public int Stops { get; private set; }
        public void Play(Pulse pulse)
        {
            if (Fail) throw new IOException();
        }
        public bool FailStop { get; set; }
        public void Stop()
        {
            Stops++;
            if (FailStop) throw new IOException();
        }
    }

    [Fact]
    public void FeedbackIsIndependentAndStops()
    {
        var rig = new Workspace();
        var port = new Port();
        Assert.Throws<InvalidOperationException>(() => rig.Attach("other", port));
        rig.Attach("A", port);
        Assert.NotNull(rig.Feedback(new("A", "key", true), 0, 50));
        Assert.NotNull(rig.Feedback(new("B", "key", true), 0, 50));
        rig.Remove("A");
        Assert.Equal(1, port.Stops);
    }

    [Fact]
    public void FaultStopsTransport()
    {
        var rig = new Workspace();
        var port = new Port { Fail = true };
        rig.Attach("A", port);
        Assert.Throws<IOException>(() => rig.Feedback(new("A", "key", true), 0, 50));
        Assert.Equal(1, port.Stops);
    }

    [Fact]
    public void FailedStopBlocksPulsesAndClearsSlot()
    {
        var rig = new Workspace();
        var port = new Port { FailStop = true };
        rig.Attach("A", port);
        rig.Update("A", Deck.Steam, new Dictionary<string, int> { ["X"] = 1 }, new Dictionary<string, Calibration>());
        Assert.Throws<IOException>(() => rig.Remove("A"));
        Assert.False(rig.Active("A", "X"));
        Assert.Throws<InvalidOperationException>(() => rig.Feedback(new("A", "X", true), 1000, 50));
        port.FailStop = false;
        rig.StopFeedback("A");
        Assert.Equal(2, port.Stops);
    }

    [Fact]
    public void DisabledFeedbackStopsPort()
    {
        var rig = new Workspace();
        var port = new Port();
        rig.Attach("A", port);
        Assert.Null(rig.Feedback(new("A", "X", true), 0, 0));
        Assert.Equal(1, port.Stops);
    }

    [Fact]
    public void FaultHaltsOnlyMatchingRoute()
    {
        var output = new RecordingControllerActionOutput();
        using var first = new AxisDispatcher(Route, output, 1);
        using var second = new AxisDispatcher(Route, output, 1);
        first.Forward(0, 0);
        output.RaiseFault(Assert.Single(output.Started), new IOException());
        Assert.Throws<InvalidOperationException>(() => first.Forward(1, 100));
        Assert.True(second.Forward(1, 100));
    }

    [Fact]
    public void FailedCleanupCanBeRetried()
    {
        var output = new RecordingControllerActionOutput { ReleaseSucceeds = false };
        using var dispatcher = new AxisDispatcher(Route, output, 1);
        Assert.Throws<InvalidOperationException>(() => dispatcher.Dispose());
        output.ReleaseSucceeds = true;
        dispatcher.Dispose();
        Assert.Equal(2, output.ReleasedScopes.Count);
    }

    private static CreativeRoute Route => new("Fixture", 1, 7, "/level", 8000);

    [Theory]
    [InlineData("", "/level", 8000)]
    [InlineData("Fixture", "/foo/*", 8000)]
    [InlineData("Fixture", "/foo//bar", 8000)]
    [InlineData("Fixture", "/level", 65536)]
    [InlineData("Fixture", "/level", 0)]
    public void InvalidDestination(string name, string path, int port) =>
        Assert.Throws<ArgumentException>(() => new CreativeRoute(name, 1, 7, path, port).Plan(0));

    [Fact]
    public void DispatchCoalescesAndReleasesScope()
    {
        var output = new RecordingControllerActionOutput();
        using var dispatcher = new AxisDispatcher(Route, output, 1);
        Assert.True(dispatcher.Forward(0, 0));
        Assert.False(dispatcher.Forward(1, 49));
        Assert.False(dispatcher.Forward(0, 50));
        Assert.True(dispatcher.Forward(1, 51));
        var request = output.Started.Last();
        Assert.Equal("Fixture", request.Sequence.Steps[0].Target);
        Assert.Equal("cc:1:7:127", request.Sequence.Steps[0].Value);
        Assert.Equal("127.0.0.1", request.Sequence.Steps[1].Target);
        Assert.Equal("1.000000", request.Sequence.Steps[1].Arguments);
        dispatcher.Dispose();
        Assert.Equal(request.ScopeId, Assert.Single(output.ReleasedScopes));
        Assert.Throws<InvalidOperationException>(() => dispatcher.Forward(0, 100));
    }

    [Fact]
    public void DeclinedRouteStops()
    {
        var output = new RecordingControllerActionOutput { AcceptStarts = false };
        using var dispatcher = new AxisDispatcher(Route, output, 1);
        Assert.False(dispatcher.Forward(0, 0));
        Assert.Single(output.ReleasedScopes);
        Assert.Throws<InvalidOperationException>(() => dispatcher.Forward(0, 100));
    }

    [Fact]
    public void EngineMatchesAndDetaches()
    {
        var bank = InputLayerDefinition.Create(0);
        bank.Bindings.Add(new() { ControlId = new ControlId("A"), PressAction = KeyboardActionDefinition.Hold("F8") });
        using var engine = new BankRehearsal("pad", Deck.Steam, bank);
        Assert.Throws<InvalidOperationException>(() => engine.Process(new("other", "A", true)));
        Assert.Equal(MappingDisposition.Rehearsal, engine.Process(new("pad", "A", true)).Disposition);
        Assert.Equal(MappingDisposition.Rehearsal, engine.Process(new("pad", "A", false)).Disposition);
        engine.Dispose();
        Assert.Throws<ObjectDisposedException>(() => engine.Process(new("pad", "A", true)));
    }
}
