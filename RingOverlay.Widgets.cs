namespace AppKeys;

/// <summary>Widget slots can change while the ring is open (a hotkey or another app mutes the mic), so the ring re-reads their icons.</summary>
internal sealed partial class RingOverlay
{
    private readonly System.Windows.Forms.Timer _poll = new() { Interval = 300 };
    private string _shown = "";

    private void InitWidgets() => _poll.Tick += (_, _) =>
    {
        var now = WidgetIcons();
        if (now == _shown) return;
        _shown = now;
        Render();
    };

    private void StartWidgets()
    {
        _shown = WidgetIcons();
        if (_shown.Length > 0) _poll.Start(); else _poll.Stop();
    }

    private string WidgetIcons() => string.Concat(_view.Slots.OfType<RingSlot>()
        .SelectMany(s => (s.Children ?? []).Prepend(s))
        .Where(s => s.Widget is not null).Select(s => s.ShownIcon() + ";"));
}
