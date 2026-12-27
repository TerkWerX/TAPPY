using Tappy.App.Runtime;
using Tappy.Core.Input;
using Tappy.Core.Models;
using Tappy.Core.Output;
using Tappy.Windows.Input;
using Tappy.Windows.Output;
using Tappy.Windows.Profiles;

namespace Tappy.App.Tests;

public sealed partial class DeviceAwareControllerRuntimeTests
{
    private static RawInputKeyboardProvider ReviewKeyboard(FakeMessageHost host) =>
        new(new FakeEnumerator(DeviceDescriptorSanitizer.CreateKeyboard(
            (nint)91, @"\\?\HID#VID_1000&PID_2000#REVIEW_TEST")), host, keyboardIsNeutral: () => true);

    [Fact]
    public async Task Assessment_ZoomShouldNotReleaseHeldKeys()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var output = new RecordingOutput();
            await using var runtime = new DeviceAwareControllerRuntime(
                ReviewKeyboard(host), output, new AtomicProfileStore(root));
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, (nint)91, 0x4F, 0x61);
            Assert.True(runtime.AssignMapping(ControlId.FromRawInputKeyboard(0x4F).Value, "F24").Succeeded);
            runtime.IsRehearsal = false;
            host.Emit(Packet((nint)91, 0x4F, 0x61, RawKeyboardFlags.Make));
            Assert.Single(output.Down);
            Assert.Empty(output.Up);
            var layout = Assert.IsType<ControllerLayoutWorkspace>(runtime.GetControllerLayout());
            Assert.True(runtime.UpdateControllerLayout(layout with { Zoom = 1.2 }).Succeeded);
            Assert.Empty(output.Up);
            host.Emit(Packet((nint)91, 0x4F, 0x61, RawKeyboardFlags.Break));
            Assert.Single(output.Up);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Assessment_LockedLayoutMustSurviveProfileRoundTrip()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var store = new AtomicProfileStore(root);
            await using var runtime = new DeviceAwareControllerRuntime(ReviewKeyboard(host), new RecordingOutput(), store);
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, (nint)91, 0x4F, 0x61);
            var layout = Assert.IsType<ControllerLayoutWorkspace>(runtime.GetControllerLayout());
            Assert.True(runtime.UpdateControllerLayout(layout with { IsLayoutLocked = true }).Succeeded);
            Assert.True(runtime.GetControllerLayout()!.IsLayoutLocked);
            Assert.True((await runtime.SaveProfileAsync()).Succeeded);
            var profile = (await store.LoadAsync("default")).ToEditableProfile();
            Assert.True(Assert.Single(profile.Controllers).Layout.IsLayoutLocked);
        }
        finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData(ControllerActionStepType.LaunchProgram)]
    [InlineData(ControllerActionStepType.PowerShellCommand)]
    public async Task Assessment_RestoredSequenceMustRespectRepeatRestrictions(ControllerActionStepType kind)
    {
        var root = NewTemporaryDirectory();
        try
        {
            var store = new AtomicProfileStore(root);
            var key = ControlId.FromRawInputKeyboard(0x4F).Value;
            var host = new FakeMessageHost();
            var actions = new RecordingActionOutput();
            // Both sessions use the recording stub. No launch backend is present.
            await using (var seed = new DeviceAwareControllerRuntime(
                ReviewKeyboard(host), new RecordingOutput(), store, actionOutput: actions))
            {
                await seed.InitializeAsync();
                IdentifyAndConfirm(seed, host, (nint)91, 0x4F, 0x61);
                var seq = ControllerActionSequenceDefinition.Once("test", new ControllerActionStepDefinition
                { Type = kind, Value = "inert-placeholder" });
                seq.Mode = ControllerActionSequenceMode.RepeatWhileHeld;
                Assert.False(seed.AssignControllerAction(key, new("test", seq, new())).Succeeded);
                Assert.True(seed.AssignControllerAction(key, TextAssignment("placeholder")).Succeeded);
                await seed.SaveProfileAsync();
                var initial = (await store.LoadAsync("default")).ToEditableProfile();
                var binding = Assert.Single(initial.Controllers[0].Layers[0].Bindings);
                binding.PressSequence = seq;
                await store.SaveAsync("default", initial);
            }
            var live = new FakeMessageHost();
            await using var runtime = new DeviceAwareControllerRuntime(
                ReviewKeyboard(live), new RecordingOutput(), store, actionOutput: actions, allowStartupRestore: false);
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, live, (nint)91, 0x4F, 0x61);
            runtime.IsRehearsal = false;
            live.Emit(Packet((nint)91, 0x4F, 0x61, RawKeyboardFlags.Make));
            live.Emit(Packet((nint)91, 0x4F, 0x61, RawKeyboardFlags.Break));
            Assert.DoesNotContain(actions.Started, r => r.Sequence.Mode == ControllerActionSequenceMode.RepeatWhileHeld &&
                r.Sequence.Steps.Any(step => step.Type == kind));
        }
        finally { Directory.Delete(root, true); }
    }

    private sealed class ReviewMidiSink : IMidiOutput
    {
        public void Send(string? preferredDeviceName, MidiShortMessage message) =>
            throw new InvalidOperationException("Delay must not send MIDI.");
        public void Reset() { }
        public void Dispose() { }
    }

    [Fact]
    public async Task Assessment_ValidDelayShouldNotLatchAnOutputFault()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var host = new FakeMessageHost();
            var keyboard = new RecordingOutput();
            using var output = new WindowsControllerActionOutput(keyboard, new ReviewMidiSink());
            await using var runtime = new DeviceAwareControllerRuntime(ReviewKeyboard(host), keyboard,
                new AtomicProfileStore(root), actionOutput: output);
            var fault = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            output.Faulted += (_, e) => fault.TrySetResult(e.Message);
            await runtime.InitializeAsync();
            IdentifyAndConfirm(runtime, host, (nint)91, 0x4F, 0x61);
            var delay = ControllerActionSequenceDefinition.Once("delay", new ControllerActionStepDefinition
            { Type = ControllerActionStepType.Delay, DurationMs = 31_000 });
            var assignment = runtime.AssignControllerAction(ControlId.FromRawInputKeyboard(0x4F).Value,
                new("wait", delay, new()));
            if (!assignment.Succeeded) return; // rejecting an over-budget delay at edit time is safe
            runtime.IsRehearsal = false;
            host.Emit(Packet((nint)91, 0x4F, 0x61, RawKeyboardFlags.Make));
            host.Emit(Packet((nint)91, 0x4F, 0x61, RawKeyboardFlags.Break));
            await Task.WhenAny(fault.Task, Task.Delay(34000));
            Assert.True(runtime.IsOutputStateConfirmedSafe, fault.Task.IsCompletedSuccessfully ?
                await fault.Task : "Output safety fault latched");
        }
        finally { Directory.Delete(root, true); }
    }
}
