using Tappy.App.Runtime;
using Tappy.Core.Input;
using Tappy.Windows.Input;
using Tappy.Windows.Profiles;

namespace Tappy.App.Tests;

public sealed partial class InputLifecycleRegressionTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task Only_clean_primary_profile_startup_restores_automatically_and_recovery_keeps_assignments(
        bool allowStartupRestore, bool corruptPrimary)
    {
        var root = NewRoot();
        try
        {
            var descriptor = DeviceDescriptorSanitizer.CreateKeyboard((nint)41, @"\\?\HID#VID_1234&PID_5678#RECOVERY");
            var devices = new KeyboardEnumerator(descriptor);
            var host = new TestHost();
            var output = new RecordingKeyboard();
            var store = new AtomicProfileStore(root);
            var id = ControlId.FromRawInputKeyboard(0x4F).Value;
            await using (var first = new DeviceAwareControllerRuntime(
                new RawInputKeyboardProvider(devices, host, keyboardIsNeutral: () => true), output, store))
            {
                await first.InitializeAsync();
                first.BeginIdentification(first.Devices.Single());
                host.EmitKey(41, RawKeyboardFlags.Make);
                host.EmitKey(41, RawKeyboardFlags.Break);
                Assert.True(first.ConfirmController().Succeeded);
                Assert.True(first.AssignMapping(id, "F24").Succeeded);
                await first.SaveProfileAsync();
                await first.SaveProfileAsync(); // Establish the last-known-good copy.
            }
            if (corruptPrimary) { File.WriteAllText(store.GetProfilePath("default"), "{ corrupt"); }
            var restartedHost = new TestHost();
            await using var restarted = new DeviceAwareControllerRuntime(
                new RawInputKeyboardProvider(devices, restartedHost, keyboardIsNeutral: () => true),
                output, store, allowStartupRestore: allowStartupRestore);
            RuntimeState? state = null;
            restarted.StateChanged += (_, next) => state = next;
            await restarted.InitializeAsync();
            restarted.PollRememberedReconnect();
            restarted.RefreshDevices();
            restarted.PollRememberedReconnect();
            Assert.Equal(allowStartupRestore && !corruptPrimary, state!.IsConfirmed);
            Assert.True(restarted.IsRehearsal);
            Assert.Equal(0, output.Down);
            if (!state.IsConfirmed)
            {
                Assert.Null(restarted.ReservedDevice);
                Assert.True(restarted.BeginIdentification(restarted.Devices.Single()).Succeeded);
                restartedHost.EmitKey(41, RawKeyboardFlags.Make);
                restartedHost.EmitKey(41, RawKeyboardFlags.Break);
                Assert.True(restarted.ConfirmController().Succeeded);
            }
            Assert.NotNull(restarted.GetControllerAction(id));
            Assert.Equal(0, output.Down);
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
