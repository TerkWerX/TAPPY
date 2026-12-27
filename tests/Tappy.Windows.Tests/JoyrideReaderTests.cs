using Tappy.Windows.Input;

namespace Tappy.Windows.Tests;

public sealed class JoyrideReaderTests
{
    [Theory]
    [InlineData(65535, null)]
    [InlineData(35999, "Hat0")]
    [InlineData(4500, "Hat1")]
    public void DecodesClassicReport(int angle, string? hat)
    {
        var reader = new JoyrideReader(0, "Fake", 32, 17, Enumerable.Repeat((50, 150), 6).ToArray());
        var report = new uint[13];
        report[2] = 100;
        report[4] = 200;
        report[8] = 0x80000001;
        report[10] = (uint)angle;
        var values = reader.Decode(report);
        Assert.Equal(500, values["X"]);
        Assert.Equal(1000, values["Z"]);
        Assert.False(values.ContainsKey("R"));
        Assert.True(values.ContainsKey("Button32"));
        Assert.Equal(hat, values.Keys.SingleOrDefault(k => k.StartsWith("Hat", StringComparison.Ordinal)));
    }
}
