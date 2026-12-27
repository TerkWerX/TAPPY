using Tappy.App.Runtime;
using Tappy.App.ViewModels;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Windows.Input;
using Tappy.Windows.Profiles;

namespace Tappy.App.Tests;

public sealed partial class DeviceAwareControllerRuntimeTests
{
    [Fact]
    public async Task Assessment_StartupFailureMustLeaveOtherProfilesIntact()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var first = new AtomicProfileStore(root);
            var second = new AtomicProfileStore(Path.Combine(root, "slot2"));
            var settings = Path.Combine(root, "slots.json");
            File.WriteAllText(settings, "2");
            File.WriteAllText(first.GetProfilePath("default"), "{");
            var host = new FakeMessageHost();
            var descriptor = DeviceDescriptorSanitizer.CreateKeyboard((nint)91, @"\\?\HID#VID_1000&PID_2000#LAYOUT_REGRESSION");
            DeviceAwareControllerRuntime Create(int i) => new(new RawInputKeyboardProvider(
                    new FakeEnumerator(descriptor), host, keyboardIsNeutral: () => true),
                    new RecordingOutput(), i == 1 ? first : second);
            await using (var seed = Create(2))
            {
                await seed.InitializeAsync();
                IdentifyAndConfirm(seed, host, (nint)91, 0x4F, 0x61);
                Assert.True(seed.AssignControllerAction(ControlId.FromRawInputKeyboard(0x4F).Value, TextAssignment("keep me")).Succeeded);
                await seed.SaveProfileAsync();
            }
            Assert.Single((await second.LoadAsync("default")).Controllers);
            await using var workspace = new ControllerWorkspace(Create, a => a(), settingsPath: settings);
            try { await workspace.InitializeAsync(); } catch (InvalidDataException) { }
            workspace.EmergencyStop("input initialization failure");
            workspace.EmergencyStop("application exit");
            _ = await workspace.SaveAsync();
            Assert.Single((await second.LoadAsync("default")).Controllers);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Assessment_RetryAfterRefusalShouldAllowDifferentKey()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var descriptor = DeviceDescriptorSanitizer.CreateKeyboard((nint)91, @"\\?\HID#VID_1000&PID_2000#LAYOUT_REGRESSION");
            var neutral = true;
            await using var runtime = new DeviceAwareControllerRuntime(new RawInputKeyboardProvider(
                    new FakeEnumerator(descriptor), host, keyboardIsNeutral: () => neutral),
                    new RecordingOutput(), new AtomicProfileStore(root));
            await runtime.InitializeAsync();
            var choice = runtime.Devices.Single();
            Assert.True(runtime.BeginIdentification(choice).Succeeded);
            neutral = false;
            host.Emit(Packet((nint)91, 0x4F, 0x61, RawKeyboardFlags.Make));
            Assert.False(runtime.BeginIdentification(choice).Succeeded);
            neutral = true;
            host.Emit(Packet((nint)91, 0x4F, 0x61, RawKeyboardFlags.Break));
            Assert.True(runtime.BeginIdentification(choice).Succeeded);
            host.Emit(Packet((nint)91, 0x50, 0x62, RawKeyboardFlags.Make));
            host.Emit(Packet((nint)91, 0x50, 0x62, RawKeyboardFlags.Break));
            var result = runtime.ConfirmController();
            Assert.True(result.Succeeded, result.Message);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Assessment_ChangingDeviceMustInvalidateConfirmation()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var a = DeviceDescriptorSanitizer.CreateKeyboard((nint)91, @"\\?\HID#VID_1000&PID_2000#DEVICE_A");
            var b = DeviceDescriptorSanitizer.CreateKeyboard((nint)92, @"\\?\HID#VID_3000&PID_4000#DEVICE_B");
            var provider = new RawInputKeyboardProvider(new FakeEnumerator(a, b), host, keyboardIsNeutral: () => true);
            var runtime = new DeviceAwareControllerRuntime(provider, new RecordingOutput(), new AtomicProfileStore(root));
            await using var vm = new MainViewModel(runtime, action => action());
            await vm.InitializeAsync();
            vm.SelectedDevice = vm.Devices.Single(d => d.VendorId == 0x1000);
            vm.BeginIdentification();
            host.Emit(Packet((nint)91, 0x4F, 0x61, RawKeyboardFlags.Make));
            host.Emit(Packet((nint)91, 0x4F, 0x61, RawKeyboardFlags.Break));
            Assert.True(vm.CanConfirmController);
            vm.SelectedDevice = vm.Devices.Single(d => d.VendorId == 0x3000);
            if (vm.CanConfirmController) vm.ConfirmController();
            Assert.False(provider.IsCaptureConfirmed, $"Confirmed handle {provider.CaptureTarget} after selecting B");
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Assessment_OneDeviceMustNotRestoreTwice()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var a = DeviceDescriptorSanitizer.CreateKeyboard((nint)91, @"\\?\HID#VID_1000&PID_2000#DEVICE_A");
            var b = DeviceDescriptorSanitizer.CreateKeyboard((nint)92, @"\\?\HID#VID_3000&PID_4000#DEVICE_B");
            var settings = Path.Combine(root, "slots.json");
            File.WriteAllText(settings, "2");
            DeviceAwareControllerRuntime Create(int i) => new(new RawInputKeyboardProvider(
                    new FakeEnumerator(a, b), host, keyboardIsNeutral: () => true),
                    new RecordingOutput(), new AtomicProfileStore(Path.Combine(root, $"slot{i}")));
            async Task Activate(ControllerWorkspace workspace, int vendor, int handle)
            {
                var vm = (await workspace.AddAsync()).ViewModel;
                vm.SelectedDevice = vm.Devices.Single(d => d.VendorId == vendor);
                vm.BeginIdentification();
                host.Emit(Packet((nint)handle, 0x4F, 0x61, RawKeyboardFlags.Make));
                host.Emit(Packet((nint)handle, 0x4F, 0x61, RawKeyboardFlags.Break));
                Assert.True(vm.CanConfirmController, vm.IdentificationStatus);
                vm.ConfirmController();
                Assert.True(vm.HasActiveDeviceTab, vm.IdentificationStatus);
            }
            await using (var workspace = new ControllerWorkspace(Create, a => a(), settingsPath: settings))
            {
                await workspace.InitializeAsync();
                await Activate(workspace, 0x1000, 91);
                await Activate(workspace, 0x3000, 92);
                workspace.EmergencyStop("stop");
                await Activate(workspace, 0x3000, 92);
                workspace.EmergencyStop("exit");
                Assert.True(await workspace.SaveAsync());
            }
            await using var restarted = new ControllerWorkspace(Create, a => a(), settingsPath: settings);
            await restarted.InitializeAsync();
            restarted.Poll();
            restarted.Poll();
            Assert.Single(restarted.Tabs, t => t.Runtime.ReservedDevice?.VendorId == 0x3000 && t.ViewModel.HasActiveDeviceTab);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Engineering_DuplicateChoiceRetainsBothProfilesAndRestoresChosenSlot()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var device = DeviceDescriptorSanitizer.CreateKeyboard((nint)91, @"\\?\HID#VID_1000&PID_2000#DUPLICATE");
            var settings = Path.Combine(root, "slots.json");
            File.WriteAllText(settings, "2");
            AtomicProfileStore Store(int slot) => new(Path.Combine(root, $"slot{slot}"));
            DeviceAwareControllerRuntime Create(int slot) => new(ReviewKeyboardForSlot(), new RecordingOutput(), Store(slot));
            RawInputKeyboardProvider ReviewKeyboardForSlot() =>
                new(new FakeEnumerator(device), host, keyboardIsNeutral: () => true);
            var key = ControlId.FromRawInputKeyboard(0x4F).Value;
            foreach (var slot in new[] { 1, 2 })
            {
                await using var seed = Create(slot);
                await seed.InitializeAsync();
                IdentifyAndConfirm(seed, host, 91, 0x4F, 0x61);
                Assert.True(seed.AssignControllerAction(key, TextAssignment($"setup {slot}")).Succeeded);
                await seed.SaveProfileAsync();
            }

