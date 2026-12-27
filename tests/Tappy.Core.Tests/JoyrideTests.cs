using Tappy.Core.Joyride;

namespace Tappy.Core.Tests;

public sealed class JoyrideTests
{
    private readonly Workspace rig = new();
    private readonly Dictionary<string, Calibration> settings = [];
    private IReadOnlyList<Change> Send(Dictionary<string, int> sample) => rig.Update("one", Deck.Steam, sample, settings);

    [Fact]
    public void CatalogHasUnambiguousControls()
    {
        Assert.Equal(10, Deck.Catalog.Count);
        foreach (var deck in Deck.Catalog)
            Assert.Equal(deck.Controls.Count(), deck.Controls.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains("Button128", Deck.Catalog.Last().Controls);
    }

    [Fact]
    public void CalibrationClampsAndFilters()
    {
        var c = new Calibration(100, 300, 900, .1, 2, true, .5);
        Assert.Equal(1, c.Apply(0));
        Assert.Equal(0, c.Apply(350));
        Assert.Equal(-.5, c.Apply(1000, 0));
        Assert.Equal(-.25, c.Apply(630), 5);
    }

    [Theory]
    [InlineData(0, 0, 100, 0)]
    [InlineData(0, 100, 100, 0)]
    [InlineData(0, 50, 100, 1)]
    [InlineData(0, 50, 100, double.NaN)]
    public void InvalidCalibrationRejected(int low, int center, int high, double dead) =>
        Assert.Throws<ArgumentException>(() => new Calibration(low, center, high, dead).Apply(0));

    [Fact]
    public void StartupAndHysteresis()
    {
        Assert.Empty(Send(new() { ["A"] = 1 }));
        Assert.False(Assert.Single(Send([])).Down);
        Assert.True(Assert.Single(Send(new() { ["LT"] = 900 })).Down);
        Assert.Empty(Send(new() { ["LT"] = 850 }));
        Assert.False(Assert.Single(Send(new() { ["LT"] = 780 })).Down);
    }

    [Fact]
    public void MotionRequiresGrip()
    {
        Send(new() { ["Pitch"] = 1000 });
        Assert.Null(rig.Axis("one", "Pitch"));
        Send(new() { ["Pitch"] = 1000, ["Grip"] = 1 });
        Assert.True(rig.Active("one", "PitchHigh"));
        Send(new() { ["Pitch"] = 1000 });
        Assert.False(rig.Active("one", "PitchHigh"));
    }

    [Theory]
    [InlineData(1000, 500, 0)]
    [InlineData(500, 0, 6)]
    [InlineData(0, 1000, 3)]
    public void TouchRadial(int x, int y, int sector)
    {
        Send(new() { ["LeftTouch"] = 1, ["PadX"] = x, ["PadY"] = y });
        Assert.True(rig.Active("one", $"Sector{sector}"));
        Send(new() { ["PadX"] = x, ["PadY"] = y });
        Assert.False(rig.Active("one", $"Sector{sector}"));
    }

    [Fact]
    public void FeedbackHasCooldownAndOptOut()
    {
        var change = new Change("one", "A", true);
        Assert.Null(rig.Feedback(change, 0, 0));
        Assert.Equal(new Pulse(1, 60), rig.Feedback(change, 1, 200));
        Assert.Null(rig.Feedback(change, 150, 20));
        Assert.NotNull(rig.Feedback(change, 151, 20));
    }

    [Fact]
    public void SlotsReleaseIndependently()
    {
        Send(new() { ["A"] = 1, ["LT"] = 1000 });
        rig.Update("two", Deck.Steam, new Dictionary<string, int> { ["A"] = 1 }, settings);
        Assert.Equal(2, rig.Remove("one").Count);
        Assert.Null(rig.Axis("one", "LT"));
        Assert.True(rig.Active("two", "A"));
        Assert.Empty(rig.Remove("one"));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 64)]
    [InlineData(1, 127)]
    public void CreativeRoutes(double value, int expected)
    {
        var packet = Workspace.Route(value, 16, 127, "/volume");
        Assert.Equal(expected, packet.Midi.Data2);
        Assert.Equal((float)((value + 1) / 2), System.Buffers.Binary.BinaryPrimitives.ReadSingleBigEndian(packet.Osc.AsSpan()[^4..]));
    }

    [Theory]
    [InlineData("X=A")]
    [InlineData("Button1=LeftX")]
    [InlineData("Button1=A Button2=A")]
    [InlineData("X=LeftX X=RightX")]
    [InlineData("")]
    public void RejectsInvalidAssignments(string rules) =>
        Assert.Throws<ArgumentException>(() => new Assignment(Deck.Steam, rules));

    [Fact]
    public void RemapsAndDropsUnusedControls()
    {
        var assignment = new Assignment(Deck.Steam, "X=LeftX Button1=L4");
        var mapped = assignment.Translate(new Dictionary<string, int> { ["X"] = 765, ["Button1"] = 1000, ["Button2"] = 1000 });
        Assert.Equal(2, mapped.Count);
        Assert.Equal(765, mapped["LeftX"]);
        Assert.Equal(1000, mapped["L4"]);
        Assert.Empty(assignment.Translate(new Dictionary<string, int>()));
    }

    [Fact]
    public void LongPanelRehearsal()
    {
        var panel = Deck.Catalog.Last();
        var sample = new Dictionary<string, int>();
        rig.Update("box", panel, sample, settings);
        for (int i = 0; i < 20000; i++)
        {
            sample["Button128"] = i % 2 == 0 ? 1 : 0;
            Assert.Equal(i % 2 == 0, Assert.Single(rig.Update("box", panel, sample, settings)).Down);
        }
        Assert.Empty(rig.Remove("box"));
    }
}
