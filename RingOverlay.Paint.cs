using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace AppKeys;

internal sealed partial class RingOverlay
{
    private RingLook _look = RingLook.Get(null);

    private static Color Fade(Color c, float a) => Color.FromArgb((int)Math.Clamp(c.A * a, 0, 255), c);

    // Overshoots slightly so the nodes spring out past their spot before settling.
    private static float EaseOutBack(float t)
    {
        const float c1 = 1.4f, c3 = c1 + 1;
        var u = t - 1;
        return 1 + c3 * u * u * u + c1 * u * u;
    }

    private void Render()
    {
        if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
        using var bmp = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Draw(g, DeviceDpi / 96f);
        }
        LayeredWindow.Update(Handle, bmp, Location);
    }

    private void Draw(Graphics g, float s)
    {
        float e = EaseOutBack(_progress), alpha = Math.Clamp(_progress * 2f, 0, 1);
        var origin = CenterPoint;
        foreach (var n in _nodes)
        {
            var hot = n == _hover && _progress >= 1;
            var c = new PointF(origin.X + (n.Center.X - origin.X) * e, origin.Y + (n.Center.Y - origin.Y) * e);
            var r = n.Radius * Math.Max(e, 0.05f);
            DrawNode(g, s, n, c, r, hot, _open is not null && n != _open ? alpha * DimAlpha : alpha);
            DrawBadge(g, s, n, c, r, _open is not null ? alpha * DimAlpha : alpha);
        }
        if (_open is not null) DrawKids(g, s);
        DrawCenter(g, s);
        if (_hover is { Slot.Label.Length: > 0 } h && _progress >= 1) DrawLabel(g, s, h);
    }

    private void DrawNode(Graphics g, float s, Node n, PointF c, float r, bool hot, float alpha)
    {
        var rect = new RectangleF(c.X - r, c.Y - r, 2 * r, 2 * r);
        var look = _look;
        var top = hot ? look.HotTop : look.Top;
        var bottom = hot ? look.HotBottom : look.Bottom;
        using var fill = new LinearGradientBrush(rect, Fade(top, alpha), Fade(bottom, alpha), 135f);
        g.FillEllipse(fill, rect);
        if ((hot ? look.HotSheen : look.Sheen) is > 0 and var sheenAlpha)
        {
            using var sheen = new LinearGradientBrush(rect, Fade(Color.FromArgb(sheenAlpha, 255, 255, 255), alpha), Fade(Color.FromArgb(0, 255, 255, 255), alpha), 90f);
            g.FillEllipse(sheen, RectangleF.Inflate(rect, -r * 0.12f, -r * 0.12f).WithHeight(r * 0.9f));
        }
        var lit = hot || n.Focused;
        using var pen = new Pen(Fade(lit ? look.Accent : look.Edge, alpha), (lit ? 2.5f : 1.25f) * s);
        g.DrawEllipse(pen, rect);
        if (hot)
        {
            using var glow = new Pen(Color.FromArgb(90, look.Accent), 2f * s);
            g.DrawEllipse(glow, RectangleF.Inflate(rect, 3 * s, 3 * s));
        }
        var box = (float)IconSize * s * (r / n.Radius);
        var badge = RingWidgets.BadgeOf(n.Slot);
        if (badge is null)
        {
            RingIcons.Draw(g, new RectangleF(c.X - box / 2, c.Y - box / 2, box, box), n.Slot.ShownIcon(), n.Slot.Label, Fade(look.Ink, alpha));
            return;
        }
        // Icon above, percentage below, both inside the circle.
        var small = box * 0.62f;
        RingIcons.Draw(g, new RectangleF(c.X - small / 2, c.Y - r * 0.62f, small, small), n.Slot.ShownIcon(), n.Slot.Label, Fade(look.Ink, alpha));
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var font = new Font(Font.FontFamily, box * 0.38f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var ink = new SolidBrush(Fade(look.Ink, alpha));
        g.DrawString(badge, font, ink, new RectangleF(c.X - r, c.Y + r * 0.1f, 2 * r, r * 0.5f), format);
    }

    private void DrawLabel(Graphics g, float s, Node n)
    {
        using var format = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        var size = g.MeasureString(n.Slot.Label, Font, int.MaxValue, format);
        float w = size.Width + 16 * s, h = 22 * s;
        var r = new RectangleF(Math.Clamp(n.Center.X - w / 2, 0, Width - w), Math.Min(n.Center.Y + n.Radius + 4 * s, Height - h), w, h);
        using var path = Pill(r);
        using var back = new SolidBrush(_look.Label);
        using var line = new Pen(_look.Edge, s);
        g.FillPath(back, path);
        g.DrawPath(line, path);
        using var ink = new SolidBrush(_look.Ink);
        g.DrawString(n.Slot.Label, Font, ink, r, format);
    }

    private static GraphicsPath Pill(RectangleF r)
    {
        var path = new GraphicsPath();
        float d = r.Height;
        path.AddArc(r.X, r.Y, d, d, 90, 180);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 180);
        path.CloseFigure();
        return path;
    }

    private void DrawCenter(Graphics g, float s)
    {
        var c = CenterPoint;
        var r = CenterRadius;
        var rect = new RectangleF(c.X - r, c.Y - r, 2 * r, 2 * r);
        using var fill = new SolidBrush(_look.Center);
        using var pen = new Pen(_hoverCenter ? _look.Accent : _look.Edge, 1.5f * s);
        g.FillEllipse(fill, rect);
        g.DrawEllipse(pen, rect);
        using var cross = new Pen(_hoverCenter ? _look.Ink : _look.Muted, 1.6f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var k = r * 0.38f;
        g.DrawLine(cross, c.X - k, c.Y - k, c.X + k, c.Y + k);
        g.DrawLine(cross, c.X - k, c.Y + k, c.X + k, c.Y - k);
    }
}

internal static class RectangleFExtensions
{
    public static RectangleF WithHeight(this RectangleF r, float height) => new(r.X, r.Y, r.Width, height);
}
