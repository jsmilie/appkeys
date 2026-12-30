namespace AppKeys;

internal sealed record BatteryInfo(string Id, string Name, int Percent, bool Charging);

/// <summary>
/// Cached battery list for every connected mouse, lowest first. Reads run off the UI thread on startup, every few minutes and on demand
/// (the ring opening, the editor loading), so nothing on a draw path ever waits on a device. A low-battery balloon shows once per discharge.
/// </summary>
internal sealed class BatteryMonitor : IDisposable
{
    public const int LowPercent = 15, RearmPercent = 25;
    private const int RefreshMs = 5 * 60_000, RetryMs = 30_000, MinGapMs = 60_000;

    private readonly NotifyIcon _tray;
    private readonly SynchronizationContext _ui = UiThread.Context();
    private readonly CancellationTokenSource _cts = new();
    private readonly HashSet<string> _warned = [];
    private int _busy;
    private long _last = long.MinValue / 2;

    public BatteryMonitor(NotifyIcon tray)
    {
        _tray = tray;
        Current = this;
        _ = Task.Run(Loop);
    }

    public static BatteryMonitor? Current { get; private set; }

    /// <summary>The latest readings, lowest battery first. Replaced as a whole, so it is safe to read from any thread.</summary>
    public static IReadOnlyList<BatteryInfo> Mice { get; private set; } = [];

    /// <summary>Raised on the UI thread after each read.</summary>
    public static event Action<IReadOnlyList<BatteryInfo>>? Changed;

    /// <summary>Starts a read unless one is running, or one in the last minute found a mouse.</summary>
    public void Refresh()
    {
        if (Mice.Count == 0 || Environment.TickCount64 - _last >= MinGapMs) _ = Task.Run(Update);
    }

    private async Task Loop()
    {
        while (!_cts.IsCancellationRequested)
        {
            var found = await Update().ConfigureAwait(false);
            try { await Task.Delay(found ? RefreshMs : RetryMs, _cts.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
    }

    /// <returns>True when there is a reading to show.</returns>
    private async Task<bool> Update()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return Mice.Count > 0;
        try
        {
            _last = Environment.TickCount64;
            var list = new List<BatteryInfo>();
            try { list.AddRange(await BatteryHidpp.Read().ConfigureAwait(false)); }
            catch (Exception ex) { CrashLog.Write($"battery hid++ read failed: {ex}"); }
            try { list.AddRange(BatteryWindows.Read()); }
            catch (Exception ex) { CrashLog.Write($"battery windows read failed: {ex}"); }
            list.AddRange(Asleep(Mice, list, LogiDevices.List(_ => { })));
            var sorted = list.OrderBy(m => m.Percent).ThenBy(m => m.Name).ToList();
            _ui.Post(_ => Publish(sorted), null);
            return sorted.Count > 0;
        }
        finally { Interlocked.Exchange(ref _busy, 0); }
    }

    /// <summary>A sleeping mouse does not answer, so its last reading stands for as long as its receiver or cable is connected.</summary>
    internal static List<BatteryInfo> Asleep(IReadOnlyList<BatteryInfo> before, List<BatteryInfo> now, List<HidInfo> connected) =>
        [.. before.Where(m => now.All(n => n.Id != m.Id) && connected.Any(d => m.Id.StartsWith(d.Path + "#", StringComparison.OrdinalIgnoreCase)))];

    private void Publish(List<BatteryInfo> mice)
    {
        Mice = mice;
        foreach (var m in mice)
        {
            if (m.Charging || m.Percent >= RearmPercent) _warned.Remove(m.Id);
            else if (m.Percent <= LowPercent && _warned.Add(m.Id))
                _tray.ShowBalloonTip(5000, "AppKeys", $"{m.Name} battery is at {m.Percent}%.", ToolTipIcon.Warning);
        }
        Changed?.Invoke(mice);
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (Current == this) Current = null;
    }
}
