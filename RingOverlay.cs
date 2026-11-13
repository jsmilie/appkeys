namespace AppKeys;

/// <summary>The live ring: translucent slots around a center close button. Never takes focus, so a slot's macro reaches the app you were in.</summary>
internal sealed partial class RingOverlay : Form
{
    private const int ExNoActivate = 0x08000000, ExToolWindow = 0x80, ExLayered = 0x80000;
    private const double EdgePad = 34, CenterSize = 30, IconSize = 26;
    private const int OpenMs = 220;

    private sealed record Node(RingSlot Slot, PointF Center, float Radius);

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
        _look = RingLook.Get(view.Style);
        _pointer = pointer;
        _hover = null;
        _hoverCenter = false;
        Location = pointer;
        _ = Handle;
        Fit();
        _progress = view.Motion ? 0 : 1;
        _opened = DateTime.UtcNow;
        if (view.Motion) _anim.Start(); else _anim.Stop();
        if (!Visible) Show();
        Render();
    }

    public void HideRing()
    {
        _anim.Stop();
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
        var t = (float)((DateTime.UtcNow - _opened).TotalMilliseconds / OpenMs);
        if (t >= 1) { t = 1; _anim.Stop(); }
        _progress = t;
        Render();
    }

    private void Fit()
    {
        float s = DeviceDpi / 96f;
        var points = Enumerable.Range(0, RingLayout.Count).Where(i => _view.Slots[i] is not null)
            .Select(i => (i, p: RingLayout.At(_view.Layout, i, _view.Points))).ToList();
        double extent = points.Count == 0 ? 0 : points.Max(t => Math.Max(Math.Abs(t.p.X), Math.Abs(t.p.Y)));
        int half = (int)Math.Ceiling((Math.Max(extent + RingLayout.SlotSize / 2, CenterSize) + EdgePad) * s);
        var area = Screen.FromPoint(_pointer).WorkingArea;
        var x = Math.Clamp(_pointer.X - half, area.Left, Math.Max(area.Left, area.Right - 2 * half));
        var y = Math.Clamp(_pointer.Y - half, area.Top, Math.Max(area.Top, area.Bottom - 2 * half));
        Bounds = new Rectangle(x, y, 2 * half, 2 * half);
        _nodes = [.. points.Select(t => new Node(_view.Slots[t.i]!, new PointF(half + (float)t.p.X * s, half + (float)t.p.Y * s), (float)RingLayout.SlotSize / 2 * s))];
    }

    private PointF CenterPoint => new(Width / 2f, Height / 2f);
    private float CenterRadius => (float)CenterSize / 2 * DeviceDpi / 96f;

    private Node? HitNode(Point p) => _nodes.FirstOrDefault(n => Dist(p, n.Center) <= n.Radius);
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
        Render();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        if (HitNode(e.Location) is { } node) _pick(node.Slot);
        else if (HitCenter(e.Location)) HideRing();
    }

    // The window is layered: Render pushes the bitmap itself, so WinForms painting is skipped.
    protected override void OnPaint(PaintEventArgs e) { }
    protected override void OnPaintBackground(PaintEventArgs e) { }
}
