using System.Text;
using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed record Minimized(nint Hwnd, uint Pid, string Exe, DateTime At);

/// <summary>Windows the minimize widget minimized, newest last. Entries are checked only when read, so nothing tracks window events.</summary>
internal static class MinimizedWindows
{
    public const int Max = 3;
    private const int SwMinimize = 6;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
    private static readonly string[] ShellClasses = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"];
    private static readonly List<Minimized> Items = [];

    /// <summary>Minimizes the foreground window and remembers it. The ring never takes focus, so that is the window you were in.</summary>
    public static void Minimize()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == 0) return;
        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == Environment.ProcessId || IsShell(hwnd)) return;
        ShowWindow(hwnd, SwMinimize);
        Items.RemoveAll(m => m.Hwnd == hwnd);
        Items.Add(new Minimized(hwnd, pid, ForegroundWatcher.PathOf(hwnd), DateTime.UtcNow));
        while (Items.Count > Max) Items.RemoveAt(0);
    }

    /// <summary>The entries still worth restoring, newest first. Drops closed windows, ones restored elsewhere, reused handles and old entries.</summary>
    public static List<Minimized> Valid()
    {
        var now = DateTime.UtcNow;
        Items.RemoveAll(m =>
        {
            GetWindowThreadProcessId(m.Hwnd, out var pid);
            return !IsWindow(m.Hwnd) || !IsIconic(m.Hwnd) || pid != m.Pid || now - m.At > Lifetime;
        });
        return [.. Items.AsEnumerable().Reverse()];
    }

    public static void Restore(Minimized entry)
    {
        Items.Remove(entry);
        AppStep.FocusWindow(entry.Hwnd);
    }

    private static bool IsShell(nint hwnd)
    {
        var name = new StringBuilder(64);
        GetClassNameW(hwnd, name, name.Capacity);
        return ShellClasses.Contains(name.ToString());
    }
}
