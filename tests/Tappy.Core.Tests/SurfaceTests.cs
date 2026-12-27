using Tappy.Core.Joyride;

namespace Tappy.Core.Tests;

public sealed class SurfaceTests
{
    [Theory]
    [InlineData("0-500=A 500-900=B")]
    [InlineData("0-500=A 501-900=A")]
    [InlineData("0-1001=B")]
    [InlineData("50-40=A")]
    [InlineData("0-50=")]
    public void BadZones(string text) => Assert.Throws<ArgumentException>(() => Zone.Parse(text));

    [Theory]
    [InlineData("Pad.A=Play Pad.A=Record")]
    [InlineData("A=B")]
    [InlineData("Pad.A+Pad.B+Pad.C=X")]
    public void BadRules(string text) => Assert.Throws<ArgumentException>(() => new Surface("", text));

    [Fact]
    public void CrossDeviceZoneAndDetach()
    {
        var rig = new Surface("900-1000=Boost", "Feet.Zone_Boost+Pad.A=Record Pad.A=Play");
        Assert.Empty(rig.Apply("Feet", [], -1, 0));
        rig.Apply("Pad", [], null, 0);
        Assert.Contains("Feet.Zone_BoostEnterUp", rig.Apply("Feet", [], 1, 1));
        Assert.Contains("Pad.A → Record", rig.Apply("Pad", ["A"], null, 2));
        Assert.Contains("Feet.Zone_BoostExitDown", rig.Apply("Feet", [], 0, 3));
        rig.Apply("Pad", [], null, 4);
        rig.Apply("Feet", [], 1, 5);
        rig.Remove("Feet");
        Assert.Contains("Pad.A → Play", rig.Apply("Pad", ["A"], null, 6));
    }

    [Theory]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void TimedLeader(int elapsed, bool matches)
    {
        var rig = new Surface("", "Left.A>Right.B=Save");
        rig.Apply("Left", [], null, 0);
        rig.Apply("Right", [], null, 0);
        rig.Apply("Left", ["A"], null, 0);
        Assert.Equal(matches, rig.Apply("Right", ["B"], null, elapsed).Contains("Right.B → Save"));
        rig.Apply("Right", [], null, elapsed);
        Assert.DoesNotContain("Right.B → Save", rig.Apply("Right", ["B"], null, elapsed));
    }

    [Fact]
    public void TapeSnapshotsAndDisconnects()
    {
        var tape = new Recording();
        var frame = new Dictionary<string, int> { ["LT"] = 200 };
        tape.Append(new(20, "Pad", Deck.Steam.Name, frame));
        frame.Clear();
        tape.Append(new(25, "Pad", Deck.Steam.Name, null));
        var copy = Recording.Read(tape.Export());
        Assert.Equal(200, copy.Frames[0].Sample!["LT"]);
        Assert.Null(copy.Frames[1].Sample);
        Assert.Throws<InvalidDataException>(() => tape.Append(new(15, "Pad", Deck.Steam.Name, null)));
    }

    [Theory]
    [InlineData("missing", 0)]
    [InlineData("LT", -1)]
    [InlineData("LT", 1001)]
    public void BadSamples(string key, int level) =>
        Assert.Throws<InvalidDataException>(() => new Recording().Append(new(0, "Pad", Deck.Steam.Name, new() { [key] = level })));

    [Fact]
    public void MixedAxesAndMissingSamples()
    {
        var rig = new Workspace();
        var deck = Deck.Catalog.Single(d => d.Name == "Rudder pedals");
        var input = new Dictionary<string, int> { ["BrakeR"] = 1000, ["BrakeL"] = 0 };
        rig.Update("Feet", deck, input, new Dictionary<string, Calibration>());
        Assert.Equal(1d, new AxisMix("BrakeR-BrakeL").Read(rig, "Feet"));
        Assert.Equal(0d, new AxisMix("BrakeR+BrakeL").Read(rig, "Feet"));
        Assert.Equal(1d, new AxisMix("BrakeL-").Read(rig, "Feet"));
        Assert.Equal(-1d, new AxisMix("BrakeL+").Read(rig, "Feet"));
        Assert.Null(new AxisMix("LT").Read(rig, "Feet"));
        Assert.Throws<ArgumentException>(() => new AxisMix("BrakeR+LT"));
    }

    [Fact]
    public void AntiDeadRetainsNeutralAndBounds()
    {
        var c = new Calibration(AntiDead: .25);
        Assert.Equal(0, c.Apply(500));
        Assert.InRange(c.Apply(526), .25, .26);
        Assert.Equal(-1, c.Apply(0));
        Assert.Throws<ArgumentException>(() => new Calibration(AntiDead: 1).Apply(0));
    }

