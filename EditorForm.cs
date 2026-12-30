using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed partial class EditorForm : Form
{
    private static readonly Color Background = Color.FromArgb(0x0B, 0x0D, 0x12);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Background };

    // Native placeholder shown while WebView2 starts; hidden once the page has loaded.
    private readonly Label _loading = new()
    {
        Dock = DockStyle.Fill,
        Text = "Loading…",
        TextAlign = ContentAlignment.MiddleCenter,
        ForeColor = Color.FromArgb(0x9A, 0xA3, 0xB2),
        BackColor = Background,
        Font = new Font("Segoe UI", 12f),
    };

    // Trace events arrive inside the input hooks, so they are only buffered here and posted from a timer.
    private const int MaxBufferedTraces = 500;
    private readonly List<TraceDto> _traceBuffer = [];
    private readonly System.Windows.Forms.Timer _traceTimer = new() { Interval = 100 };
    private sealed record TraceDto(string Time, string Kind, string Key, bool Down, string Mods, string Result, string Output);

    /// <summary>Raised when the Test page starts or stops. Profile is a profile index, or -1 to match by the simulated exe (no match means Global).</summary>
    public event Action<bool, int, string>? TestModeRequested;

    /// <summary>Raised when the editor starts or stops capturing a key.</summary>
    public event Action<bool>? KeyCaptureRequested;

    /// <summary>Raised after an editor config has been stamped and written to disk.</summary>
    public event Action<Config>? ConfigSaved;

    public void PostMediaKey(string name) => Post(new { type = "mediaKey", name });

    public void PostLayer() => Post(new { type = "layer", layer = Layers.Active });

    public void PostWinKey(int vk, bool down) => Post(new { type = "winKey", code = vk == 0x5B ? "MetaLeft" : "MetaRight", down });

    public void PostForegroundStatus(string exe, string profile, bool active)
    {
        if (_web.CoreWebView2 is null) return;
        Post(new { type = "foregroundStatus", exe, profile, active });
    }

    public EditorForm()
    {
        Text = "AppKeys";
        Icon = AppIcon.Large();
        BackColor = Background;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1500, 900);
        MinimumSize = new Size(860, 540);
        Controls.Add(_web);
        Controls.Add(_loading);
        _loading.BringToFront();
        _traceTimer.Tick += (_, _) => FlushTraces();
        _traceTimer.Start();
        StartBattery();
        StartPad();
        StartGMouse();
        Load += async (_, _) => await InitAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _probe?.Dispose();
            StopBattery();
            StopPad();
            StopGMouse();
            _traceTimer.Dispose();
        }
        base.Dispose(disposing);
    }

    public void AddTrace(InputTrace trace)
    {
        if (_traceBuffer.Count >= MaxBufferedTraces) return;
        _traceBuffer.Add(new TraceDto(DateTime.Now.ToString("HH:mm:ss.fff"), trace.Kind, trace.Key, trace.Down, trace.Mods, trace.Result, trace.Output));
    }

    private void FlushTraces()
    {
        if (_traceBuffer.Count == 0 || _web.CoreWebView2 is null) return;
        var batch = _traceBuffer.ToArray();
        _traceBuffer.Clear();
        Post(new { type = "trace", events = batch });
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Dark title bar, plus caption and border colors that match the page (Windows 11 only; ignored elsewhere).
        int dark = 1;
        int caption = Background.R | (Background.G << 8) | (Background.B << 16);
        DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        DwmSetWindowAttribute(Handle, 35, ref caption, sizeof(int));
        DwmSetWindowAttribute(Handle, 34, ref caption, sizeof(int));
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
        core.SetVirtualHostNameToFolderMapping(
            "appkeys.local", Path.Combine(AppContext.BaseDirectory, "Web"), CoreWebView2HostResourceAccessKind.Allow);
        core.WebMessageReceived += OnMessage;
        // Paste in the actions editor reads the clipboard; allow it for the editor page so no prompt appears.
        core.PermissionRequested += (_, e) =>
        {
            if (e.PermissionKind == CoreWebView2PermissionKind.ClipboardRead && e.Uri.StartsWith("https://appkeys.local/"))
                e.State = CoreWebView2PermissionState.Allow;
        };
        core.NavigationCompleted += (_, _) => _loading.Visible = false;
        core.Navigate("https://appkeys.local/index.html");
    }

    private void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            switch (doc.RootElement.GetProperty("type").GetString())
            {
                case "load":
                    var config = ConfigStore.Load(out _);
                    Post(new { type = "config", config = ConfigMapper.ToDto(config), processes = ExeCatalog.RunningProcesses(), version = AppVersion.Text, todoDefault = TodoStore.DefaultPath, layer = Layers.Active });
                                        PostBattery(BatteryMonitor.Mice);
                    PostPad(PadScreen.Status);
                    PostPadLayout();
                    PostGMouse(GMouse.Status);
                                        BatteryMonitor.Current?.Refresh();
                    break;
                case "browseExe":
                    using (var dialog = new OpenFileDialog { Filter = "Executable files (*.exe)|*.exe", Title = "Select an executable" })
                    {
                        var result = dialog.ShowDialog(this);
                        var picked = result == DialogResult.OK;
                        Post(new { type = "exeSelected", exe = picked ? ExeCatalog.NormalizeExe(dialog.FileName) : null, path = picked ? dialog.FileName : null });
                    }
                    break;
                case "browseApp":
                    using (var dialog = new OpenFileDialog { Filter = "Programs (*.exe)|*.exe|All files (*.*)|*.*", Title = "Select an app" })
                    {
                        var path = dialog.ShowDialog(this) == DialogResult.OK ? ExchangeFormat.Tokenize(dialog.FileName) : null;
                        Post(new { type = "appSelected", path });
                    }
                    break;
                case "browseTodo":
                    using (var dialog = new OpenFileDialog { Filter = "Markdown (*.md)|*.md|All files (*.*)|*.*", Title = "Choose the todo file", CheckFileExists = false, FileName = Path.GetFileName(TodoStore.FilePath), InitialDirectory = Path.GetDirectoryName(TodoStore.FilePath) })
                    {
                        var path = dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
                        Post(new { type = "todoSelected", path });
                    }
                    break;
                case "getIcons":
                    var paths = doc.RootElement.GetProperty("paths").EnumerateArray().Select(x => x.GetString()).OfType<string>();
                    Post(new { type = "icons", icons = paths.Distinct().ToDictionary(p => p, p => IconCache.GetDataUrl(p == RingIcons.AppIcon ? Environment.ProcessPath ?? p : p)) });
                    break;
                case "listProcesses":
                    Post(new { type = "processes",                     processes = ExeCatalog.RunningProcesses() });
                    break;
                case "testMode":
                    var on = doc.RootElement.GetProperty("on").GetBoolean();
                    if (!on) _traceBuffer.Clear();
                    var testExe = doc.RootElement.TryGetProperty("exe", out var exeProp) ? exeProp.GetString() : null;
                    TestModeRequested?.Invoke(on, doc.RootElement.GetProperty("profile").GetInt32(), testExe ?? "");
                    break;
                case "setLayer":
                    Layers.Set(doc.RootElement.GetProperty("layer").GetInt32());
                    break;
                case "captureKeys":
                    KeyCaptureRequested?.Invoke(doc.RootElement.GetProperty("on").GetBoolean());
                    break;
                case "haptic":
                    HandleHaptic(doc.RootElement);
                    break;
                case "probe":
                    SetProbe(doc.RootElement.GetProperty("on").GetBoolean());
                    break;
                case "save":
                    var dto = doc.RootElement.GetProperty("config").Deserialize<ConfigDto>(Json);
                    if (dto is not null)
                    {
                        var revision = doc.RootElement.GetProperty("revision").GetInt32();
                        var incoming = ConfigMapper.FromDto(dto);
                        ConfigStore.SaveFromEditor(incoming);
                        ConfigSaved?.Invoke(incoming);
                        var stamps = incoming.Profiles.Select(p => new { p.Id, p.Modified });
                        Post(new { type = "stamps", revision, globalModified = incoming.GlobalModified, profiles = stamps });
                    }
                    break;
                case "pad":
                    HandlePad(doc.RootElement);
                    break;
                case "padDemo":
                    HandlePadDemo(doc.RootElement);
                    break;
                case "exportDevice":
                    ExportDevice(doc.RootElement.GetProperty("device"));
                    break;
                case "importDevice":
                    ImportDevice();
                    break;
                case "exportProfiles":
                    ExportProfiles(doc.RootElement.GetProperty("scope").GetString() ?? "all");
                    break;
                case "importProfiles":
                    StartImport();
                    break;
                case "applyImport":
                    ApplyImport(doc.RootElement.GetProperty("keys").EnumerateArray().Select(x => x.GetString()).OfType<string>());
                    break;
                case "cancelImport":
                    _pendingImport = null;
                    break;
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            Post(new { type = "error", message = $"Editor request failed: {ex.Message}" });
        }
    }

    private void Post(object message) =>
        _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message, Json));
}
