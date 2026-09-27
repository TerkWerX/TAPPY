using System.Windows;
using Tappy.App.Services;

namespace Tappy.App.Tests;

public sealed class WindowPlacementStoreTests
{
    [Theory]
    [InlineData("null")]
    [InlineData("{ bad json")]
    [InlineData("{\"Sizes\":null}")]
    [InlineData("{\"Sizes\":{\"Full\":null}}")]
    [InlineData("{\"Sizes\":{\"Full\":{\"Width\":-1,\"Height\":0}}}")]
    [InlineData("{\"Sizes\":{\"Full\":{\"Width\":1e999,\"Height\":600}},\"Left\":1e999,\"Top\":-1e999}")]
    [InlineData("{\"LastMode\":\"999\",\"Sizes\":{\"Full\":null,\"FULL\":null}}")]
    public async Task Damaged_cosmetic_settings_cannot_prevent_the_window_from_opening(string json)
    {
        var root = Path.Combine(Path.GetTempPath(), $"Tappy-PlacementTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "window-state.json");
            File.WriteAllText(path, json);
            await WpfTestHost.RunAsync(() =>
            {
                var store = new WindowPlacementStore(root);
                var window = new Window();
                store.Restore(window);
                Assert.True(double.IsFinite(window.Width) && window.Width > 0);
                Assert.True(double.IsFinite(window.Height) && window.Height > 0);
                Assert.True(double.IsFinite(window.Left));
                Assert.True(double.IsFinite(window.Top));
                Assert.Equal(WindowPresentationMode.Full, store.CurrentMode);
                Assert.Equal(json, File.ReadAllText(path)); // Load alone is non-destructive.
                window.Close();
            });
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
