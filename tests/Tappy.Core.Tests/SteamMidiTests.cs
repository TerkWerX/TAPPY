using Tappy.Core.Joyride;
using Tappy.Core.Output;

namespace Tappy.Core.Tests;

public sealed class SteamMidiTests
{
    private readonly Workspace rig = new();
    private readonly SteamMidi voice = new(SteamMidi.DefaultMap, 10, 96);

    private MidiShortMessage[] Frame(Dictionary<string, int> sample)
    {
        rig.Update("pad", Deck.Steam, sample, new Dictionary<string, Calibration>());
        return voice.Update(rig, "pad", true);
    }

    [Fact]
    public void BothPadsSlideLiftAndStop()
    {
        Assert.Empty(Frame([]));
        var sample = new Dictionary<string, int>
        {
            ["LeftTouch"] = 1,
            ["RightTouch"] = 1,
            ["LeftPadX"] = 0,
            ["LeftPadY"] = 0,
            ["RightPadX"] = 1000,
            ["RightPadY"] = 1000
        };
        var first = Frame(sample);
        Assert.Contains(first, m => m.IsNoteOn && m.Data1 == 72);
        Assert.Contains(first, m => m.IsNoteOn && m.Data1 == 103);
        Assert.Equal(4, first.Count(m => m.Kind == MidiShortMessageKind.ControlChange));
        Assert.All(first, m => Assert.Equal(10, m.Channel));
        Assert.Empty(Frame(sample));
        sample["LeftPadX"] = 1000;
        var slide = Frame(sample);
        Assert.Equal(MidiShortMessageKind.NoteOff, slide.First().Kind);
        Assert.Equal(72, slide.First().Data1);
        Assert.Equal(75, slide.Last().Data1);
        sample.Remove("LeftTouch");
        var lift = Frame(sample);
        Assert.Contains(lift, m => m.Kind == MidiShortMessageKind.NoteOff && m.Data1 == 75);
        Assert.DoesNotContain(lift, m => m.Data1 == 103);
        var stop = voice.Stop();
        Assert.Contains(stop, m => m.Kind == MidiShortMessageKind.NoteOff && m.Data1 == 103);
        Assert.Empty(voice.Stop());
    }

    [Fact]
    public void EveryLogicalButtonHasIndependentNote()
    {
        Frame([]);
        var all = Deck.Steam.Digital.ToDictionary(key => key, _ => 1);
        var notes = Frame(all);
        Assert.Equal(all.Count, notes.Select(n => n.Data1).Distinct().Count());
        Assert.All(notes, n => Assert.True(n.IsNoteOn && n.Data2 == 96));
        Assert.Equal(all.Count, Frame([]).Length);
    }

    [Fact]
    public void RearButtonHeldAtStartupMustBeReleased()
    {
        Assert.Empty(Frame(new() { ["R5"] = 1 }));
        Assert.Empty(Frame(new() { ["R5"] = 1 }));
        Assert.Empty(Frame([]));
        Assert.True(Assert.Single(Frame(new() { ["R5"] = 1 })).IsNoteOn);
    }

    [Fact]
    public void InitialTouchMustLiftAndPressureReturnsToZero()
    {
        var sample = new Dictionary<string, int>
        {
            ["LeftTouch"] = 1,
            ["LeftPadX"] = 0,
            ["LeftPadY"] = 0,
            ["LeftPressure"] = 1000
        };
        Assert.Empty(Frame(sample));
        sample["LeftPadX"] = 1000;
        Assert.Empty(Frame(sample));
        Assert.Empty(Frame([]));
        Assert.Contains(Frame(sample), m => m.IsNoteOn);
        Assert.Contains(Frame([]), m => m.Kind == MidiShortMessageKind.ControlChange && m.Data2 == 0);
    }

    [Fact]
    public void ButtonCcResetsOnStop()
    {
        var cc = new SteamMidi("R4=C20", 1, 100);
        Frame([]);
        cc.Update(rig, "pad", false);
        Frame(new() { ["R4"] = 1 });
        Assert.Equal(127, Assert.Single(cc.Update(rig, "pad", false)).Data2);
        Assert.Equal(0, Assert.Single(cc.Stop()).Data2);
    }

    [Theory]
    [InlineData("A=N36 B=N36")]
    [InlineData("A=N36 A=C10")]
    [InlineData("LeftPadX=N45")]
    [InlineData("R4=C120")]
    [InlineData("LeftCell17=N1")]
    [InlineData("R4=N128")]
    public void RejectsInvalidAssignments(string map) =>
        Assert.Throws<ArgumentException>(() => new SteamMidi(map, 1, 100));
}