            await using (var workspace = new ControllerWorkspace(Create, a => a(), settingsPath: settings))
            {
                await workspace.InitializeAsync();
                workspace.Poll();
                var first = workspace.Tabs[0].ViewModel;
                first.IsRehearsal = false;
                Assert.True(first.IsRehearsal);
                workspace.EmergencyStop("choose");
                var source = (await workspace.AddAsync()).ViewModel;
                var choice = source.Devices.Single();
                source.SelectedDevice = choice;
                var options = workspace.ProfileOptions(source, choice);
                Assert.Equal(2, options.Count);
                var second = options[1].Tab;
                Assert.True(workspace.SelectProfile(source, choice, second));
                second.ViewModel.BeginIdentification();
                host.Emit(Packet(91, 0x4F, 0x61, RawKeyboardFlags.Make));
                host.Emit(Packet(91, 0x4F, 0x61, RawKeyboardFlags.Break));
                second.ViewModel.ConfirmController();
                Assert.True(second.ViewModel.HasActiveDeviceTab);
                Assert.True(second.ViewModel.IsRehearsal);
                Assert.True(await workspace.SaveAsync());
            }
            await using var restored = new ControllerWorkspace(Create, a => a(), settingsPath: settings);
            await restored.InitializeAsync();
            restored.Poll();
            Assert.Equal(2, Assert.Single(restored.Tabs, t => t.ViewModel.HasActiveDeviceTab).Slot);
            foreach (var slot in new[] { 1, 2 })
            {
                var profile = await Store(slot).LoadAsync("default");
                Assert.Equal($"setup {slot}", profile.Controllers[0].Layers[0].Bindings[0].Name);
            }
        }
        finally { Directory.Delete(root, true); }
    }
}
