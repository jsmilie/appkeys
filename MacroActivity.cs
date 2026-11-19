namespace AppKeys;

/// <summary>Which repeating (hold or toggle) macros are running and how long their current Wait has left. Read by the tray and overlay; UI thread only.</summary>
internal static class MacroActivity
{
    /// <summary>Waits shorter than this show no countdown; the default block delays would only flicker.</summary>
    public const int MinCountdownMs = 1000;

    private static readonly HashSet<MacroOutput> Running = [];

    public static event Action? Changed;

    public static bool Any => Running.Count > 0;
    public static bool AnyWithText => Running.Any(m => m.HasText);

    public static void Add(MacroOutput macro)
    {
        if (Running.Add(macro)) Changed?.Invoke();
    }

    public static void Remove(MacroOutput macro)
    {
        if (Running.Remove(macro)) Changed?.Invoke();
    }

    /// <summary>Longest time left on a running Wait, or 0 when none counts down. With textOnly, only macros that type text are considered.</summary>
    public static long RemainingWaitMs(bool textOnly)
    {
        var now = Environment.TickCount64;
        long best = 0;
        foreach (var m in Running)
        {
            if (textOnly && !m.HasText) continue;
            best = Math.Max(best, m.WaitEndTicks - now);
        }
        return best;
    }

    /// <summary>One decimal up to 9.9 s, whole seconds from 10 s up.</summary>
    public static string FormatSeconds(long ms) =>
        ms <= 9_900 ? $"{Math.Ceiling(ms / 100.0) / 10:0.0}" : $"{Math.Ceiling(ms / 1000.0):0}";
}
