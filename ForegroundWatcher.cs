using System.Text;
using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>Raises <see cref="Changed"/> with the foreground process exe name (lowercase) on focus change.</summary>
internal sealed class ForegroundWatcher : IDisposable
{
    private readonly WinEventProc _proc;
    private nint _hook;

    public event Action<string>? Changed;

    public ForegroundWatcher()
    {
        _proc = OnEvent;
        _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, _proc, 0, 0,
            WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
    }

    public void Raise() => Changed?.Invoke(GetExe(GetForegroundWindow()));

    private void OnEvent(nint hook, uint evt, nint hwnd, int idObject, int idChild, uint thread, uint time)
        => Changed?.Invoke(GetExe(hwnd));

    private static string GetExe(nint hwnd) => Path.GetFileName(PathOf(hwnd)).ToLowerInvariant();

    /// <summary>Full exe path of the window's process, or "" when it cannot be read.</summary>
    public static string PathOf(nint hwnd)
    {
        if (hwnd == 0) return "";
        GetWindowThreadProcessId(hwnd, out var pid);
        var handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == 0) return "";
        try
        {
            var sb = new StringBuilder(1024);
            uint size = (uint)sb.Capacity;
            return QueryFullProcessImageName(handle, 0, sb, ref size) ? sb.ToString() : "";
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    public void Dispose()
    {
        if (_hook != 0)
        {
            UnhookWinEvent(_hook);
            _hook = 0;
        }
    }
}
