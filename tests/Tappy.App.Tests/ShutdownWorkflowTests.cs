using System.Windows.Input;
using Tappy.App.Runtime;
using Tappy.App.Services;
using Tappy.App.ViewModels;

namespace Tappy.App.Tests;

public sealed class ShutdownWorkflowTests
{
    [Fact]
    public async Task Output_is_stopped_before_any_persistence_and_incomplete_saves_are_not_clean()
    {
        var calls = new List<string>();
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var preparation = ShutdownPreparation.RunAsync(
            () => { calls.Add("stop"); return RuntimeOperation.Ok("Stopped"); },
            () => { calls.Add("profiles"); return pending.Task; },
            () => calls.Add("window"),
            () => { calls.Add("animations"); return true; });

        Assert.Equal(["stop", "window", "animations", "profiles"], calls);
        Assert.False(preparation.IsCompleted);
        pending.SetResult(false);
        var result = await preparation;
        Assert.True(result.OutputsReleased);
        Assert.False(result.ProfilesSaved);
        Assert.False(result.CanCompleteCleanly);
    }

    [Theory]
    [InlineData("stop")]
    [InlineData("window")]
    [InlineData("profiles")]
    [InlineData("animations")]
    public async Task A_failure_does_not_skip_other_cleanup_or_persistence(string failingStep)
    {
        var calls = new List<string>();
        void Step(string name)
        {
            calls.Add(name);
            if (failingStep == name) { throw new IOException("Simulated failure"); }
        }
        var result = await ShutdownPreparation.RunAsync(
            () => { Step("stop"); return RuntimeOperation.Ok("Stopped"); },
            () => { Step("profiles"); return Task.FromResult(true); },
            () => Step("window"),
            () => { Step("animations"); return true; });

        Assert.Equal(["stop", "window", "animations", "profiles"], calls);
        Assert.False(result.CanCompleteCleanly);
    }

    [Fact]
    public async Task False_animation_save_result_is_not_a_clean_exit()
    {
        var result = await ShutdownPreparation.RunAsync(
            () => RuntimeOperation.Ok("Stopped"), () => Task.FromResult(true), () => { }, () => false);
        Assert.True(result.OutputsReleased);
        Assert.True(result.ProfilesSaved);
        Assert.False(result.AnimationsSaved);
        Assert.False(result.CanCompleteCleanly);
    }

