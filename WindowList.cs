using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AppKeys;

internal sealed record AppWindow(nint Hwnd, string Title, bool Focused);

/// <summary>The visible top-level windows of every process running an exe, in Z-order (most recently used first).</summary>
internal static class WindowList
{
    public const int Max = 5;

    private const int GwOwner = 4, GwlExStyle = -20, DwmaCloaked = 14;
    private const long ExToolWindow = 0x80, ExAppWindow = 0x40000;
    private static readonly string[] Separators = [" - ", " | ", " \u2014 ", " \u2013 "];

    private delegate bool EnumProc(nint hwnd, nint lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, nint lParam);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, int cmd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern nint GetWindowLongPtr(nint hwnd, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(nint hwnd, char[] text, int max);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);

    public static string ProcessName(string exePath) =>
        Path.GetFileNameWithoutExtension(Environment.ExpandEnvironmentVariables(exePath));

    // Product names never change while the app runs, and reading a process's version info is slow, so ask once per exe name.
    private static readonly Dictionary<string, string[]> AppNames = [];

    private static string[] NamesFor(string name, Process[] processes)
    {
        lock (AppNames)
        {
            if (AppNames.TryGetValue(name, out var known)) return known;
            var apps = new List<string> { name };
            foreach (var p in processes)
            {
                try
                {
                    var info = p.MainModule?.FileVersionInfo;
                    if (!string.IsNullOrWhiteSpace(info?.ProductName)) apps.Add(info.ProductName);
                    if (!string.IsNullOrWhiteSpace(info?.FileDescription)) apps.Add(info.FileDescription);
                    break;
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            }
            return AppNames[name] = [.. apps];
        }
    }

    public static List<AppWindow> For(string exePath)
    {
        var name = ProcessName(exePath);
        if (name.Length == 0) return [];
        var processes = Process.GetProcessesByName(name);
        var pids = new HashSet<uint>();
        string[] apps;
        try
        {
            foreach (var p in processes) pids.Add((uint)p.Id);
            apps = pids.Count == 0 ? [] : NamesFor(name, processes);
        }
        finally { foreach (var p in processes) p.Dispose(); }
        if (pids.Count == 0) return [];

        var foreground = NativeMethods.GetForegroundWindow();
        var found = new List<AppWindow>();
        EnumWindows((hwnd, _) =>
        {
            if (found.Count >= Max) return false;
            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (!pids.Contains(pid) || !IsRealWindow(hwnd)) return true;
            var title = TitleOf(hwnd);
            if (title.Length > 0) found.Add(new AppWindow(hwnd, StripApp(title, apps), hwnd == foreground));
            return true;
        }, 0);
        return found;
    }

    private static bool IsRealWindow(nint hwnd)
    {
        if (!NativeMethods.IsWindowVisible(hwnd) || GetWindow(hwnd, GwOwner) != 0) return false;
        var style = GetWindowLongPtr(hwnd, GwlExStyle);
        if ((style & ExToolWindow) != 0 && (style & ExAppWindow) == 0) return false;
        return DwmGetWindowAttribute(hwnd, DwmaCloaked, out var cloaked, sizeof(int)) != 0 || cloaked == 0;
    }

    private static string TitleOf(nint hwnd)
    {
        var buffer = new char[256];
        var n = GetWindowTextW(hwnd, buffer, buffer.Length);
        return new string(buffer, 0, Math.Max(n, 0)).Trim();
    }

    /// <summary>Removes the app name from either end ("Chat | Ann | Microsoft Teams" becomes "Chat | Ann"); keeps the title when nothing else is left.</summary>
    public static string StripApp(string title, IEnumerable<string> apps)
    {
        foreach (var app in apps)
            foreach (var sep in Separators)
            {
                if (title.EndsWith(sep + app, StringComparison.OrdinalIgnoreCase) && title.Length > sep.Length + app.Length)
                    return title[..^(sep.Length + app.Length)].Trim();
                if (title.StartsWith(app + sep, StringComparison.OrdinalIgnoreCase) && title.Length > sep.Length + app.Length)
                    return title[(app.Length + sep.Length)..].Trim();
            }
        return title;
    }
}
