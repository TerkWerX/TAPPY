using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Tappy.Windows.Interop;

namespace Tappy.Windows.Input;

public sealed class SteamUsb : IAsyncDisposable
{
    public const int ReportSize = 54;
    private readonly FileStream stream;

    private SteamUsb(SafeFileHandle handle)
    {
        stream = new FileStream(handle, FileAccess.Read, 1, true);
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle OpenDevice(string path, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    public static bool Matches(uint vendor, uint product, ushort page, ushort usage) =>
        vendor == 0x28de && product == 0x1302 && page == 0xff00 && usage == 1;

    private static List<string> Paths()
    {
        var size = (uint)Marshal.SizeOf<RawInputNativeMethods.RawInputDeviceList>();
        uint count = 0;
        if (RawInputNativeMethods.GetRawInputDeviceList(0, ref count, size) == uint.MaxValue)
            throw new Win32Exception(Marshal.GetLastWin32Error());
        var paths = new List<string>();
        if (count == 0) return paths;
        var buffer = Marshal.AllocHGlobal(checked((int)(count * size)));
        var bytes = Marshal.SizeOf<RawInputNativeMethods.RawInputDeviceInfo>();
        var data = Marshal.AllocHGlobal(bytes);
        try
        {
            var capacity = count;
            var found = RawInputNativeMethods.GetRawInputDeviceList(buffer, ref count, size);
            if (found > capacity) throw new IOException("Device list changed. Scan again.");
            for (uint i = 0; i < found; i++)
            {
                var item = Marshal.PtrToStructure<RawInputNativeMethods.RawInputDeviceList>(buffer + (int)(i * size));
                if (item.Type != RawInputNativeMethods.RimTypeHid) continue;
                uint length = (uint)bytes;
                Marshal.WriteInt32(data, bytes);
                if (RawInputNativeMethods.GetRawInputDeviceInfo(item.Device, RawInputNativeMethods.RidiDeviceInfo,
                    data, ref length) == uint.MaxValue || length < 24) continue;
                var info = Marshal.PtrToStructure<RawInputNativeMethods.RawInputDeviceInfo>(data);
                if (!Matches(info.VendorId, info.ProductId, info.UsagePage, info.Usage)) continue;
                var path = NativeLogitechG13DeviceEnumerator.GetDevicePath(item.Device);
                if (path != null && path.Contains("VID_28DE&PID_1302&COL03#", StringComparison.OrdinalIgnoreCase))
                    paths.Add(path);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(data);
            Marshal.FreeHGlobal(buffer);
        }
        return paths;
    }

    public static int Count() => Paths().Count;

    public static SteamUsb Open()
    {
        var paths = Paths();
        if (paths.Count != 1) throw new IOException($"Expected one wired Steam Controller. Found {paths.Count}.");
        var handle = OpenDevice(paths[0], 0x80000000, 3, 0, 3, 0x40000000, 0);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        try { return new SteamUsb(handle); }
        catch { handle.Dispose(); throw; }
    }

    public async Task<byte[]> ReadAsync(CancellationToken token)
    {
        var bytes = new byte[ReportSize];
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(1000);
        try
        {
            if (await stream.ReadAsync(bytes, timeout.Token).ConfigureAwait(false) != bytes.Length)
                throw new IOException("Incomplete USB report.");
            return bytes;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new IOException("Controller stopped reporting. Reconnect manually.");
        }
    }

    public ValueTask DisposeAsync() => stream.DisposeAsync();
}
