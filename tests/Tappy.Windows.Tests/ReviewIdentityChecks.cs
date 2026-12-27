using Tappy.Windows.Input;

namespace Tappy.Windows.Tests;

public sealed class ReviewIdentityChecks
{
    private sealed class Resolver(Func<string, Guid?> resolve) : IDeviceContainerIdResolver
    {
        public Guid? Resolve(string deviceInterfacePath) => resolve(deviceInterfacePath);
    }

    private sealed class EnumerationOnlyBackend : IWinMmMidiInputBackend
    {
        public IReadOnlyList<WinMmMidiInputDevice> Devices { get; set; } = [];
        public event Action<WinMmMidiInputMessage>? ShortMessageReceived { add { } remove { } }
        public event EventHandler<Exception>? Faulted { add { } remove { } }
        public long SessionGeneration => 1;
        public IReadOnlyList<WinMmMidiInputDevice> EnumerateDevices() => Devices;
        public void Open(int deviceId) => throw new InvalidOperationException();
        public void Start() => throw new InvalidOperationException();
        public void Stop() { }
        public void Close() { }
        public void Dispose() { }
    }

    [Fact]
    public async Task Assessment_ReplacedIdenticalDeviceCannotInheritContainer()
    {
        var device = new WinMmMidiInputDevice(0, "FL STUDIO FIRE", 0x09E8, 0x0043, 1);
        using var backend = new EnumerationOnlyBackend { Devices = [device] };
        var oldContainer = Guid.NewGuid();
        var newContainer = Guid.NewGuid();
        var path = "A";
        await using var provider = new WinMmMidiInputProvider(backend,
            monitorInterval: Timeout.InfiniteTimeSpan,
            containerIdResolver: new Resolver(p => p == "A" ? oldContainer : newContainer),
            deviceInterfacePathResolver: _ => path);
        await provider.StartAsync();
        var first = Assert.Single(provider.EnumerateControllers());
        Assert.False(first.IsAmbiguous);
        path = "B";
        Assert.False(provider.SetCaptureTarget(0));
        path = "A";
        Assert.Equal(first.PersistentId, Assert.Single(provider.EnumerateControllers()).PersistentId);
        backend.Devices = [];
        Assert.Empty(provider.EnumerateControllers());
        path = "B";
        backend.Devices = [device];
        var second = Assert.Single(provider.EnumerateControllers());
        Assert.NotEqual(first.PersistentId, second.PersistentId);
    }
}