    [Fact]
    public async Task Preparation_does_not_need_a_dispatcher_continuation()
    {
        var diskWrite = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource<ShutdownPreparation>(TaskCreationOptions.RunContinuationsAsynchronously);
        var context = new NonPumpingContext();
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                var task = ShutdownPreparation.RunAsync(
                    () => RuntimeOperation.Ok("Stopped"),
                    () => { entered.SetResult(); return diskWrite.Task; }, () => { });
#pragma warning disable xUnit1031
                finished.SetResult(task.GetAwaiter().GetResult());
#pragma warning restore xUnit1031
            }
            catch (Exception exception) { finished.TrySetException(exception); }
        })
        { IsBackground = true };
        thread.Start();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        diskWrite.SetResult(true);
        Assert.True((await finished.Task.WaitAsync(TimeSpan.FromSeconds(5))).CanCompleteCleanly);
        Assert.Equal(0, context.PostedCount);
    }

    [Fact]
    public async Task Manual_profile_save_failure_keeps_the_session_open_and_reports_unsaved_changes()
    {
        var runtime = new TestRuntime { ThrowOnSave = true };
        await using var vm = new MainViewModel(runtime, action => action());
        await vm.SaveProfileAsync();
        Assert.Contains("Profile not saved", vm.MappingStatus);
        Assert.Contains("retry", vm.MappingStatus);
        Assert.Equal(0, runtime.DisposeCalls);
        Assert.Equal(0, runtime.StopCalls);
    }

    [Fact]
    public async Task One_device_stop_failure_does_not_skip_other_tabs_and_interlocks_normal_output()
    {
        var first = new TestRuntime { ThrowOnStop = true };
        var second = new TestRuntime();
        await using var workspace = new ControllerWorkspace(slot => slot == 1 ? first : second, action => action());
        await workspace.AddAsync();

        Assert.False(workspace.EmergencyStop("test").Succeeded);
        Assert.Equal(1, first.StopCalls);
        Assert.Equal(1, second.StopCalls);
        Assert.False(workspace.IsOutputStateConfirmedSafe);
        Assert.All(workspace.Tabs, tab => Assert.Contains("released state cannot be confirmed", tab.ViewModel.Status));
        workspace.Tabs[1].ViewModel.IsRehearsal = false;
        Assert.True(second.IsRehearsal);
        Assert.Contains("Restart Tappy", workspace.Tabs[1].ViewModel.MappingStatus);
    }

    [Fact]
    public async Task One_profile_save_failure_does_not_skip_other_tabs()
    {
        var first = new TestRuntime { ThrowOnSave = true };
        var second = new TestRuntime();
        await using var workspace = new ControllerWorkspace(slot => slot == 1 ? first : second, action => action());
        await workspace.AddAsync();
        Assert.False(await workspace.SaveAsync());
        Assert.Equal(1, first.SaveCalls);
        Assert.Equal(1, second.SaveCalls);
    }

    [Fact]
    public async Task One_disposal_failure_still_closes_other_tabs_and_shared_resources()
    {
        var first = new TestRuntime { ThrowOnDispose = true };
        var second = new TestRuntime();
        var resources = new TestResource();
        var workspace = new ControllerWorkspace(slot => slot == 1 ? first : second, action => action(), resources: resources);
        await workspace.AddAsync();
        await Assert.ThrowsAsync<AggregateException>(() => workspace.DisposeAsync().AsTask());
        Assert.Equal(1, first.DisposeCalls);
        Assert.Equal(1, second.DisposeCalls);
        Assert.True(resources.Disposed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Actual_session_ending_with_pending_zoom_stops_before_save_and_keeps_failed_save_marker(bool saveSucceeds)
    {
        var root = Path.Combine(Path.GetTempPath(), $"Tappy-ShutdownTests-{Guid.NewGuid():N}");
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var diskWrite = new TaskCompletionSource<RuntimeOperation>(TaskCreationOptions.RunContinuationsAsynchronously);
        var runtime = new TestRuntime
        {
            Save = () => { started.TrySetResult(); return diskWrite.Task; },
            Layout = new ControllerLayoutWorkspace(4, 5, true, []),
        };
        try
        {
            var ui = WpfTestHost.RunAsync(() =>
            {
                var marker = new SessionMarker(root);
                marker.Begin();
                var vm = new MainViewModel(runtime, action => action());
                var window = new MainWindow(vm, new WindowPlacementStore(root), marker);
                window.HandleControllerLayoutZoom(new MouseWheelEventArgs(InputManager.Current.PrimaryMouseDevice, 0, 120)
                { RoutedEvent = System.Windows.UIElement.PreviewMouseWheelEvent }, ctrlHeld: true);
                Assert.True(runtime.Layout!.Zoom > 1);
                window.PrepareForSystemShutdown();
                window.Close();
            });
            await Task.WhenAny(started.Task, ui).WaitAsync(TimeSpan.FromSeconds(10));
            if (ui.IsCompleted) { await ui; }
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(1, runtime.StopCalls);
            diskWrite.SetResult(saveSucceeds ? RuntimeOperation.Ok("Saved") : RuntimeOperation.Failed("Disk rejected save"));
            await ui.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(!saveSucceeds, File.Exists(Path.Combine(root, "running-session.json")));
            Assert.Equal(1, runtime.SaveCalls);
            Assert.True(runtime.Layout!.Zoom > 1);
        }
        finally
        {
            diskWrite.TrySetResult(RuntimeOperation.Failed("Test cleanup"));
            if (Directory.Exists(root)) { Directory.Delete(root, recursive: true); }
        }
    }

    [Fact]
    public async Task Animation_editor_reports_save_failure_without_losing_the_open_edits_or_throwing()
    {
        var root = Path.Combine(Path.GetTempPath(), $"Tappy-AnimationFailureTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "animation-library.json"), "unreadable library");
            await WpfTestHost.RunAsync(async () =>
            {
                var store = new AnimationLibraryStore(root);
                await using var workspace = new ControllerWorkspace(_ => new TestRuntime(), action => action(), animationLibraryStore: store);
                var window = new LedAnimationWindow(workspace, workspace.Tabs[0]);
                try
                {
                    var vm = Assert.IsType<LedAnimationEditorViewModel>(window.DataContext);
                    Assert.Contains("protected", vm.Status);
                    var edited = Assert.Single(vm.Library);
                    edited.Name = "Keep these edits open";
                    Assert.False(window.PersistLibrary());
                    Assert.Contains("not saved", vm.Status);
                    Assert.Equal("Keep these edits open", Assert.Single(vm.Library).Name);
                    Assert.Equal("unreadable library", File.ReadAllText(Path.Combine(root, "animation-library.json")));
                }
                finally
                {
                    window.PrepareForApplicationClose();
                    window.Close();
                }
            });
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void Oled_diagnostic_copy_reflects_existing_spot_checks_without_claiming_certification()
    {
        Assert.Contains("confirmed Akai Fire", MainWindow.OledDiagnosticMessage);
        Assert.Contains("temporarily", MainWindow.OledDiagnosticMessage);
        Assert.Contains("spot checks", MainWindow.OledDiagnosticMessage);
        Assert.Contains("not a complete device certification", MainWindow.OledDiagnosticMessage);
        Assert.DoesNotContain("first-ever", MainWindow.OledDiagnosticMessage);
        Assert.DoesNotContain("has not been tried", MainWindow.OledDiagnosticMessage);
    }

    private sealed class NonPumpingContext : SynchronizationContext
    {
        private int _posts;
        public int PostedCount => Volatile.Read(ref _posts);
        public override void Post(SendOrPostCallback callback, object? state) => Interlocked.Increment(ref _posts);
    }

    private sealed class TestResource : IAsyncDisposable
    {
        public bool Disposed { get; private set; }
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
    }

    private sealed class TestRuntime : IControllerRuntime
    {
        public event EventHandler? DevicesChanged { add { } remove { } }
        public event EventHandler<RuntimeControlUpdate>? ControlChanged { add { } remove { } }
        public event EventHandler<RuntimeState>? StateChanged { add { } remove { } }
        public IReadOnlyList<ControllerChoice> Devices => [];
        public ControllerChoice? ReservedDevice => new("session", Guid.NewGuid().ToString(), "Test keypad", "PortBound");
        public bool IsRehearsal { get; set; } = true;
        public bool CanConfirmController => false;
        public bool IsIdentificationCaptureActive => false;
        public bool IsOutputStateConfirmedSafe => true;
        public bool ThrowOnStop { get; init; }
        public bool ThrowOnSave { get; init; }
        public bool ThrowOnDispose { get; init; }
        public int StopCalls { get; private set; }
        public int SaveCalls { get; private set; }
        public int DisposeCalls { get; private set; }
        public Func<Task<RuntimeOperation>>? Save { get; init; }
        public ControllerLayoutWorkspace? Layout { get; set; }
        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void RefreshDevices() { }
        public RuntimeOperation BeginIdentification(ControllerChoice device) => RuntimeOperation.Ok("Identifying");
        public RuntimeOperation ConfirmController() => RuntimeOperation.Ok("Confirmed");
        public RuntimeOperation AssignMapping(string controlId, string outputKey) => RuntimeOperation.Ok("Assigned");
        public RuntimeOperation AssignKeyboardMapping(string controlId, KeyboardMappingAssignment assignment) => RuntimeOperation.Ok("Assigned");
        public ControllerLayoutWorkspace? GetControllerLayout() => Layout;
        public RuntimeOperation UpdateControllerLayout(ControllerLayoutWorkspace workspace) { Layout = workspace; return RuntimeOperation.Ok("Updated"); }
        public RuntimeOperation EmergencyStop(string reason)
        {
            StopCalls++;
            if (ThrowOnStop) { throw new IOException("Test stop failure"); }
            IsRehearsal = true;
            return RuntimeOperation.Ok("Stopped");
        }
        public Task<RuntimeOperation> SaveProfileAsync(CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            if (ThrowOnSave) { throw new IOException("Test save failure"); }
            return Save?.Invoke() ?? Task.FromResult(RuntimeOperation.Ok("Saved"));
        }
        public ValueTask DisposeAsync()
        {
            DisposeCalls++;
            if (ThrowOnDispose) { throw new IOException("Test dispose failure"); }
            return ValueTask.CompletedTask;
        }
    }
}
