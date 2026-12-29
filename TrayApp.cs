using Microsoft.Win32;

namespace AppKeys;

internal sealed partial class TrayApp : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupArg = "--startup";
    private const string RunValue = "AppKeys";

    private readonly NotifyIcon _tray;
    private readonly MacroIndicator _indicator;
    private readonly TodoHost _todo;
    private readonly InputEngine _engine = new();
    private readonly MxMaster _ring;
    private readonly BatteryMonitor _battery;
    private readonly ForegroundWatcher _watcher = new();
    private readonly FileSystemWatcher _fileWatcher;
    private readonly System.Windows.Forms.Timer _reloadTimer = new() { Interval = 300 };
    private SynchronizationContext? _ui;
    private readonly TrayMenu _menu;
    private ToolStripMenuItem _enabledItem => _menu.EnabledItem;
    private ToolStripMenuItem _startupItem => _menu.StartupItem;

    private Config _config = new();
    private string _engineFingerprint = "";
    // Compiled maps per profile (the _maps instance itself keys Global); cleared whenever _config is replaced.
    private readonly Dictionary<(object, int), Dictionary<Trigger, Output>> _maps = [];
    private string _currentExe = "";
    private EditorForm? _editor;
    private bool _editorActive;
    private bool _editorObservedExternalApp;
    private bool _testMode;
    private int _testProfile = -1;
    private string _testExe = "";

    public TrayApp()
    {
        _ring = new MxMaster((vk, down) => _engine.HandleVirtual(vk, down));
        RingLookForm.HapticRequested = (waveform, level) => _ring.Haptic(waveform, level);
        _menu = new TrayMenu(ToggleEnabled, ShowEditor, OpenConfig, Reload, ToggleStartup, ExitThread, IsStartupEnabled());

        _tray = new NotifyIcon
        {
            Text = "AppKeys",
            ContextMenuStrip = _menu.Strip,
            Visible = true,
        };
        _indicator = new MacroIndicator(_tray, () => _config.ShowMacroOverlay);
        _tray.DoubleClick += (_, _) => ShowEditor();
        _todo = new TodoHost(_tray);
        _battery = new BatteryMonitor(_tray);

        _ui = SynchronizationContext.Current;
        Layers.Changed += OnLayerChanged;
        AppStep.Failed = message => _ui?.Post(_ => _tray.ShowBalloonTip(5000, "AppKeys", message, ToolTipIcon.Error), null);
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
            if (!_editorActive && !_testMode && !string.IsNullOrWhiteSpace(exe))
            {
                _editorObservedExternalApp = true;
                PostForegroundStatus(active: true);
            }
        };

        Reload();
    }

    private void RestartReloadTimer()
    {
        // FileSystemWatcher raises on a thread-pool thread. The tray menu's handle only exists after the menu was first opened, so it can't be the marshal target.
        if (_ui is not null && SynchronizationContext.Current != _ui)
            _ui.Post(_ => RestartReloadTimer(), null);
        else
        {
            _reloadTimer.Stop();
            _reloadTimer.Start();
        }
    }

    private void Reload()
    {
        var config = ConfigStore.Load(out var error);
        if (error is not null)
        {
            _tray.ShowBalloonTip(5000, "AppKeys", $"Could not read profiles.json: {error}", ToolTipIcon.Error);
            return;
        }
        var fingerprint = ConfigStamp.EngineFingerprint(config);
        _config = config;
        _todo.PathChanged(config.TodoPath);
        _maps.Clear();
        _ring.Enabled = config.ActionsRing;
        _ring.ThumbSensitivity = config.ThumbSensitivity;
        _engine.DoubleTapWindow = config.DoubleTapWindow;
        if (fingerprint == _engineFingerprint) return;
        _engineFingerprint = fingerprint;
        _watcher.Raise();
    }

    internal void ShowTodo() => _todo.Show();

    internal void ShowEditor()
    {
        if (_editor is { IsDisposed: false })
        {
            if (_editor.WindowState == FormWindowState.Minimized) _editor.WindowState = FormWindowState.Normal;
            // Activate alone is ignored when the last input went to another app (a ring click); FocusWindow gets the foreground right first.
            AppStep.FocusWindow(_editor.Handle);
            _editor.Activate();
            return;
        }

        _editor = new EditorForm();
        _editor.ConfigSaved += config =>
        {
            _reloadTimer.Stop();
            _config = config;
            _todo.PathChanged(config.TodoPath);
            _maps.Clear();
            _ring.Enabled = config.ActionsRing;
            _ring.ThumbSensitivity = config.ThumbSensitivity;
            _engine.DoubleTapWindow = config.DoubleTapWindow;
            _engineFingerprint = ConfigStamp.EngineFingerprint(config);
            Apply();
        };
        _editor.TestModeRequested += SetTestMode;
        _editor.HapticRequested += (waveform, level) => _ring.Haptic(waveform, level);
        _editor.KeyCaptureRequested += on =>
        {
            if (!on)
            {
                _engine.MediaCapture = null;
                _engine.WinCapture = null;
            }
            else
            {
                _engine.MediaCapture = name => _editor?.PostMediaKey(name);
                _engine.WinCapture = (vk, down) => _editor?.PostWinKey(vk, down);
            }
        };
        // Remaps are suspended while the editor has focus so key capture sees raw input.
        _editor.Activated += (_, _) =>
        {
            _editorActive = true;
            Apply();
            if (_editorObservedExternalApp && !_testMode)
                PostForegroundStatus(active: false);
        };
        _editor.Deactivate += (_, _) =>
        {
            _editorActive = false;
            _engine.MediaCapture = null;
            _engine.WinCapture = null;
            _watcher.Raise();
        };
        _editor.FormClosed += (_, _) =>
        {
            _editor = null;
            _editorActive = false;
            _editorObservedExternalApp = false;
            _engine.MediaCapture = null;
            _engine.WinCapture = null;
            SetTestMode(false, -1, "");
            _watcher.Raise();
        };
        _editor.Show();
        AppStep.FocusWindow(_editor.Handle);
    }

    // While testing, remaps stay live in the editor and use Global plus the simulated app picked on the Test page.
    private void SetTestMode(bool on, int profile, string exe)
    {
        _testMode = on;
        _testProfile = profile;
        _testExe = exe;
        Apply();
    }

    private Profile? MatchProfile(string exe) =>
        _config.Profiles.FirstOrDefault(p => p.Exe.Any(e => string.Equals(e, exe, StringComparison.OrdinalIgnoreCase)));

    private void PostForegroundStatus(bool active)
    {
        var profile = MatchProfile(_currentExe);
        var profileName = profile is null ? "Global"
            : string.IsNullOrWhiteSpace(profile.Name) ? "Untitled"
            : profile.Name;
        _editor?.PostForegroundStatus(_currentExe, profileName, active);
    }

    // swap: a layer change. Keeps held triggers and running macros, since the macro that switched the layer is still running.
    private void Apply(bool swap = false)
    {
        // Events are traced only while the editor has focus, so keystrokes typed in other apps are never logged.
        _engine.Trace = _testMode && _editorActive && _editor is not null ? _editor.AddTrace : null;

        if (_editorActive && !_testMode)
        {
            if (swap) return;
            _engine.SetMap([]);
            _indicator.BaseText = "AppKeys: editing";
            return;
        }

        var profile = !_editorActive ? MatchProfile(_currentExe)
            : _testProfile >= 0 ? _config.Profiles.ElementAtOrDefault(_testProfile)
            : MatchProfile(_testExe);

        var layer = Layers.Active;
        var cacheKey = ((object?)profile ?? _maps, layer);
        if (!_maps.TryGetValue(cacheKey, out var map))
        {
            var warnings = new List<string>();
            map = new Dictionary<Trigger, Output>();
            // Layer 2 replaces layer 1 entirely: unmapped keys pass through, they do not fall back to layer 1.
            KeyParser.Compile(layer == Layers.Second ? _config.GlobalLayer2 : _config.GlobalMacros, map, warnings);
            if (profile is not null) KeyParser.Compile(layer == Layers.Second ? profile.Layer2 : profile.Macros, map, warnings);
            ChainResolver.Resolve(map);
            _maps[cacheKey] = map;
            if (warnings.Count > 0)
                _tray.ShowBalloonTip(5000, "AppKeys", string.Join("\n", warnings.Take(5)), ToolTipIcon.Warning);
        }
        if (swap) _engine.SwapMap(map); else _engine.SetMap(map);
        RingHost.View = RingView.Resolve(_config.Ring, profile);

        _indicator.BaseText = $"AppKeys: {profile?.Name ?? "Global"}{(layer == Layers.Second ? " / Layer 2" : "")}";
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
            key.SetValue(RunValue, $"\"{Environment.ProcessPath}\" {StartupArg}");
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
        _indicator.Dispose();
        _todo.Dispose();
        _battery.Dispose();
        _tray.Dispose();
        _fileWatcher.Dispose();
        _reloadTimer.Dispose();
        _watcher.Dispose();
        _ring.Dispose();
        _engine.Dispose();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        _engine.Dispose();
        base.Dispose(disposing);
    }
}
