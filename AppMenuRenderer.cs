using System.Drawing.Drawing2D;

namespace AppKeys;

/// <summary>Draws the tray menu with the AppKeys palette. Text, layout and behavior stay native.</summary>
internal sealed class AppMenuRenderer : ToolStripProfessionalRenderer
{
    private const int ItemInset = 4;
    private const int ItemRadius = 8;

    public MenuPalette Palette { get; set; } = MenuPalette.Dark;

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var brush = new SolidBrush(Palette.Background);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    // The window border is drawn by DWM (see TrayMenu), so the strip draws none.
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var item = e.Item;
        if (!item.Selected && !item.Pressed) return;
        // Graphics origin is the item's corner; inset from the strip's edges so the pill is symmetric.
        var rect = new Rectangle(ItemInset - item.Bounds.X, 1, item.Owner!.ClientSize.Width - ItemInset * 2, item.Height - 2);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedRect(rect, ItemRadius);
        using var brush = new SolidBrush(item.Pressed ? Palette.Pressed : Palette.Hover);
        e.Graphics.FillPath(brush, path);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Palette.Text : Palette.Disabled;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var box = e.ImageRectangle;
        var cx = box.Left + box.Width / 2f;
        var cy = box.Top + box.Height / 2f;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(Palette.Accent, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        e.Graphics.DrawLines(pen, [new PointF(cx - 4, cy), new PointF(cx - 1, cy + 3), new PointF(cx + 4, cy - 3)]);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        var y = e.Item.Height / 2;
        using var pen = new Pen(Palette.Separator);
        e.Graphics.DrawLine(pen, ItemInset + 4, y, e.Item.Width - ItemInset - 4, y);
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        var d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
