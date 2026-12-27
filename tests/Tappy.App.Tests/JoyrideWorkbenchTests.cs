using Tappy.App.Services;
using Tappy.Windows.Input;

namespace Tappy.App.Tests;

public sealed class JoyrideWorkbenchTests
{
    [Fact]
    public void PreviousStudioStateSurvivesDamageAndSave()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var file = Path.Combine(dir.FullName, "joyride.json");
            StudioData.SaveAt(file, new Dictionary<string, int> { ["A"] = 1 });
            StudioData.SaveAt(file, new Dictionary<string, int> { ["A"] = 2 });
            File.WriteAllText(file, "{");
            Assert.Equal(1, StudioData.ReadAt<Dictionary<string, int>>(file)["A"]);
            StudioData.SaveAt(file, new Dictionary<string, int> { ["A"] = 3 });
            Assert.Equal(3, StudioData.ReadAt<Dictionary<string, int>>(file)["A"]);
            Assert.Single(dir.GetFiles("*.damaged-*"));
            Assert.True(File.Exists(file + ".previous"));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void RejectChangedSlotsOrRanges()
    {
        var pad = new JoyrideReader(1, "Test", 2, 1, [(0, 10)]);
        Assert.True(pad.SameCapabilities(pad with { Ranges = [(0, 10)] }));
        Assert.False(pad.SameCapabilities(pad with { Ranges = [(0, 11)] }));
        Assert.False(pad.SameCapabilities(pad with { Product = 1 }));
        Assert.False(pad.SameCapabilities(pad with { Slot = 0 }));
        Assert.False(pad.SameCapabilities(null));
    }
}
