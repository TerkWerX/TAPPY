using Tappy.App.Runtime;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Windows.Input;
using Tappy.Windows.Profiles;

namespace Tappy.App.Tests;

public sealed partial class DeviceAwareControllerRuntimeTests
{
    [Fact]
    public Task PauseBreakDisarmsIdleRehearsalWithoutRealRegistration() => WpfTestHost.RunAsync(async () =>
    {
        var root = NewTemporaryDirectory();
        var window = new System.Windows.Window { ShowInTaskbar = false };
        try
        {
            var host = new FakeMessageHost();
            var output = new RecordingOutput();
            await using var workspace = new Tappy.App.ViewModels.ControllerWorkspace(slot =>
                new DeviceAwareControllerRuntime(ReviewKeyboard(host), output,
                    new AtomicProfileStore(Path.Combine(root, $"slot-{slot}"))), action => action());
            await workspace.InitializeAsync();
            var runtime = Assert.IsType<DeviceAwareControllerRuntime>(workspace.Tabs[0].Runtime);
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            Assert.NotNull(runtime.ReservedDevice);
            Assert.True(runtime.IsRehearsal);
            var handle = new System.Windows.Interop.WindowInteropHelper(window).EnsureHandle();
            using var service = new Tappy.App.Services.EmergencyHotkeyService(
                (_, _, flags, key) => flags == 0x4000 && key == 0x13, (_, _) => true);
            Assert.True(service.Register(window, () =>
                Assert.True(workspace.EmergencyStop(Tappy.Windows.ProductIdentity.EmergencyHotKeyDisplayText).Succeeded), out _));
            var handled = false;
            service.WindowHook(handle, 0x0312, (nint)0x5450, (nint)(0x13 << 16), ref handled);
            Assert.True(handled);
            Assert.Null(runtime.ReservedDevice);
            Assert.True(runtime.IsRehearsal);
            Assert.Empty(output.Down);
            Assert.Empty(output.Up);
        }
        finally
        {
            window.Close();
            Directory.Delete(root, true);
        }
    });

    private static string FeatureKey => ControlId.FromRawInputKeyboard(0x4F).Value;

