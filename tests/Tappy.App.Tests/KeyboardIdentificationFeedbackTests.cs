using Tappy.App.Runtime;
using Tappy.Windows.Input;
using Tappy.Windows.Profiles;

namespace Tappy.App.Tests;

public sealed partial class DeviceAwareControllerRuntimeTests
{
    [Fact]
    public async Task Identification_names_the_windows_blocker_and_stays_disarmed_until_retry_is_neutral()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var descriptor = DeviceDescriptorSanitizer.CreateKeyboard(
                (nint)553, @"\\?\HID#VID_05A4&PID_9862#NEUTRAL_FEEDBACK_TEST");
            var state = KeyboardReleaseState.Held(0x23);
            var host = new FakeMessageHost();
            var provider = new RawInputKeyboardProvider(new FakeEnumerator(descriptor), host,
                keyboardReleaseStateReader: () => state);
            var output = new RecordingOutput();
            await using var runtime = new DeviceAwareControllerRuntime(provider, output, new AtomicProfileStore(root));
            RuntimeState? latest = null;
            runtime.StateChanged += (_, value) => latest = value;
            await runtime.InitializeAsync();

            var choice = runtime.Devices.Single();
            var rejected = runtime.BeginIdentification(choice);
            Assert.False(rejected.Succeeded);
            Assert.Contains("Windows reports End as held", rejected.Message);
            Assert.Contains("Num Lock off", rejected.Message);
            Assert.NotNull(latest);
            Assert.Equal(rejected.Message, latest.IdentificationStatus);
            Assert.Null(provider.CaptureTarget);
            Assert.False(provider.IsCaptureConfirmed);
            Assert.False(runtime.ConfirmController().Succeeded);
            Assert.Empty(output.Down);
            Assert.Empty(output.Up);

            state = KeyboardReleaseState.Released;
            var retry = runtime.BeginIdentification(choice);
            Assert.True(retry.Succeeded);
            Assert.DoesNotContain("End as held", retry.Message);
            Assert.DoesNotContain("End as held", latest.IdentificationStatus);
            Assert.Equal(descriptor.SessionHandle, provider.CaptureTarget);
            Assert.False(provider.IsCaptureConfirmed); // still requires physical identify/release/confirm
            Assert.Empty(output.Down);
            Assert.Empty(output.Up);
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
