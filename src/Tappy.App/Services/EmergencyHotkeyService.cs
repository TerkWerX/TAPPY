using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Tappy.Windows;

namespace Tappy.App.Services;

public sealed class EmergencyHotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 0x5450;
    private const uint ModNoRepeat = 0x4000;
    private readonly Func<IntPtr, int, uint, uint, bool> _registerHotKey;
    private readonly Func<IntPtr, int, bool> _unregisterHotKey;
    private HwndSource? _source;
    private IntPtr _window;
    private Action? _callback;

    public bool IsRegistered { get; private set; }

    public EmergencyHotkeyService() : this(RegisterHotKey, UnregisterHotKey) { }

    internal EmergencyHotkeyService(
        Func<IntPtr, int, uint, uint, bool> registerHotKey,
        Func<IntPtr, int, bool> unregisterHotKey)
    {
        _registerHotKey = registerHotKey ?? throw new ArgumentNullException(nameof(registerHotKey));
        _unregisterHotKey = unregisterHotKey ?? throw new ArgumentNullException(nameof(unregisterHotKey));
    }

    public bool Register(Window owner, Action callback, out string? error)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(callback);
        Dispose();
        error = null;
        _window = new WindowInteropHelper(owner).Handle;
        if (_window == IntPtr.Zero)
        {
            error = "The Tappy window handle is not ready.";
            return false;
        }

        _source = HwndSource.FromHwnd(_window);
        if (_source is null)
        {
            error = "The emergency hotkey message handler is not ready. Mouse and tray emergency stop remain available.";
            Dispose();
            return false;
        }

        _source.AddHook(WindowHook);
        if (!_registerHotKey(_window, HotkeyId,
            ProductIdentity.EmergencyHotKeyModifiers | ModNoRepeat, ProductIdentity.EmergencyHotKeyVirtualKey))
        {
            error = $"{ProductIdentity.EmergencyHotKeyDisplayText} could not be registered; another application may be using it. " +
                "Mouse and tray emergency stop remain available.";
            Dispose();
            return false;
        }

        _callback = callback;
        IsRegistered = true;
        return true;
    }

    internal IntPtr WindowHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (IsRegistered && message == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            _callback?.Invoke();
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (IsRegistered && _window != IntPtr.Zero)
        {
            _ = _unregisterHotKey(_window, HotkeyId);
        }

        _source?.RemoveHook(WindowHook);
        _source = null;
        _window = IntPtr.Zero;
        _callback = null;
        IsRegistered = false;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr window, int id);
}
