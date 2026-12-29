namespace AppKeys;

/// <summary>Shows that a repeating macro is running: an active tray icon and tooltip, and the pointer overlay. Follows <see cref="MacroActivity"/>.</summary>
internal sealed class MacroIndicator : IDisposable
{
    private readonly NotifyIcon _tray;
    private readonly Func<bool> _overlayEnabled;
    private readonly Icon _normalIcon = AppIcon.Small();
    private readonly Icon _activeIcon = AppIcon.SmallActive();
    private readonly MacroOverlay _overlay = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 50 };
    private string _baseText = "AppKeys";

    public MacroIndicator(NotifyIcon tray, Func<bool> overlayEnabled)
    {
        _tray = tray;
        _overlayEnabled = overlayEnabled;
        _tray.Icon = _normalIcon;
        _timer.Tick += (_, _) => Refresh();
        MacroActivity.Changed += OnChanged;
    }

    /// <summary>What the tooltip says when no macro is running.</summary>
    public string BaseText
    {
        set
        {
            _baseText = value;
            Refresh();
        }
    }

    private void OnChanged()
    {
        if (MacroActivity.Any) _timer.Start();
        else _timer.Stop();
        Refresh();
    }

    private void Refresh()
    {
        var running = MacroActivity.Any;
        var trayWait = running ? MacroActivity.RemainingWaitMs(overlayOnly: false) : 0;
        SetTray(running ? _activeIcon : _normalIcon,
            !running ? _baseText : trayWait > 0 ? $"AppKeys: waiting {MacroActivity.FormatSeconds(trayWait)} s" : "AppKeys: macro running");

        if (running && MacroActivity.AnyOverlay && _overlayEnabled())
        {
            var wait = MacroActivity.RemainingWaitMs(overlayOnly: true);
            var parts = new[] { wait > 0 ? MacroActivity.FormatSeconds(wait) : null, MacroActivity.OverlayLabels() }.Where(p => p is not null);
            _overlay.ShowAt(parts.Any() ? string.Join(" - ", parts) : null, Cursor.Position);
        }
        else _overlay.HideOverlay();
    }

    private void SetTray(Icon icon, string text)
    {
        if (!ReferenceEquals(_tray.Icon, icon)) _tray.Icon = icon;
        text = text.Length > 63 ? text[..63] : text;
        if (_tray.Text != text) _tray.Text = text;
    }

    public void Dispose()
    {
        MacroActivity.Changed -= OnChanged;
        _timer.Dispose();
        _overlay.Dispose();
        _activeIcon.Dispose();
        _normalIcon.Dispose();
    }
}
