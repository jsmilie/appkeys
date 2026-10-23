using System.Drawing.Drawing2D;
using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>The tray context menu: items, branded look and the AppKeys tray icon.</summary>
internal sealed class TrayMenu
{
    private const int DwmCornerPreference = 33;
    private const int DwmBorderColor = 34;
    private const int DwmRound = 2;
    private static readonly Color LogoStart = Color.FromArgb(0x7C, 0x6C, 0xFF);
    private static readonly Color LogoEnd = Color.FromArgb(0x38, 0xBD, 0xF8);

    private readonly AppMenuRenderer _renderer = new();

    public ContextMenuStrip Strip { get; } = new();
    public ToolStripMenuItem EnabledItem { get; }
    public ToolStripMenuItem StartupItem { get; }

    public TrayMenu(Action toggleEnabled, Action edit, Action openFile, Action reload, Action toggleStartup, Action exit, bool startupOn)
    {
        EnabledItem = new ToolStripMenuItem("Enabled", null, (_, _) => toggleEnabled()) { Checked = true };
        StartupItem = new ToolStripMenuItem("Start with Windows", null, (_, _) => toggleStartup()) { Checked = startupOn };

        Strip.Items.Add(new ToolStripMenuItem($"AppKeys {AppVersion.Text}") { Enabled = false });
        Strip.Items.Add(new ToolStripSeparator());
        Strip.Items.Add(EnabledItem);
        Strip.Items.Add("Edit profiles", null, (_, _) => edit());
        Strip.Items.Add("Open profiles file", null, (_, _) => openFile());
        Strip.Items.Add("Reload profiles", null, (_, _) => reload());
        Strip.Items.Add(StartupItem);
        Strip.Items.Add(new ToolStripSeparator());
        Strip.Items.Add("Exit", null, (_, _) => exit());

        Strip.Renderer = _renderer;
        Strip.ShowImageMargin = false;
        Strip.ShowCheckMargin = true;
        Strip.Font = MenuFont();
        Strip.Padding = new Padding(0, 4, 0, 4);
        foreach (ToolStripItem item in Strip.Items)
            if (item is not ToolStripSeparator) item.Padding = new Padding(0, 6, 8, 6);

        Strip.Opening += (_, _) => ApplyPalette(MenuPalette.Current());
        Strip.Opened += (_, _) => RoundCorners();
    }

    private static Font MenuFont()
    {
        using var family = FontFamily.Families.Any(f => f.Name == "Segoe UI Variable Text") ? new FontFamily("Segoe UI Variable Text") : new FontFamily("Segoe UI");
        return new Font(family, 9.5f);
    }

    private void ApplyPalette(MenuPalette palette)
    {
        _renderer.Palette = palette;
        Strip.BackColor = palette.Background;
        Strip.ForeColor = palette.Text;
        Strip.Tag = palette;
    }

    // Windows 11 only; on older builds the calls fail and the menu keeps square corners.
    private void RoundCorners()
    {
        if (Strip.Tag is not MenuPalette palette) return;
        int round = DwmRound;
        int border = palette.Border.R | (palette.Border.G << 8) | (palette.Border.B << 16);
        DwmSetWindowAttribute(Strip.Handle, DwmCornerPreference, ref round, sizeof(int));
        DwmSetWindowAttribute(Strip.Handle, DwmBorderColor, ref border, sizeof(int));
    }

    /// <summary>The editor's gradient logo, drawn at the system's small icon size so it stays sharp at any DPI.</summary>
    public static Icon CreateIcon()
    {
        var size = SystemInformation.SmallIconSize.Width;
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(0.5f, 0.5f, size - 1, size - 1);
            var radius = size * 0.3f;
            using var path = new GraphicsPath();
            path.AddArc(rect.Left, rect.Top, radius * 2, radius * 2, 180, 90);
            path.AddArc(rect.Right - radius * 2, rect.Top, radius * 2, radius * 2, 270, 90);
            path.AddArc(rect.Right - radius * 2, rect.Bottom - radius * 2, radius * 2, radius * 2, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - radius * 2, radius * 2, radius * 2, 90, 90);
            path.CloseFigure();
            using var brush = new LinearGradientBrush(rect, LogoStart, LogoEnd, 45f);
            g.FillPath(brush, path);
        }
        var handle = bmp.GetHicon();
        try { return (Icon)Icon.FromHandle(handle).Clone(); }
        finally { DestroyIcon(handle); }
    }
}
