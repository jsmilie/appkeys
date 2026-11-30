using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>The floating ring look window: hosts Web/ringlook.html and edits the global ring look in profiles.json.</summary>
internal sealed class RingLookForm : Form
{
    private static readonly Color Background = Color.FromArgb(0x0B, 0x0D, 0x12);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string BoundsPath = Path.Combine(ConfigStore.Directory, "ringlook-window.json");
    private static RingLookForm? _open;

    /// <summary>Set by the tray app; plays a haptic pulse for the Try button.</summary>
    public static Action<int, int>? HapticRequested { get; set; }

    private readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Background };
    private readonly System.Windows.Forms.Timer _reload = new() { Interval = 250 };
    private FileSystemWatcher? _watcher;
    // The look this window last wrote, so the watcher ignores its own save and only reacts to outside edits.
    private string _lastWritten = "";

    public static void Open()
    {
        if (_open is { IsDisposed: false } form)
        {
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            AppStep.FocusWindow(form.Handle);
            form.Activate();
            return;
        }
        _open = new RingLookForm();
        _open.Show();
        AppStep.FocusWindow(_open.Handle);
    }

    private RingLookForm()
    {
        Text = "AppKeys Ring Look";
        Icon = AppIcon.Large();
        BackColor = Background;
        MinimumSize = new Size(300, 300);
        ApplySavedBounds();
        Controls.Add(_web);
        _reload.Tick += (_, _) => { _reload.Stop(); PostLook(); };
        Load += async (_, _) => await InitAsync();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = 1;
        int caption = Background.R | (Background.G << 8) | (Background.B << 16);
        DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        DwmSetWindowAttribute(Handle, 35, ref caption, sizeof(int));
        DwmSetWindowAttribute(Handle, 34, ref caption, sizeof(int));
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        var b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        try { File.WriteAllText(BoundsPath, JsonSerializer.Serialize(new[] { b.X, b.Y, b.Width, b.Height })); } catch (IOException) { }
        _watcher?.Dispose();
        _reload.Dispose();
        base.OnFormClosed(e);
    }

    private void ApplySavedBounds()
    {
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(440, 540);
        try
        {
            if (JsonSerializer.Deserialize<int[]>(File.ReadAllText(BoundsPath)) is not [var x, var y, var w, var h]) return;
            var saved = new Rectangle(x, y, Math.Max(w, MinimumSize.Width), Math.Max(h, MinimumSize.Height));
            if (!Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(saved))) return;
            StartPosition = FormStartPosition.Manual;
            Bounds = saved;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
    }

    private async Task InitAsync()
    {
        var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(ConfigStore.Directory, "webview"));
        await _web.EnsureCoreWebView2Async(env);
        var core = _web.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.SetVirtualHostNameToFolderMapping("appkeys.local", Path.Combine(AppContext.BaseDirectory, "Web"), CoreWebView2HostResourceAccessKind.Allow);
        core.WebMessageReceived += OnMessage;
        core.Navigate("https://appkeys.local/ringlook.html");
    }

    private void Watch()
    {
        if (_watcher is not null) return;
        Directory.CreateDirectory(ConfigStore.Directory);
        _watcher = new FileSystemWatcher(ConfigStore.Directory, "profiles.json") { EnableRaisingEvents = true };
        // FileSystemWatcher raises on a thread-pool thread, and one save fires several events.
        void Restart(object? s, FileSystemEventArgs e) { if (!IsDisposed && IsHandleCreated) BeginInvoke(() => { _reload.Stop(); _reload.Start(); }); }
        _watcher.Changed += Restart;
        _watcher.Created += Restart;
        _watcher.Renamed += (s, e) => Restart(s, e);
    }

    private void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            switch (doc.RootElement.GetProperty("type").GetString())
            {
                case "load":
                    Watch();
                    _lastWritten = "";
                    PostLook();
                    break;
                case "save":
                    var look = doc.RootElement.GetProperty("ring").Deserialize<RingConfig>(Json) ?? new RingConfig();
                    RingLookStore.Save(look);
                    _lastWritten = JsonSerializer.Serialize(RingLookStore.Read(Current(look)), Json);
                    break;
                case "haptic":
                    HapticRequested?.Invoke(
                        Math.Clamp(doc.RootElement.GetProperty("waveform").GetInt32(), -1, MacroTypes.MaxWaveform),
                        Math.Clamp(doc.RootElement.GetProperty("level").GetInt32(), 0, 100));
                    break;
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            CrashLog.Write($"ring look widget: {ex.Message}");
        }
    }

    // The cleaned look as it was stored, which is what the watcher will see on disk.
    private static RingConfig Current(RingConfig look)
    {
        var clean = new RingConfig();
        RingLookStore.Clean(look, clean);
        return clean;
    }

    private void PostLook()
    {
        if (_web.CoreWebView2 is null) return;
        var config = ConfigStore.Load(out var error);
        if (error is not null) return;
        var look = JsonSerializer.Serialize(RingLookStore.Read(config.Ring), Json);
        if (look == _lastWritten) return;
        _web.CoreWebView2.PostWebMessageAsJson($"{{\"type\":\"settings\",\"ring\":{look}}}");
        _lastWritten = look;
    }
}
