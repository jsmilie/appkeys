using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>The tray context menu: items and branded look.</summary>
internal sealed class TrayMenu
{
    private const int DwmCornerPreference = 33;
    private const int DwmBorderColor = 34;
    private const int DwmRound = 2;

    private readonly AppMenuRenderer _renderer = new();
    private readonly ToolStripMenuItem _layerItem;

    public ContextMenuStrip Strip { get; } = new();
    public ToolStripMenuItem EnabledItem { get; }
    public ToolStripMenuItem StartupItem { get; }

    public TrayMenu(Action toggleEnabled, Action edit, Action openFile, Action reload, Action toggleStartup, Action exit, bool startupOn)
    {
        EnabledItem = new ToolStripMenuItem("Enabled", null, (_, _) => toggleEnabled()) { Checked = true };
        StartupItem = new ToolStripMenuItem("Start with Windows", null, (_, _) => toggleStartup()) { Checked = startupOn };
        _layerItem = new ToolStripMenuItem("Layer");
        foreach (var n in new[] { Layers.Base, Layers.Second })
            _layerItem.DropDownItems.Add(new ToolStripMenuItem($"Layer {n}", null, (_, _) => Layers.Set(n)));

        Strip.Items.Add(new ToolStripMenuItem($"AppKeys {AppVersion.Text}") { Enabled = false });
        Strip.Items.Add(new ToolStripSeparator());
        Strip.Items.Add(EnabledItem);
        Strip.Items.Add(_layerItem);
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
        foreach (ToolStripItem item in _layerItem.DropDownItems) item.Padding = new Padding(0, 6, 8, 6);
        var drop = _layerItem.DropDown;
        drop.Renderer = _renderer;
        drop.Font = Strip.Font;
        drop.Padding = Strip.Padding;
        if (drop is ToolStripDropDownMenu menu) { menu.ShowImageMargin = false; menu.ShowCheckMargin = true; }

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
        _layerItem.DropDown.BackColor = palette.Background;
        _layerItem.DropDown.ForeColor = palette.Text;
        _layerItem.ForeColor = palette.Text;
        for (var i = 0; i < _layerItem.DropDownItems.Count; i++)
            ((ToolStripMenuItem)_layerItem.DropDownItems[i]).Checked = Layers.Active == i + 1;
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
}
