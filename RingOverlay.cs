namespace AppKeys;

/// <summary>The live ring: translucent slots around a center close button. Never takes focus, so a slot's macro reaches the app you were in.</summary>
internal sealed partial class RingOverlay : Form
{
    private const int ExNoActivate = 0x08000000, ExToolWindow = 0x80, ExLayered = 0x80000;
    private const double EdgePad = 34, CenterSize = 30, IconSize = 26;
    private const int OpenMs = 220;

    private sealed record Node(RingSlot Slot, PointF Center, float Radius, nint Window = 0, bool Focused = false);

    private readonly Action<RingSlot> _pick;
    private readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };
    private List<Node> _nodes = [];
    private Node? _hover;
    private bool _hoverCenter;
    private RingView _view = RingView.Empty;
    private Point _pointer;
    private DateTime _opened;
    private float _progress = 1;

    public RingOverlay(Action<RingSlot> pick)
    {
        _pick = pick;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Font = new Font("Segoe UI", 9f);
        _anim.Tick += (_, _) => Tick();
        InitFolders();
        InitWidgets();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= ExNoActivate | ExToolWindow | ExLayered;
            return cp;
        }
    }

    public void ShowAt(Point pointer, RingView view)
    {
        _view = view;
        _look = RingLook.For(new RingConfig
        {
            Style = view.Style, Compact = view.Compact, CustomTop = view.CustomTop, CustomBottom = view.CustomBottom,
            CustomGradient = view.CustomGradient, CustomTransparency = view.CustomTransparency,
        });
        _pointer = pointer;
        _hover = null;
        _hoverCenter = false;
        BatteryMonitor.Current?.Refresh();
        ResetFolders();
        LoadWindows();
        Location = pointer;
        _ = Handle;
        Fit();
        _progress = view.Motion ? 0 : 1;
        _opened = DateTime.UtcNow;
        StartWidgets();
        if (view.Motion) _anim.Start(); else _anim.Stop();
        Render(); // before Show: the layered window still holds the previous full frame, which flashed for a moment on each open
        if (!Visible) Show();
        Render();
    }

    public void HideRing()
    {
        _anim.Stop();
        _poll.Stop();
        ResetFolders();
        if (Visible) Hide();
    }

    public bool Contains(Point screen)
    {
        var p = PointToClient(screen);
        return HitNode(p) is not null || HitCenter(p);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (Visible) { Fit(); Render(); }
    }

    private void Tick()
    {
        var now = DateTime.UtcNow;
        _progress = Math.Min(1f, (float)((now - _opened).TotalMilliseconds / OpenMs));
        _kidProgress = Math.Min(1f, (float)((now - _kidsOpened).TotalMilliseconds / OpenMs));
        if (_progress >= 1 && _kidProgress >= 1) _anim.Stop();
        Render();
    }

    private void Fit()
    {
        float s = DeviceDpi / 96f;
        var slotSize = RingLayout.SlotSizeFor(_view.Compact);
        var points = Enumerable.Range(0, RingLayout.Count).Where(i => _view.Slots[i] is { } slot && !RingWidgets.Hidden(slot))
            .Select(i => (i, p: RingLayout.Scale(RingLayout.At(_view.Layout, i, _view.Points), _view.Compact))).ToList();
        double ringExtent = points.Count == 0 ? 0 : points.Max(t => Math.Max(Math.Abs(t.p.X), Math.Abs(t.p.Y)));
        double extent = Math.Max(FolderExtent(), ringExtent);
        int half = (int)Math.Ceiling((Math.Max(extent + slotSize / 2, CenterSize) + EdgePad) * s);
        // Only the ring itself is kept on screen, so it stays centered on the cursor. The window is sized for the folder arcs
        // and may overhang the screen edge; it is transparent, and an arc that would leave the screen is the only part lost.
        int keep = (int)Math.Ceiling((Math.Max(ringExtent + slotSize / 2, CenterSize) + EdgePad) * s);
        var area = Screen.FromPoint(_pointer).WorkingArea;
        var cx = Math.Clamp(_pointer.X, area.Left + Math.Min(keep, area.Width / 2), area.Right - Math.Min(keep, area.Width / 2));
        var cy = Math.Clamp(_pointer.Y, area.Top + Math.Min(keep, area.Height / 2), area.Bottom - Math.Min(keep, area.Height / 2));
        Bounds = new Rectangle(cx - half, cy - half, 2 * half, 2 * half);
        _nodes = [.. points.Select(t => new Node(_view.Slots[t.i]!, new PointF(half + (float)t.p.X * s, half + (float)t.p.Y * s), (float)slotSize / 2 * s))];
    }

    private PointF CenterPoint => new(Width / 2f, Height / 2f);
    private float CenterRadius => (float)CenterSize / 2 * DeviceDpi / 96f;

    // While a folder is open the dimmed top-level nodes are inert; only the folder and its children respond.
    private Node? HitNode(Point p) => (_open is null ? _nodes : _kids.Append(_open)).FirstOrDefault(n => Dist(p, n.Center) <= n.Radius);
    private bool HitCenter(Point p) => Dist(p, CenterPoint) <= CenterRadius;
    private static double Dist(Point p, PointF c) => Math.Sqrt((p.X - c.X) * (p.X - c.X) + (p.Y - c.Y) * (p.Y - c.Y));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var node = HitNode(e.Location);
        var center = node is null && HitCenter(e.Location);
        if (node == _hover && center == _hoverCenter) return;
        if (node is not null && _view.Haptics) MxMaster.Current?.Haptic(_view.HapticWave, _view.HapticLevel);
        _hover = node;
        _hoverCenter = center;
        _dwell.Stop();
        if (center && _open is not null)
        {
            CloseFolder();
            return;
        }
        if (node is not null && OpensArc(node)) _dwell.Start();
        Render();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        if (HitNode(e.Location) is { } node)
        {
            if (node.Window != 0)
            {
                HideRing();
                AppStep.FocusWindow(node.Window);
            }
            else if (!node.Slot.Folder) _pick(node.Slot);
            else if (node == _open) CloseFolder();
            else OpenFolder(node);
        }
        else if (HitCenter(e.Location))
        {
            if (_open is not null) CloseFolder(); else HideRing();
        }
    }

    // The window is layered: Render pushes the bitmap itself, so WinForms painting is skipped.
    protected override void OnPaint(PaintEventArgs e) { }
    protected override void OnPaintBackground(PaintEventArgs e) { }
}
