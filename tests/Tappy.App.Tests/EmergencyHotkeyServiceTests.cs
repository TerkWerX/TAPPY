using System.Windows;
using System.Windows.Interop;
using Tappy.App.Services;
using Tappy.Windows;

namespace Tappy.App.Tests;

// Fake only the registration APIs: these tests never reserve a real global
// shortcut, read keyboard input, or inject output. WPF windows stay hidden.
public sealed class EmergencyHotkeyServiceTests
{
    [Fact]
    public Task Registers_canonical_shortcut_without_repeat_and_unregisters_once() => WpfTestHost.RunAsync(() =>
    {
        var native = new FakeRegistration();
        using var service = new EmergencyHotkeyService(native.Register, native.Unregister);
        WithHiddenWindow(window =>
        {
            Assert.True(service.Register(window, () => { }, out var error));
            Assert.Null(error);
            Assert.True(service.IsRegistered);
            var registration = Assert.Single(native.Registered);
            Assert.Equal(new WindowInteropHelper(window).Handle, registration.Window);
            Assert.Equal(0x5450, registration.Id);
            Assert.Equal(ProductIdentity.EmergencyHotKeyModifiers | 0x4000u, registration.Modifiers);
            Assert.Equal(0x4003u, registration.Modifiers);
            Assert.Equal(0x1Bu, registration.VirtualKey);
            service.Dispose();
            service.Dispose();
            Assert.False(service.IsRegistered);
            Assert.Equal((registration.Window, registration.Id), Assert.Single(native.Unregistered));
        });
    });

    [Fact]
    public Task Missing_window_handle_does_not_attempt_registration() => WpfTestHost.RunAsync(() =>
    {
        var native = new FakeRegistration();
        using var service = new EmergencyHotkeyService(native.Register, native.Unregister);
        var window = new Window();
        try
        {
            Assert.False(service.Register(window, () => { }, out var error));
            Assert.NotNull(error);
            Assert.False(service.IsRegistered);
            Assert.Empty(native.Registered);
            Assert.Empty(native.Unregistered);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Failed_registration_reports_new_shortcut_and_retains_mouse_tray_recovery() => WpfTestHost.RunAsync(() =>
    {
        var native = new FakeRegistration { Succeed = false };
        using var service = new EmergencyHotkeyService(native.Register, native.Unregister);
        WithHiddenWindow(window =>
        {
            var callbacks = 0;
            Assert.False(service.Register(window, () => callbacks++, out var error));
            Assert.False(service.IsRegistered);
            Assert.Contains(ProductIdentity.EmergencyHotKeyDisplayText, error);
            Assert.Contains("Mouse and tray emergency stop remain available", error);
            Assert.False(DeliverHotkey(service));
            Assert.Equal(0, callbacks);
            service.Dispose();
            Assert.Empty(native.Unregistered);

            native.Succeed = true;
            Assert.True(service.Register(window, () => callbacks++, out error));
            Assert.Null(error);
            Assert.True(DeliverHotkey(service));
            Assert.Equal(1, callbacks);
            service.Dispose();
        });
    });

    [Fact]
    public Task Only_matching_hotkey_messages_invoke_emergency_stop() => WpfTestHost.RunAsync(() =>
    {
        var native = new FakeRegistration();
        using var service = new EmergencyHotkeyService(native.Register, native.Unregister);
        WithHiddenWindow(window =>
        {
            var callbacks = 0;
            Assert.True(service.Register(window, () => callbacks++, out _));
            Assert.False(DeliverHotkey(service, message: 0x0100));
            Assert.False(DeliverHotkey(service, id: 0x5451));
            Assert.Equal(0, callbacks);
            Assert.True(DeliverHotkey(service));
            Assert.Equal(1, callbacks);
            service.Dispose();
        });
    });

    [Fact]
    public Task Reregistering_releases_previous_registration_and_replaces_callback() => WpfTestHost.RunAsync(() =>
    {
        var native = new FakeRegistration();
        using var service = new EmergencyHotkeyService(native.Register, native.Unregister);
        WithHiddenWindow(window =>
        {
            var oldCallbacks = 0;
            var newCallbacks = 0;
            Assert.True(service.Register(window, () => oldCallbacks++, out _));
            Assert.True(service.Register(window, () => newCallbacks++, out _));
            Assert.Single(native.Unregistered);
            Assert.Equal(2, native.Registered.Count);
            Assert.True(DeliverHotkey(service));
            Assert.Equal(0, oldCallbacks);
            Assert.Equal(1, newCallbacks);
            service.Dispose();
            Assert.Equal(2, native.Unregistered.Count);
        });
    });

    [Fact]
    public Task Disposed_registration_does_not_handle_queued_hotkey_messages() => WpfTestHost.RunAsync(() =>
    {
        var native = new FakeRegistration();
        using var service = new EmergencyHotkeyService(native.Register, native.Unregister);
        WithHiddenWindow(window =>
        {
            var callbacks = 0;
            Assert.True(service.Register(window, () => callbacks++, out _));
            service.Dispose();
            Assert.False(DeliverHotkey(service));
            Assert.Equal(0, callbacks);
        });
    });

    private static bool DeliverHotkey(EmergencyHotkeyService service, int message = 0x0312, int id = 0x5450)
    {
        var handled = false;
        service.WindowHook(IntPtr.Zero, message, new IntPtr(id), IntPtr.Zero, ref handled);
        return handled;
    }

    private static void WithHiddenWindow(Action<Window> action)
    {
        var window = new Window { ShowInTaskbar = false };
        try
        {
            _ = new WindowInteropHelper(window).EnsureHandle();
            action(window);
        }
        finally { window.Close(); }
    }

    private sealed class FakeRegistration
    {
        public bool Succeed { get; set; } = true;
        public List<(IntPtr Window, int Id, uint Modifiers, uint VirtualKey)> Registered { get; } = [];
        public List<(IntPtr Window, int Id)> Unregistered { get; } = [];

        public bool Register(IntPtr window, int id, uint modifiers, uint virtualKey)
        {
            Registered.Add((window, id, modifiers, virtualKey));
            return Succeed;
        }

        public bool Unregister(IntPtr window, int id)
        {
            Unregistered.Add((window, id));
            return true;
        }
    }
}
