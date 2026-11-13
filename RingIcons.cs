using System.Drawing.Text;

namespace AppKeys;

/// <summary>Draws slot icons: Lucide glyphs from the bundled font (icon is a Lucide name) or an exe's own icon (icon is "exe:" plus a path).</summary>
internal static class RingIcons
{
    public const string ExePrefix = "exe:";
    /// <summary>Icon name for AppKeys' own exe icon; the editor sends the same name in getIcons.</summary>
    public const string AppIcon = "app";
    private static readonly string FontDir = Path.Combine(AppContext.BaseDirectory, "Web", "fonts");
    private static PrivateFontCollection? _fonts;
    private static Dictionary<string, int>? _codes;
    private static readonly Dictionary<string, Bitmap?> ExeBitmaps = [];

    private static FontFamily? Family
    {
        get
        {
            if (_fonts is not null) return _fonts.Families.FirstOrDefault();
            _fonts = new PrivateFontCollection();
            try { _fonts.AddFontFile(Path.Combine(FontDir, "lucide.ttf")); }
            catch (Exception ex) when (ex is IOException or FileNotFoundException or ArgumentException) { }
            return _fonts.Families.FirstOrDefault();
        }
    }

    private static string? Glyph(string name)
    {
        if (_codes is null)
        {
            try { _codes = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(Path.Combine(FontDir, "lucide.json"))) ?? []; }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException) { _codes = []; }
        }
        return _codes.TryGetValue(name, out var code) ? ((char)code).ToString() : null;
    }

    /// <summary>Draws the icon centered in a square. Falls back to the first letter of the label.</summary>
    public static void Draw(Graphics g, RectangleF box, string icon, string label, Color ink)
    {
        if (icon == AppIcon && Environment.ProcessPath is { } self) icon = ExePrefix + self;
        if (icon.StartsWith(ExePrefix, StringComparison.Ordinal) && ExeBitmap(icon[ExePrefix.Length..]) is { } bmp)
        {
            using var attrs = new System.Drawing.Imaging.ImageAttributes();
            attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = ink.A / 255f });
            g.DrawImage(bmp, Rectangle.Round(box), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, attrs);
            return;
        }
        var glyph = Glyph(icon);
        var family = Family;
        using var brush = new SolidBrush(ink);
        // Default clipping cuts the glyph, whose line box is taller than the square it is centered in.
        using var format = new StringFormat(StringFormatFlags.NoClip | StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        if (glyph is not null && family is not null)
        {
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            // Center on the glyph's ink bounds; the font's line box has uneven ascent and descent padding.
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            path.AddString(glyph, family, (int)FontStyle.Regular, box.Height, PointF.Empty, StringFormat.GenericTypographic);
            var b = path.GetBounds();
            using var move = new System.Drawing.Drawing2D.Matrix();
            move.Translate(box.X + (box.Width - b.Width) / 2 - b.X, box.Y + (box.Height - b.Height) / 2 - b.Y);
            path.Transform(move);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.FillPath(brush, path);
            return;
        }
        using var plain = new Font("Segoe UI", box.Height * 0.7f, FontStyle.Bold, GraphicsUnit.Pixel);
        g.DrawString(label.Length > 0 ? label[..1].ToUpperInvariant() : "?", plain, brush, box, format);
    }

    private static Bitmap? ExeBitmap(string path)
    {
        if (ExeBitmaps.TryGetValue(path, out var cached)) return cached;
        Bitmap? bmp = null;
        try
        {
            var expanded = Environment.ExpandEnvironmentVariables(path);
            if (File.Exists(expanded))
            {
                using var icon = Icon.ExtractAssociatedIcon(expanded);
                bmp = icon?.ToBitmap();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception) { }
        ExeBitmaps[path] = bmp;
        return bmp;
    }
}
