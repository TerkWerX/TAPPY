using Tappy.Core.Input;

namespace Tappy.Windows.Input;

/// <summary>
/// One pre-arm Windows key-state check, not a key listener or typing history.
/// Retains at most the first blocking virtual key for transient UI feedback.
/// A blocked result never permits capture, even when the key is unknown.
/// </summary>
public sealed class KeyboardReleaseState
{
    private KeyboardReleaseState(bool allReleased, ushort? heldVirtualKey = null)
    {
        AllReleased = allReleased;
        HeldVirtualKey = heldVirtualKey;
    }

    public static KeyboardReleaseState Released { get; } = new(true);

    public static KeyboardReleaseState UnknownHeldKey { get; } = new(false);

    public bool AllReleased { get; }

    public ushort? HeldVirtualKey { get; }

    public static KeyboardReleaseState Held(ushort virtualKey)
    {
        if (!IsMonitoredKey(virtualKey))
        {
            throw new ArgumentOutOfRangeException(nameof(virtualKey));
        }

        return new KeyboardReleaseState(false, virtualKey);
    }

    internal static KeyboardReleaseState Read(Func<int, short> getAsyncKeyState)
    {
        ArgumentNullException.ThrowIfNull(getAsyncKeyState);
        for (var virtualKey = 0x03; virtualKey <= 0xFE; virtualKey++)
        {
            // Preserve the existing gate: exclude mouse/undefined 04-07 and
            // the gamepad range, but keep VK_CANCEL (Ctrl+Break).
            if (IsMonitoredKey(virtualKey) && (getAsyncKeyState(virtualKey) & 0x8000) != 0)
            {
                return Held((ushort)virtualKey);
            }
        }

        return Released;
    }

    internal string IdentificationRefusalMessage()
    {
        if (AllReleased)
        {
            throw new InvalidOperationException("A released keyboard cannot explain a neutral-state refusal.");
        }

        if (HeldVirtualKey is not { } virtualKey)
        {
            return "Nothing was armed. Release every keyboard and controller control, then try again with the mouse; refresh the device list if everything is already neutral.";
        }

        var name = virtualKey switch
        {
            0x03 => "Ctrl+Break",
            0x0C => "Clear",
            0x10 => "Shift",
            0x11 => "Ctrl",
            0x12 => "Alt",
            0x13 => "Pause",
            0x5B => "Left Windows",
            0x5C => "Right Windows",
            0x90 => "Num Lock",
            0x91 => "Scroll Lock",
            0xA0 => "Left Shift",
            0xA1 => "Right Shift",
            0xA2 => "Left Ctrl",
            0xA3 => "Right Ctrl",
            0xA4 => "Left Alt",
            0xA5 => "Right Alt",
            _ => KeyboardPacketNormalizer.ResolveMetadata(virtualKey, 0, ExtendedKeyKind.None).DisplayName,
        };
        var message = $"Nothing was armed: Windows reports {name} as held. The check covers all keyboards. " +
            "Release all keys, then retry Identify with the mouse.";
        if (virtualKey == 0x23)
        {
            message += " If no key is physically down, tap and release End once in blank Notepad. On a numpad: turn Num Lock off, tap and release 1/End with no modifiers held, then turn Num Lock back on. Tappy will not clear keys automatically.";
        }
        else
        {
            message += " If all keys are physically released, try pressing and releasing the named key once in a blank document, then retry. Tappy will not clear keys automatically.";
        }

        return message;
    }

    private static bool IsMonitoredKey(int key) =>
        key is >= 0x03 and <= 0xFE and not (>= 0x04 and <= 0x07) and not (>= 0xC3 and <= 0xDA);
}
