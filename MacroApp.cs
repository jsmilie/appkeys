using System.ComponentModel;
using System.Diagnostics;
using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>Minimizes the app when its window is already focused, focuses it otherwise (restoring a minimized window), and starts it when not running.</summary>
internal sealed class AppStep(string path, string args, int after) : Step(after)
{
    private const int SwRestore = 9;
    private const int SwMinimize = 6;
    private const int UnassignedVk = 0xE8;

    /// <summary>Set by the host to show a start failure to the user.</summary>
    public static Action<string>? Failed { get; set; }

    public override string Label => $"app {System.IO.Path.GetFileName(path)}";

    public override Task Run(MacroState state, CancellationToken ct)
    {
        var full = Environment.ExpandEnvironmentVariables(path);
        if (!TryFocus(System.IO.Path.GetFileNameWithoutExtension(full))) Start(full);
        return Task.CompletedTask;
    }

    // An app running only in the tray has no window to focus, so it is started again and usually signals its first instance.
    private static bool TryFocus(string processName)
    {
        foreach (var p in Process.GetProcessesByName(processName))
        {
            using (p)
            {
                try
                {
                    var hwnd = p.MainWindowHandle;
                    if (hwnd == 0) continue;
                    if (!IsIconic(hwnd) && GetForegroundWindow() == hwnd)
                    {
                        ShowWindow(hwnd, SwMinimize);
                        return true;
                    }
                    FocusWindow(hwnd);
                    return true;
                }
                catch (InvalidOperationException) { }
            }
        }
        return false;
    }

    public static void FocusWindow(nint hwnd)
    {
        if (IsIconic(hwnd)) ShowWindow(hwnd, SwRestore);
        // Windows only lets the process that got the last input take the foreground; an injected key counts as input.
        Injector.SendKey(UnassignedVk, false);
        Injector.SendKey(UnassignedVk, true);
        SetForegroundWindow(hwnd);
    }

    private void Start(string full)
    {
        try
        {
            Process.Start(new ProcessStartInfo(full, args)
            {
                UseShellExecute = true,
                WorkingDirectory = System.IO.Path.GetDirectoryName(full) ?? "",
            })?.Dispose();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or ArgumentException)
        {
            Failed?.Invoke($"Could not start {System.IO.Path.GetFileName(full)}: {ex.Message}");
        }
    }
}
