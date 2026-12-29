namespace AppKeys;

/// <summary>Which repeating (hold or toggle) macros are running and how long their current Wait has left. Read by the tray and overlay; UI thread only.</summary>
internal static class MacroActivity
{
    /// <summary>Waits shorter than this show no countdown; the default block delays would only flicker.</summary>
    public const int MinCountdownMs = 1000;

    private static readonly HashSet<MacroOutput> Running = [];

    public static event Action? Changed;

    public static bool Any => Running.Count > 0;
    public static bool AnyOverlay => Running.Any(m => m.ShowsOverlay);

    /// <summary>Labels of the running macros that show the overlay, joined; null when there are none.</summary>
    public static string? OverlayLabels()
    {
        var labels = Running.Where(m => m.IndicatorLabel is not null).Select(m => m.IndicatorLabel!).Distinct().ToList();
        return labels.Count == 0 ? null : string.Join(", ", labels);
    }

    public static void Add(MacroOutput macro)
    {
        if (Running.Add(macro)) Changed?.Invoke();
    }

    public static void Remove(MacroOutput macro)
    {
        if (Running.Remove(macro)) Changed?.Invoke();
    }

    /// <summary>Longest time left on a running Wait, or 0 when none counts down. With overlayOnly, only macros that show the overlay are considered.</summary>
    public static long RemainingWaitMs(bool overlayOnly)
    {
        var now = Environment.TickCount64;
        long best = 0;
        foreach (var m in Running)
        {
            if (overlayOnly && !m.ShowsOverlay) continue;
            best = Math.Max(best, m.WaitEndTicks - now);
        }
        return best;
    }

    /// <summary>Tick count when the longest running Wait ends; in the past or 0 when none counts down.</summary>
    public static long WaitEndTicks => Running.Count == 0 ? 0 : Running.Max(m => m.WaitEndTicks);

    /// <summary>One decimal up to 9.9 s, whole seconds from 10 s up.</summary>
    public static string FormatSeconds(long ms) =>
        ms <= 9_900 ? $"{Math.Ceiling(ms / 100.0) / 10:0.0}" : $"{Math.Ceiling(ms / 1000.0):0}";
}
