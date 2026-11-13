namespace AppKeys;

/// <summary>A small pill near the mouse pointer: a dot, plus the Wait countdown when there is one. Never takes focus and ignores clicks.</summary>
internal sealed class MacroOverlay : Form
{
    private const int ExNoActivate = 0x08000000, ExTransparent = 0x20, ExToolWindow = 0x80;
    private const int PointerOffset = 16, DotSize = 10, Pad = 6, Gap = 6;

    private static readonly Color Panel = Color.FromArgb(0x12, 0x15, 0x1C);
    private static readonly Color Dot = Color.FromArgb(0x34, 0xD3, 0x99);
    private static readonly Color Ink = Color.FromArgb(0xE8, 0xEA, 0xF0);

    private string? _text;

    public MacroOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Panel;
        Font = new Font("Segoe UI", 9f);
        DoubleBuffered = true;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= ExNoActivate | ExTransparent | ExToolWindow;
            return cp;
        }
    }

    public void ShowAt(string? text, Point pointer)
    {
        if (text != _text || !Visible) Fit(text);
        var s = DeviceDpi / 96f;
        var offset = (int)(PointerOffset * s);
        var area = Screen.FromPoint(pointer).WorkingArea;
        var x = pointer.X + offset + Width > area.Right ? pointer.X - offset - Width : pointer.X + offset;
        var y = pointer.Y + offset + Height > area.Bottom ? pointer.Y - offset - Height : pointer.Y + offset;
        if (Location != new Point(x, y)) Location = new Point(x, y);
        if (!Visible) Show();
    }

    public void HideOverlay()
    {
        if (Visible) Hide();
    }

    private void Fit(string? text)
    {
        _text = text;
        var s = DeviceDpi / 96f;
        int pad = (int)(Pad * s), dot = (int)(DotSize * s), gap = (int)(Gap * s);
        var textWidth = text is null ? 0 : TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding).Width + gap;
        Size = new Size(pad * 2 + dot + textWidth, pad * 2 + dot);
        using var path = Pill(new Rectangle(Point.Empty, Size));
        Region?.Dispose();
        Region = new Region(path);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var s = DeviceDpi / 96f;
        int pad = (int)(Pad * s), dot = (int)(DotSize * s), gap = (int)(Gap * s);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(Dot);
        e.Graphics.FillEllipse(brush, pad, pad, dot, dot);
        if (_text is null) return;
        var bounds = new Rectangle(pad + dot + gap, 0, Width - pad - dot - gap, Height);
        TextRenderer.DrawText(e.Graphics, _text, Font, bounds, Ink,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }

    private static System.Drawing.Drawing2D.GraphicsPath Pill(Rectangle r)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        var d = r.Height;
        path.AddArc(r.X, r.Y, d, d, 90, 180);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 180);
        path.CloseFigure();
        return path;
    }
}
