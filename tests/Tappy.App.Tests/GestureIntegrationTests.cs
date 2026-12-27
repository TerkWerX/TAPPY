using Tappy.App.Runtime;
using Tappy.App.ViewModels;
using Tappy.Core.Execution;
using Tappy.Windows.Input;
using Tappy.Windows.Profiles;

namespace Tappy.App.Tests;

public sealed partial class DeviceAwareControllerRuntimeTests
{
    [Fact]
    public async Task GestureWorkspaceSaveRestartAndRemove()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var settings = Path.Combine(root, "tabs.json");
            var host = new FakeMessageHost();
            var sink = new RecordingOutput();
            ControllerWorkspace Open() => new(_ => new DeviceAwareControllerRuntime(ReviewKeyboard(host), sink,
                new AtomicProfileStore(root)), action => action(), settingsPath: settings);
            await using (var workspace = Open())
            {
                await workspace.InitializeAsync();
                var runtime = Assert.IsType<DeviceAwareControllerRuntime>(workspace.Tabs[0].Runtime);
                IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
                Assert.True(runtime.AssignMapping(FeatureKey, "F24").Succeeded);
                Assert.True((await runtime.SaveProfileAsync()).Succeeded);
                var bank = runtime.GetBankEndpoint()!;
                var source = runtime.GestureControl(FeatureKey, true)!;
                var rule = new GestureRule(bank.PersistentId, bank.ActiveLayerId, source, GestureKind.Toggle, source);
                Assert.True(workspace.SaveGestures([rule]).Succeeded);
                Assert.False(workspace.SaveGestures([rule, rule]).Succeeded);
                runtime.IsRehearsal = false;
                Assert.False(workspace.SaveGestures([]).Succeeded);
                host.Emit(Packet(91, 0x4F, 0x61, RawKeyboardFlags.Make));
                host.Emit(Packet(91, 0x4F, 0x61, RawKeyboardFlags.Break));
                Assert.Single(sink.Down);
                Assert.Empty(sink.Up);
                workspace.EmergencyStop("test");
                Assert.Single(sink.Up);
            }
            host = new FakeMessageHost();
            await using var reopened = Open();
            Assert.Equal(GestureKind.Toggle, Assert.Single(reopened.GestureRules).Kind);
            await reopened.InitializeAsync();
            Assert.True(reopened.SaveGestures([]).Succeeded);
            Assert.Empty(reopened.GestureRules);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task GestureInvalidSettingsArePreserved()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var settings = Path.Combine(root, "tabs.json");
            var path = settings + ".gestures.json";
            File.WriteAllText(path, "[null]");
            await using var workspace = new ControllerWorkspace(_ => new DeviceAwareControllerRuntime(
                ReviewKeyboard(new FakeMessageHost()), new RecordingOutput(), new AtomicProfileStore(root)),
                action => action(), settingsPath: settings);
            Assert.NotNull(workspace.GestureLoadError);
            Assert.False(workspace.SaveGestures([]).Succeeded);
            Assert.Equal("[null]", File.ReadAllText(path));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task GestureRuntimeDeliversDelayedSingleWithoutFurtherInput()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var sink = new RecordingOutput();
            await using var runtime = new DeviceAwareControllerRuntime(ReviewKeyboard(host), sink, new AtomicProfileStore(root));
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, 91, 0x4F, 0x61);
            Assert.True(runtime.AssignMapping(FeatureKey, "F24").Succeeded);
            var endpoint = runtime.GetBankEndpoint()!;
            runtime.InstallGestures([new(endpoint.PersistentId, endpoint.ActiveLayerId, FeatureKey, GestureKind.Double, FeatureKey)], new ChordHub());
            var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            runtime.StateChanged += (_, _) =>
            {
                if (sink.Up.Count > 0) { completed.TrySetResult(); }
            };
            runtime.IsRehearsal = false;
            host.Emit(Packet(91, 0x4F, 0x61, RawKeyboardFlags.Make));
            host.Emit(Packet(91, 0x4F, 0x61, RawKeyboardFlags.Break));
            Assert.Empty(sink.Down);
            await completed.Task.WaitAsync(TimeSpan.FromSeconds(4));
            Assert.Single(sink.Down);
            Assert.Single(sink.Up);
        }
        finally { Directory.Delete(root, true); }
    }
}
