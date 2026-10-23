using Microsoft.Win32;

namespace AppKeys;

internal sealed class TrayApp : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "AppKeys";

    private readonly NotifyIcon _tray;
    private readonly InputEngine _engine = new();
    private readonly ForegroundWatcher _watcher = new();
    private readonly FileSystemWatcher _fileWatcher;
    private readonly System.Windows.Forms.Timer _reloadTimer = new() { Interval = 300 };
    private readonly ToolStripMenuItem _enabledItem;
    private readonly ToolStripMenuItem _startupItem;

    private Config _config = new();
    private string _currentExe = "";
    private EditorForm? _editor;
    private bool _editorActive;
    private bool _testMode;
    private int _testProfile = -1;

    public TrayApp()
    {
        _enabledItem = new ToolStripMenuItem("Enabled", null, (_, _) => ToggleEnabled()) { Checked = true };
        _startupItem = new ToolStripMenuItem("Start with Windows", null, (_, _) => ToggleStartup())
        {
            Checked = IsStartupEnabled(),
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add(_enabledItem);
        menu.Items.Add("Edit profiles", null, (_, _) => ShowEditor());
        menu.Items.Add("Open profiles file", null, (_, _) => OpenConfig());
        menu.Items.Add("Reload profiles", null, (_, _) => Reload());
        menu.Items.Add(_startupItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "AppKeys",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.DoubleClick += (_, _) => ShowEditor();

        Directory.CreateDirectory(ConfigStore.Directory);
        _fileWatcher = new FileSystemWatcher(ConfigStore.Directory, "profiles.json")
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
            EnableRaisingEvents = true,
        };
        // Editors fire several events per save; debounce on the UI thread.
        _reloadTimer.Tick += (_, _) =>
        {
            _reloadTimer.Stop();
            Reload();
        };
        _fileWatcher.Changed += (_, _) => RestartReloadTimer();
        _fileWatcher.Created += (_, _) => RestartReloadTimer();
        _fileWatcher.Renamed += (_, _) => RestartReloadTimer();

        _watcher.Changed += exe =>
        {
            _currentExe = exe;
            Apply();
        };

        Reload();
    }

    private void RestartReloadTimer()
    {
        // FileSystemWatcher raises on a thread-pool thread.
        if (_tray.ContextMenuStrip is { IsHandleCreated: true } ui && ui.InvokeRequired)
            ui.BeginInvoke(RestartReloadTimer);
        else
        {
            _reloadTimer.Stop();
            _reloadTimer.Start();
        }
    }

    private void Reload()
    {
        _config = ConfigStore.Load(out var error);
        if (error is not null)
            _tray.ShowBalloonTip(5000, "AppKeys", $"Could not read profiles.json: {error}", ToolTipIcon.Error);
        _watcher.Raise();
    }

    private void ShowEditor()
    {
        if (_editor is { IsDisposed: false })
        {
            if (_editor.WindowState == FormWindowState.Minimized) _editor.WindowState = FormWindowState.Normal;
            _editor.Activate();
            return;
        }

        _editor = new EditorForm();
        _editor.TestModeRequested += SetTestMode;
        // Remaps are suspended while the editor has focus so key capture sees raw input.
        _editor.Activated += (_, _) =>
        {
            _editorActive = true;
            Apply();
        };
        _editor.Deactivate += (_, _) =>
        {
            _editorActive = false;
            _watcher.Raise();
        };
        _editor.FormClosed += (_, _) =>
        {
            _editor = null;
            _editorActive = false;
            SetTestMode(false, -1);
            _watcher.Raise();
        };
        _editor.Show();
    }

    // While testing, remaps stay live in the editor and use Global plus the profile selected there.
    private void SetTestMode(bool on, int profile)
    {
        _testMode = on;
        _testProfile = profile;
        Apply();
    }

    private void Apply()
    {
        // Events are traced only while the editor has focus, so keystrokes typed in other apps are never logged.
        _engine.Trace = _testMode && _editorActive && _editor is not null ? _editor.AddTrace : null;

        if (_editorActive && !_testMode)
        {
            _engine.SetMap([]);
            _tray.Text = "AppKeys: editing";
            return;
        }

        var profile = _editorActive
            ? _config.Profiles.ElementAtOrDefault(_testProfile)
            : _config.Profiles.FirstOrDefault(p =>
                p.Exe.Any(e => string.Equals(e, _currentExe, StringComparison.OrdinalIgnoreCase)));

        var warnings = new List<string>();
        var map = new Dictionary<Trigger, Output>();
        KeyParser.Compile(_config.Global, _config.GlobalTypes, map, warnings);
        if (profile is not null) KeyParser.Compile(profile.Map, profile.Types, map, warnings);
        _engine.SetMap(map);

        var text = $"AppKeys: {profile?.Name ?? "Global"}";
        _tray.Text = text.Length > 63 ? text[..63] : text;

        if (warnings.Count > 0)
            _tray.ShowBalloonTip(5000, "AppKeys", string.Join("\n", warnings.Take(5)), ToolTipIcon.Warning);
    }

    private void ToggleEnabled()
    {
        _enabledItem.Checked = !_enabledItem.Checked;
        _engine.Enabled = _enabledItem.Checked;
    }

    private void ToggleStartup()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key is null) return;
        if (IsStartupEnabled())
            key.DeleteValue(RunValue, throwOnMissingValue: false);
        else
            key.SetValue(RunValue, $"\"{Environment.ProcessPath}\"");
        _startupItem.Checked = IsStartupEnabled();
    }

    private static bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunValue) is not null;
    }

    private static void OpenConfig()
    {
        ConfigStore.Load(out _);
        System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo(ConfigStore.Path_) { UseShellExecute = true });
    }

    protected override void ExitThreadCore()
    {
        _tray.Visible = false;
        _tray.Dispose();
        _fileWatcher.Dispose();
        _reloadTimer.Dispose();
        _watcher.Dispose();
        _engine.Dispose();
        base.ExitThreadCore();
    }
}
