using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace Tappy.App.Services;

internal sealed class SignInShortcut(string folder, string settings, string executable)
{
    private readonly string _link = Path.Combine(folder, "Tappy.lnk");
    private readonly string _receipt = Path.Combine(settings, "sign-in.json");
    private sealed record Receipt(string Target, string Digest);

    internal static SignInShortcut ForCurrentUser()
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        var executable = Environment.ProcessPath;
        if (!Directory.Exists(folder) || !string.Equals(Path.GetFileName(executable), "Tappy.exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Sign-in is available from an installed or portable Tappy.exe with a Startup folder.");
        return new(folder, StudioData.Root, executable!);
    }

    private static string Digest(string path)
    {
        var info = new FileInfo(path);
        if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length is < 1 or > 1048576)
            throw new InvalidDataException("Unexpected shortcut file. Review the Startup folder manually.");
        return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    }

    internal bool Enabled()
    {
        if (!File.Exists(_link)) return false;
        var receipt = File.Exists(_receipt) ? JsonSerializer.Deserialize<Receipt>(File.ReadAllBytes(_receipt)) : null;
        if (receipt == null || !string.Equals(receipt.Target, executable, StringComparison.OrdinalIgnoreCase) ||
            receipt.Digest != Digest(_link))
            throw new InvalidOperationException("The Startup shortcut belongs to another installation or has changed. It was left untouched.");
        return true;
    }

    internal void Set(bool enabled, Action<string, string>? writer = null)
    {
        if (Enabled() == enabled) return;
        if (!enabled)
        {
            File.Delete(_link);
            File.Delete(_receipt);
            return;
        }
        if (!File.Exists(executable)) throw new FileNotFoundException("Tappy executable is unavailable.");
        Directory.CreateDirectory(settings);
        var temporary = Path.Combine(settings, Guid.NewGuid().ToString("N") + ".lnk");
        var record = temporary + ".json";
        try
        {
            (writer ?? WriteShortcut)(temporary, executable);
            File.WriteAllBytes(record, JsonSerializer.SerializeToUtf8Bytes(new Receipt(executable, Digest(temporary))));
            File.Move(record, _receipt, true);
            File.Move(temporary, _link, false);
        }
        finally
        {
            File.Delete(temporary);
            File.Delete(record);
        }
    }

    private static void WriteShortcut(string path, string target)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell", true)!;
        dynamic shell = Activator.CreateInstance(type)!;
        try
        {
            dynamic link = shell.CreateShortcut(path);
            try
            {
                link.TargetPath = target;
                link.WorkingDirectory = Path.GetDirectoryName(target);
                link.Description = "Tappy";
                link.Save();
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }
}