    [Fact]
    public void HeldWatchResetsOnReleaseAndDetach()
    {
        var watch = new HoldWatch();
        Assert.Empty(watch.Observe("A", ["Key"], 0));
        Assert.Empty(watch.Observe("B", ["Key"], 29999));
        Assert.Equal("A.Key", Assert.Single(watch.Observe("A", ["Key"], 30000)));
        Assert.Empty(watch.Observe("A", [], 30001));
        watch.Remove("B");
        Assert.Empty(watch.Observe("B", ["Key"], 80000));
    }

    [Fact]
    public void RecordingLimitsAreEnforced()
    {
        var tape = new Recording();
        for (int i = 0; i < Recording.Limit; i++)
            tape.Append(new(i, "Pad", Deck.Steam.Name, null));
        Assert.Throws<InvalidDataException>(() => tape.Append(new(10001, "Pad", Deck.Steam.Name, null)));
        Assert.Throws<InvalidDataException>(() => Recording.Read(new byte[Recording.MaxBytes + 1]));
    }

    [Fact]
    public void ConflictingHoldsAreSuppressed()
    {
        var surface = new Surface("", "Keys.Shift+Pad.A=Save Midi.Pad1+Pad.A=Delete");
        surface.SetExternal("Keys.Shift Midi.Pad1");
        surface.Apply("Pad", [], null, 0);
        Assert.Equal("Pad.A • conflicting modifiers", Assert.Single(surface.Apply("Pad", ["A"], null, 1)));
        surface.SetExternal("Midi.Pad1");
        surface.Apply("Pad", [], null, 2);
        Assert.Equal("Pad.A → Delete", Assert.Single(surface.Apply("Pad", ["A"], null, 3)));
        Assert.Throws<ArgumentException>(() => surface.SetExternal("Pad.A"));
    }

    [Fact]
    public void RepeatDoesNotBurstOrSurviveRelease()
    {
        var surface = new Surface("", "Pad.A=Next@100");
        surface.Apply("Pad", [], null, 0);
        Assert.Single(surface.Apply("Pad", ["A"], null, 10));
        Assert.Empty(surface.Apply("Pad", ["A"], null, 109));
        Assert.Single(surface.Apply("Pad", ["A"], null, 110));
        Assert.Single(surface.Apply("Pad", ["A"], null, 2000));
        Assert.Equal("Pad.ARelease", Assert.Single(surface.Apply("Pad", [], null, 2100)));
        Assert.Empty(surface.Apply("Pad", [], null, 2200));
        Assert.Throws<ArgumentException>(() => new Surface("", "Pad.A=Next@0"));
    }

    [Fact]
    public void BankBundleRetainsLayoutAndRejectsConflicts()
    {
        var bank = Tappy.Core.Models.InputLayerDefinition.Create(0);
        bank.Bindings.Add(new() { ControlId = new Tappy.Core.Input.ControlId("A"), PressAction = Tappy.Core.Models.KeyboardActionDefinition.Tap("F8") });
        var slots = new Dictionary<string, Tappy.Core.Models.InputLayerDefinition> { ["Pilot / Xbox"] = bank };
        var loaded = LinkedBanks.Decode(LinkedBanks.Encode(slots));
        Assert.Equal("Xbox", loaded["Pilot / Xbox"].Deck.Name);
        Assert.Single(loaded["Pilot / Xbox"].Bank.Bindings);
        slots.Add("pilot / Steam Controller 2026", bank);
        Assert.Throws<InvalidDataException>(() => LinkedBanks.Encode(slots));
        slots.Clear();
        slots.Add("Other / Rudder pedals", bank);
        Assert.Throws<InvalidDataException>(() => LinkedBanks.Encode(slots));
    }

    [Fact]
    public void LongMultiSlotRun()
    {
        var rig = new Surface("", "S1.A+S2.B=Test");
        for (int i = 0; i < 50000; i++)
            rig.Apply("S" + i % 8, i % 16 < 8 ? ["A"] : ["B"], null, i);
        Assert.Equal(8, rig.Held.Count());
        for (int i = 0; i < 8; i++) rig.Remove("S" + i);
        Assert.Empty(rig.Held);
    }

    [Fact]
    public void TrailingValueIsLatestAndNeverSentAfterStop()
    {
        var output = new RecordingControllerActionOutput();
        using var d = new AxisDispatcher(new("Fixture", 1, 7, "/level", 8000), output, 1);
        Assert.True(d.Forward(-1, 0));
        Assert.False(d.Forward(0, 10));
        Assert.False(d.Forward(1, 30));
        Assert.False(d.Flush(49));
        Assert.True(d.Flush(50));
        Assert.Equal("cc:1:7:127", output.Started.Last().Sequence.Steps[0].Value);
        Assert.False(d.Forward(-1, 60));
        d.Dispose();
        Assert.False(d.Flush(100));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 8192)]
    [InlineData(1, 16383)]
    public void HighResolution(double input, int expected)
    {
        var pair = new CreativeRoute("Test", 1, 7, "/path", 8000).HighResolution(input);
        Assert.Equal(39, pair.Fine.Data1);
        Assert.Equal(expected, pair.Coarse.Data2 * 128 + pair.Fine.Data2);
    }
}
