using Tappy.Windows.Input;

namespace Tappy.Windows.Tests;

public sealed class KeyboardReleaseStateTests
{
    [Fact]
    public void Read_uses_only_down_bit_and_preserves_the_existing_exclusions()
    {
        var queried = new List<int>();
        var state = KeyboardReleaseState.Read(key =>
        {
            queried.Add(key);
            return 1; // history/toggle bit alone must not block identification
        });

        Assert.True(state.AllReleased);
        Assert.Null(state.HeldVirtualKey);
        Assert.Contains(0x03, queried);
        Assert.Contains(0x23, queried);
        Assert.Contains(0xFE, queried);
        Assert.DoesNotContain(queried, key => key is < 0x03 or > 0xFE or >= 0x04 and <= 0x07 or >= 0xC3 and <= 0xDA);
    }

    [Fact]
    public void Read_reports_first_blocking_key_without_reading_or_retaining_a_sequence()
    {
        var queried = new List<int>();
        var state = KeyboardReleaseState.Read(key =>
        {
            queried.Add(key);
            return key == 0x23 ? unchecked((short)0x8000) : (short)0;
        });

        Assert.False(state.AllReleased);
        Assert.Equal((ushort)0x23, state.HeldVirtualKey);
        Assert.Equal(0x23, queried[^1]);
        Assert.True(KeyboardReleaseState.Read(_ => 0).AllReleased);
    }

    [Theory]
    [InlineData(0x23, "End")]
    [InlineData(0x61, "Numpad 1")]
    [InlineData(0x87, "F24")]
    [InlineData(0x10, "Shift")]
    [InlineData(0xA1, "Right Shift")]
    [InlineData(0x90, "Num Lock")]
    [InlineData(0x41, "A")]
    [InlineData(0xFE, "VK 0x00FE")]
    public void Refusal_names_windows_key_without_attributing_it_to_selected_device(int key, string name)
    {
        var message = KeyboardReleaseState.Held((ushort)key).IdentificationRefusalMessage();

        Assert.Contains($"Windows reports {name} as held", message);
        Assert.Contains("all keyboards", message);
        Assert.Contains("with the mouse", message);
        Assert.Contains("will not clear keys automatically", message);
        if (key == 0x23)
        {
            Assert.Contains("Num Lock off", message);
            Assert.Contains("1/End with no modifiers", message);
        }
        else
        {
            Assert.DoesNotContain("1/End", message);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(0xC3)]
    [InlineData(0xDA)]
    [InlineData(0xFF)]
    public void Held_rejects_keys_outside_the_existing_gate(int key) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => KeyboardReleaseState.Held((ushort)key));

    [Fact]
    public void Unknown_blocker_stays_blocked_without_inventing_a_key_name()
    {
        var state = KeyboardReleaseState.UnknownHeldKey;
        Assert.False(state.AllReleased);
        Assert.Null(state.HeldVirtualKey);
        Assert.Contains("Release every keyboard", state.IdentificationRefusalMessage());
        Assert.DoesNotContain("End", state.IdentificationRefusalMessage());
        Assert.Throws<InvalidOperationException>(() => KeyboardReleaseState.Released.IdentificationRefusalMessage());
    }
}
