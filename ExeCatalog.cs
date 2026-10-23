using System.Diagnostics;
using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed record ProcessDto(string Exe, string Display, string Label);

/// <summary>Exe name normalization and the list of running apps offered in the editor.</summary>
internal static class ExeCatalog
{
    public static List<string> NormalizeExes(IEnumerable<string>? values)
    {
        var result = new List<string>();
        foreach (var value in values ?? [])
        {
            var exe = NormalizeExe(value);
            if (exe is not null && !result.Contains(exe, StringComparer.OrdinalIgnoreCase))
                result.Add(exe);
        }
        return result;
    }

    public static string? NormalizeExe(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string name;
        try { name = System.IO.Path.GetFileName(value.Trim()); }
        catch (ArgumentException) { return null; }
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name += ".exe";
        return name.ToLowerInvariant();
    }

    public static List<ProcessDto> RunningProcesses()
    {
        var names = new SortedDictionary<string, ProcessDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (p.MainWindowHandle == 0 || !IsWindowVisible(p.MainWindowHandle)) continue;
                    var exe = NormalizeExe(p.ProcessName);
                    if (exe is null) continue;
                    var label = string.IsNullOrWhiteSpace(p.MainWindowTitle) ? p.ProcessName : p.MainWindowTitle.Trim();
                    if (!names.ContainsKey(exe)) names[exe] = new ProcessDto(exe, p.ProcessName + ".exe", label);
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        return [.. names.Values];
    }
}
