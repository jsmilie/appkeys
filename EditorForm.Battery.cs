namespace AppKeys;

internal sealed partial class EditorForm
{
    private void StartBattery() => BatteryMonitor.Changed += PostBattery;

    private void StopBattery() => BatteryMonitor.Changed -= PostBattery;

    private void PostBattery(IReadOnlyList<BatteryInfo> mice)
    {
        if (_web.CoreWebView2 is null || IsDisposed) return;
        Post(new { type = "battery", mice = mice.Select(m => new { m.Name, m.Percent, m.Charging }) });
    }
}
