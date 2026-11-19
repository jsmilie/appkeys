using System.Reflection;

namespace AppKeys;

/// <summary>The AppKeys icon embedded from assets\AppKeys.ico, loaded at the size the caller needs so it stays sharp at any DPI.</summary>
internal static class AppIcon
{
    public static Icon Small() => Load(SystemInformation.SmallIconSize);

    public static Icon Large() => Load(SystemInformation.IconSize);

    /// <summary>The small icon with a green dot in the corner, drawn at runtime so it matches the system icon size.</summary>
    public static Icon SmallActive()
    {
        using var source = Small();
        using var bitmap = source.ToBitmap();
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var d = bitmap.Width * 0.5f;
            var dot = new RectangleF(bitmap.Width - d, bitmap.Height - d, d, d);
            using var ring = new SolidBrush(Color.FromArgb(0x12, 0x15, 0x1C));
            using var fill = new SolidBrush(Color.FromArgb(0x34, 0xD3, 0x99));
            g.FillEllipse(ring, dot);
            dot.Inflate(-d * 0.15f, -d * 0.15f);
            g.FillEllipse(fill, dot);
        }
        // The HICON stays alive for the app's lifetime; it is created once.
        return Icon.FromHandle(bitmap.GetHicon());
    }

    private static Icon Load(Size size)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AppKeys.ico")
            ?? throw new InvalidOperationException("AppKeys.ico is not embedded.");
        return new Icon(stream, size);
    }
}