    [Fact]
    public async Task Feature_HistoryRestoresDisarmedAndKeepsCurrentEdits()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var store = new AtomicProfileStore(root);
            await using var runtime = new DeviceAwareControllerRuntime(ReviewKeyboard(host), new RecordingOutput(), store);
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            Assert.True(runtime.AssignControllerAction(FeatureKey, TextAssignment("first")).Succeeded);
            await runtime.SaveProfileAsync();
            Assert.True(runtime.AssignControllerAction(FeatureKey, TextAssignment("second")).Succeeded);
            await runtime.SaveProfileAsync();
            await runtime.SaveProfileAsync();
            var entry = Assert.Single(await runtime.HistoryAsync());
            Assert.Equal(1, entry.AssignmentCount);
            Assert.Equal(3, entry.BankCount);
            Assert.True(runtime.AssignControllerAction(FeatureKey, TextAssignment("unsaved")).Succeeded);
            runtime.IsRehearsal = false;
            Assert.True((await runtime.RestoreAsync(entry)).Succeeded);
            Assert.True(runtime.IsRehearsal);
            Assert.Null(runtime.ReservedDevice);
            Assert.Null((await store.LoadAsync("default")).RememberedReconnectPersistentId);
            Assert.Equal("unsaved", (await runtime.HistoryAsync())[0].Snapshot.Controllers[0].Layers[0].Bindings[0].Name);
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            Assert.Equal("first", runtime.GetControllerAction(FeatureKey)!.Name);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Feature_HistoryIsBoundedAndIsolated()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var store = new AtomicProfileStore(root);
            for (var i = 0; i < 24; i++) { await store.SaveAsync("a", new TappyProfile { Name = $"Revision {i}" }); }
            var revisions = await store.HistoryAsync("a");
            Assert.Equal(20, revisions.Count);
            Assert.Equal("Revision 22", revisions[0].Snapshot.Name);
            Assert.Empty(await store.HistoryAsync("b"));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Feature_ClearUndoIndependentBanksAndStaleTargets()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            await using var runtime = new DeviceAwareControllerRuntime(ReviewKeyboard(host), new RecordingOutput(), new AtomicProfileStore(root));
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            void Bank(string id) => Assert.True(runtime.ChangeBank(runtime.GetBankEndpoint()!, BankControlOperation.Select, id).Succeeded);
            Assert.True(runtime.AssignControllerAction(FeatureKey, TextAssignment("first")).Succeeded);
            var target = runtime.BeginAssignmentEdit(FeatureKey)!.Target;
            Bank("layer-2");
            Assert.True(runtime.AssignControllerAction(FeatureKey, TextAssignment("second")).Succeeded);
            Assert.False(runtime.ClearAssignment(target).Succeeded);
            Bank("layer-1");
            Assert.True(runtime.ClearAssignment(target).Succeeded);
            Assert.Null(runtime.GetControllerAction(FeatureKey));
            Bank("layer-2");
            Assert.Equal("second", runtime.GetControllerAction(FeatureKey)!.Name);
            Assert.False(runtime.UndoClear().Succeeded);
            Assert.True(runtime.ClearAssignment(runtime.BeginAssignmentEdit(FeatureKey)!.Target).Succeeded);
            Bank("layer-1");
            Assert.True(runtime.UndoClear().Succeeded);
            Assert.Equal("first", runtime.GetControllerAction(FeatureKey)!.Name);
            Bank("layer-2");
            Assert.True(runtime.AssignControllerAction(FeatureKey, TextAssignment("replacement")).Succeeded);
            Assert.False(runtime.UndoClear().Succeeded);
            Assert.Equal("replacement", runtime.GetControllerAction(FeatureKey)!.Name);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Feature_ClearRefusesHeldInputAndSavesChanges()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var store = new AtomicProfileStore(root);
            var runtime = new DeviceAwareControllerRuntime(ReviewKeyboard(host), new RecordingOutput(), store);
            await using var vm = new Tappy.App.ViewModels.MainViewModel(runtime, a => a());
            await vm.InitializeAsync();
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            Assert.True(runtime.AssignMapping(FeatureKey, "F24").Succeeded);
            host.Emit(Packet(91, 0x4F, 0x61, RawKeyboardFlags.Make));
            await vm.ChangeAssignmentAsync(false);
            Assert.NotNull(runtime.GetControllerAction(FeatureKey));
            host.Emit(Packet(91, 0x4F, 0x61, RawKeyboardFlags.Break));
            await vm.ChangeAssignmentAsync(false);
            Assert.Empty((await store.LoadAsync("default")).Controllers[0].Layers[0].Bindings);
            await vm.ChangeAssignmentAsync(true);
            Assert.Single((await store.LoadAsync("default")).Controllers[0].Layers[0].Bindings);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Feature_PreviewShowsTimingAndHidesPayloads()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var actions = new RecordingActionOutput();
            await using var runtime = new DeviceAwareControllerRuntime(ReviewKeyboard(host), new RecordingOutput(),
                new AtomicProfileStore(root), actionOutput: actions);
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            var press = ControllerActionSequenceDefinition.Once("secret title",
                new ControllerActionStepDefinition { Type = ControllerActionStepType.Delay, DurationMs = 95 },
                new ControllerActionStepDefinition { Type = ControllerActionStepType.Text, Value = "secret text" },
                new ControllerActionStepDefinition { Type = ControllerActionStepType.LaunchProgram, Value = "secret path" },
                new ControllerActionStepDefinition { Type = ControllerActionStepType.PowerShellCommand, Value = "secret command" });
            var result = runtime.AssignControllerAction(FeatureKey, new("secret", press, TextAssignment("secret release").PressSequence));
            Assert.True(result.Succeeded, result.Message);
            var preview = runtime.RehearsalPreview(FeatureKey);
            Assert.DoesNotContain("secret", preview);
            Assert.Contains("+95 ms", preview);
            Assert.Contains("PowerShell", preview);
            Assert.Contains("Release", preview);
            Assert.Empty(actions.Started);
            runtime.IsRehearsal = false;
            Assert.DoesNotContain("PowerShell", runtime.RehearsalPreview(FeatureKey));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Feature_PreviewExplainsCombinationAndOverlay()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            await using var runtime = new DeviceAwareControllerRuntime(ReviewKeyboard(host), new RecordingOutput(), new AtomicProfileStore(root));
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            var other = ControlId.FromRawInputKeyboard(0x50).Value;
            foreach (var id in new[] { FeatureKey, other })
            { Assert.True(runtime.AssignControllerAction(id, TextAssignment("hidden")).Succeeded); }
            var endpoint = runtime.GetBankEndpoint()!;
            Assert.True(runtime.CreateCombination(endpoint, [FeatureKey, other]).Succeeded);
            var combo = ControlCombination.IdFor([new ControlId(FeatureKey), new ControlId(other)]);
            Assert.True(runtime.AssignControllerAction(combo.Value, TextAssignment("hidden")).Succeeded);
            Assert.Contains("largest match wins", runtime.RehearsalPreview(FeatureKey));
            Assert.True(runtime.SetBankControl(runtime.BeginAssignmentEdit(combo.Value)!.Target,
                new(combo, endpoint.ProviderId, endpoint.PersistentId, endpoint.DisplayName, BankControlOperation.Next)).Succeeded);
            var preview = runtime.RehearsalPreview(combo.Value);
            Assert.Contains("overrides", preview);
            Assert.Contains("Combination of 2", preview);
            Assert.DoesNotContain("hidden", preview);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Feature_ReadinessReflectsOwnershipAndShortcutWithoutChangingOutput()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            await using var workspace = new Tappy.App.ViewModels.ControllerWorkspace(slot =>
                new DeviceAwareControllerRuntime(ReviewKeyboard(host), new RecordingOutput(),
                    new AtomicProfileStore(Path.Combine(root, $"slot-{slot}"))), action => action());
            await workspace.InitializeAsync();
            Assert.Contains("unavailable", workspace.ReadinessReport(false));
            var runtime = Assert.IsType<DeviceAwareControllerRuntime>(workspace.Tabs[0].Runtime);
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            runtime.IsRehearsal = false;
            var report = workspace.ReadinessReport(true);
            Assert.Contains("registered", report);
            Assert.Contains(runtime.ReservedDevice!.DeviceTag, report);
            Assert.Contains("live output", report);
            Assert.DoesNotContain("REVIEW_TEST", report);
            Assert.False(runtime.IsRehearsal);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Feature_ReadinessExplainsDisconnectedReservation()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var devices = new FakeEnumerator(DeviceDescriptorSanitizer.CreateKeyboard(
                (nint)91, @"\\?\HID#VID_1000&PID_2000#TEST"));
            var provider = new RawInputKeyboardProvider(devices, host, keyboardIsNeutral: () => true);
            await using var runtime = new DeviceAwareControllerRuntime(provider, new RecordingOutput(), new AtomicProfileStore(root));
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            devices.Remove((nint)91);
            host.EmitDevice((nint)91, RawInputDeviceChangeKind.Removal);
            Assert.Contains("Waiting for saved device", runtime.ReadinessStatus());
            runtime.EmergencyStop("test");
            Assert.Contains("Unclaimed", runtime.ReadinessStatus());
        }
        finally { Directory.Delete(root, true); }
    }

    private sealed class WriteBarrier
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal Task WaitAsync()
        {
            Entered.TrySetResult();
            return Resume.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public async Task Remote_ReconnectDuringSaveAndHeldBankChange()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var descriptor = DeviceDescriptorSanitizer.CreateKeyboard((nint)91, @"\\?\HID#VID_1000&PID_2000#TEST");
            var devices = new FakeEnumerator(descriptor);
            var output = new RecordingOutput();
            var store = new AtomicProfileStore(root);
            await using var runtime = new DeviceAwareControllerRuntime(
                new RawInputKeyboardProvider(devices, host, keyboardIsNeutral: () => true), output, store);
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            Assert.True(runtime.AssignMapping(FeatureKey, "F24").Succeeded);
            var endpoint = runtime.GetBankEndpoint()!;
            runtime.IsRehearsal = false;
            host.Emit(Packet(91, 0x4F, 0x61, RawKeyboardFlags.Make));
            Assert.Single(output.Down);
            Assert.False(runtime.ChangeBank(endpoint, BankControlOperation.Next).Succeeded);
            Assert.Empty(output.Up);
            var barrier = new WriteBarrier();
            runtime.BeforeProfileWrite = barrier.WaitAsync;
            var save = runtime.SaveProfileAsync();
            await barrier.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            try
            {
                devices.Remove(91);
                host.EmitDevice(91, RawInputDeviceChangeKind.Removal);
                Assert.Single(output.Up);
                devices.Add(descriptor);
                host.EmitDevice(91, RawInputDeviceChangeKind.Arrival);
                runtime.PollRememberedReconnect();
                Assert.True(runtime.IsRehearsal);
                Assert.False(runtime.ChangeBank(endpoint, BankControlOperation.Next).Succeeded);
                Assert.True(runtime.ChangeBank(runtime.GetBankEndpoint()!, BankControlOperation.Next).Succeeded);
            }
            finally { barrier.Resume.TrySetResult(); }
            Assert.True((await save).Succeeded);
            Assert.Equal(endpoint.ActiveLayerId, (await store.LoadAsync("default")).Controllers[0].ActiveLayerId);
            Assert.Single(output.Up);
            Assert.Single(output.Down);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Remote_ShutdownDrainsRestoreWithoutRearming()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var store = new AtomicProfileStore(root);
            await using var runtime = new DeviceAwareControllerRuntime(ReviewKeyboard(host), new RecordingOutput(), store);
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            Assert.True(runtime.AssignControllerAction(FeatureKey, TextAssignment("old")).Succeeded);
            await runtime.SaveProfileAsync();
            Assert.True(runtime.AssignControllerAction(FeatureKey, TextAssignment("current")).Succeeded);
            await runtime.SaveProfileAsync();
            var barrier = new WriteBarrier();
            runtime.BeforeProfileWrite = barrier.WaitAsync;
            var restore = runtime.RestoreAsync(Assert.Single(await runtime.HistoryAsync()));
            await barrier.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var shutdown = runtime.DisposeAsync().AsTask();
            try
            {
                Assert.False(shutdown.IsCompleted);
                Assert.Null(runtime.ReservedDevice);
                Assert.True(runtime.IsRehearsal);
            }
            finally { barrier.Resume.TrySetResult(); }
            Assert.True((await restore).Succeeded);
            await shutdown.WaitAsync(TimeSpan.FromSeconds(5));
            var saved = await store.LoadAsync("default");
            Assert.Null(saved.RememberedReconnectPersistentId);
            Assert.Equal("old", saved.Controllers[0].Layers[0].Bindings[0].Name);
        }
        finally { Directory.Delete(root, true); }
    }
}
