namespace AppKeys;

/// <summary>App nodes with 2 or more open windows: a count badge, and a dwell arc of those windows (same arc as folders).</summary>
internal sealed partial class RingOverlay
{
    private const int MaxTitle = 40;

    // Slots whose app had 2 or more windows when the ring opened; the arc re-reads the list when it opens.
    private Dictionary<RingSlot, int> _windows = [];

    private static string? AppPathOf(RingSlot s) => s is { Folder: false, Widget: null, Macro: not null }
        ? s.Macro.Actions.FirstOrDefault(a => a.Type == MacroTypes.App && !string.IsNullOrWhiteSpace(a.Value))?.Value
        : null;

    private static bool IsMinimizer(RingSlot s) => s is { Widget: RingWidgets.Minimize, InFolder: false };

    private void LoadWindows()
    {
        var restorable = MinimizedWindows.Valid().Count;
        _windows = restorable == 0 ? [] : _view.Slots.OfType<RingSlot>().Where(IsMinimizer).ToDictionary(s => s, _ => restorable);
        var paths = _view.Slots.OfType<RingSlot>().Select(s => (s, path: AppPathOf(s))).Where(t => t.path is not null).ToList();
        if (paths.Count == 0) return;
        var view = _view;
        // Off the UI thread so opening the ring never waits on process and window enumeration; the badge appears when it finishes.
        Task.Run(() => paths.Select(t => (t.s, n: WindowList.For(t.path!).Count)).Where(t => t.n >= 2).ToDictionary(t => t.s, t => t.n))
            .ContinueWith(task =>
            {
                if (task.IsFaulted || !Visible || view != _view) return;
                foreach (var (slot, n) in task.Result) _windows[slot] = n;
                if (task.Result.Count > 0) Render();
            }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private bool OpensArc(Node n) => n != _open && n.Window == 0 && (n.Slot.Folder || _windows.ContainsKey(n.Slot));

    private void OpenWindows(Node app)
    {
        if (IsMinimizer(app.Slot))
        {
            if (MinimizedWindows.Valid() is { Count: > 0 } minimized)
                OpenArc(app, [.. minimized.Select((m, i) => new Node(
                    new RingSlot(i, Path.GetFileNameWithoutExtension(m.Exe), RingIcons.ExePrefix + m.Exe, null), default, 0, m.Hwnd))]);
            return;
        }
        if (AppPathOf(app.Slot) is not { } path || WindowList.For(path) is not { Count: >= 2 } list) return;
        var icon = RingIcons.ExePrefix + path;
        OpenArc(app, [.. list.Select((w, i) => new Node(
            new RingSlot(i, w.Title.Length > MaxTitle ? w.Title[..MaxTitle] : w.Title, icon, null), default, 0, w.Hwnd, w.Focused))]);
    }

    private void DrawBadge(Graphics g, float s, Node n, PointF c, float r, float alpha)
    {
        if (!_windows.TryGetValue(n.Slot, out var count)) return;
        float d = 14 * s;
        var rect = new RectangleF(c.X + r * 0.55f, c.Y - r * 0.55f - d, d, d);
        using var fill = new SolidBrush(Fade(_look.Accent, alpha));
        g.FillEllipse(fill, rect);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var font = new Font(Font.FontFamily, 7f * s, FontStyle.Bold, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(Fade(Color.White, alpha));
        g.DrawString(count.ToString(), font, ink, rect, format);
    }
}
