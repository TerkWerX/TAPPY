using Tappy.App.Services;

namespace Tappy.App.Tests;

public sealed class SessionMarkerTests
{
    [Theory]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("{ broken")]
    [InlineData("{}")]
    public void An_existing_damaged_marker_is_an_unclean_session_not_a_clean_start(string content)
    {
        var root = Path.Combine(Path.GetTempPath(), $"Tappy-SessionMarkerTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "running-session.json"), content);
            Assert.NotNull(new SessionMarker(root).Begin());
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void Unsafe_output_state_preserves_recovery_marker_until_a_safe_completion()
    {
        var root = Path.Combine(Path.GetTempPath(), $"Tappy-SessionMarkerTests-{Guid.NewGuid():N}");
        try
        {
            var marker = new SessionMarker(root);
            Assert.Null(marker.Begin());

            Assert.False(marker.TryComplete(outputStateConfirmedSafe: false));
            var nextLaunch = new SessionMarker(root).Begin();
            Assert.NotNull(nextLaunch);

            Assert.True(marker.TryComplete(outputStateConfirmedSafe: true));
            Assert.Null(new SessionMarker(root).Begin());
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
