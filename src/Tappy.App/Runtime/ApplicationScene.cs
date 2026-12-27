using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Tappy.App.Runtime;

internal sealed class ApplicationScene
{
    internal sealed record Rule(string Session, string Executable, string Bank);
    private volatile Rule[] _rules = [];
    internal Rule? Current
    {
        get => _rules.LastOrDefault();
        set => _rules = value == null ? [] : [value];
    }
    internal IReadOnlyList<Rule> Active => _rules;
    internal void Add(Rule rule) => _rules = [.. _rules.Where(r => r.Session == rule.Session &&
        !string.Equals(r.Executable, rule.Executable, StringComparison.OrdinalIgnoreCase)), rule];

    internal string? Resolve(string session, Func<string?> foreground)
    {
        var rules = _rules;
        if (rules.Length == 0 || rules[0].Session != session) return null;
        var name = foreground();
        return Array.Find(rules, r => string.Equals(r.Executable, name, StringComparison.OrdinalIgnoreCase))?.Bank;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);

    internal static string? Foreground()
    {
        try
        {
            if (GetWindowThreadProcessId(GetForegroundWindow(), out var pid) == 0 || pid <= 0) return null;
            using var process = Process.GetProcessById(pid);
            return process.ProcessName;
        }
        catch (Exception) { return null; }
    }

    internal static string[] VisibleApps()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try { if (process.MainWindowHandle != IntPtr.Zero) names.Add(process.ProcessName); }
                catch (Exception) { /* Window closed or inaccessible. */ }
            }
        }
        return [.. names];
    }

    internal static string[] InstalledNames()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hive in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
        {
            using var apps = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths");
            if (apps == null) continue;
            foreach (var name in apps.GetSubKeyNames().Where(n => n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
                names.Add(Path.GetFileNameWithoutExtension(name));
        }
        return [.. names];
    }

    internal static string[] MenuLabels()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            var path = Environment.GetFolderPath(folder);
            if (!Directory.Exists(path)) continue;
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                MaxRecursionDepth = 8
            };
            foreach (var link in Directory.EnumerateFiles(path, "*.lnk", options)) names.Add(Path.GetFileNameWithoutExtension(link));
        }
        return [.. names];
    }

}
