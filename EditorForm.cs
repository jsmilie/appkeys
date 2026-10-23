using System.Diagnostics;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed class EditorForm : Form
{
    private static readonly Color Background = Color.FromArgb(0x0B, 0x0D, 0x12);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Arrays of pairs keep mapping order stable; JS objects reorder integer-like keys such as "1".
    private sealed record MappingDto(string From, string To);
    private sealed record ProfileDto(string Name, List<string> Exe, List<MappingDto> Map);
    private sealed record ConfigDto(List<MappingDto> Global, List<ProfileDto> Profiles);
    private sealed record ProcessDto(string Exe, string Display, string Label);

    private readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Background };

    // Trace events arrive inside the input hooks, so they are only buffered here and posted from a timer.
    private const int MaxBufferedTraces = 500;
    private readonly List<TraceDto> _traceBuffer = [];
    private readonly System.Windows.Forms.Timer _traceTimer = new() { Interval = 100 };
    private sealed record TraceDto(string Time, string Kind, string Key, bool Down, string Mods, string Result, string Output);

    /// <summary>Raised when the Test panel starts or stops. Profile is the selected profile index, or -1 for Global.</summary>
    public event Action<bool, int>? TestModeRequested;

    public EditorForm()
    {
        Text = "AppKeys";
        Icon = SystemIcons.Application;
        BackColor = Background;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1040, 700);
        MinimumSize = new Size(860, 540);
        Controls.Add(_web);
        _traceTimer.Tick += (_, _) => FlushTraces();
        _traceTimer.Start();
        Load += async (_, _) => await InitAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _traceTimer.Dispose();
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
                    Post(new { type = "config", config = ToDto(config), processes = RunningProcesses() });
                    break;
                case "browseExe":
                    using (var dialog = new OpenFileDialog { Filter = "Executable files (*.exe)|*.exe", Title = "Select an executable" })
                    {
                        var result = dialog.ShowDialog(this);
                        Post(new { type = "exeSelected", exe = result == DialogResult.OK ? NormalizeExe(dialog.FileName) : null });
                    }
                    break;
                case "listProcesses":
                    Post(new { type = "processes", processes = RunningProcesses() });
                    break;
                case "testMode":
                    var on = doc.RootElement.GetProperty("on").GetBoolean();
                    if (!on) _traceBuffer.Clear();
                    TestModeRequested?.Invoke(on, doc.RootElement.GetProperty("profile").GetInt32());
                    break;
                case "save":
                    var dto = doc.RootElement.GetProperty("config").Deserialize<ConfigDto>(Json);
                    if (dto is not null) ConfigStore.Save(FromDto(dto));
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

    private static ConfigDto ToDto(Config c) => new(
        [.. c.Global.Select(kv => new MappingDto(kv.Key, kv.Value))],
        [.. c.Profiles.Select(p => new ProfileDto(p.Name, NormalizeExes(p.Exe), [.. p.Map.Select(kv => new MappingDto(kv.Key, kv.Value))]))]);

    private static Config FromDto(ConfigDto d) => new()
    {
        Global = ToMap(d.Global),
        Profiles = [.. d.Profiles.Select(p => new Profile { Name = p.Name, Exe = NormalizeExes(p.Exe), Map = ToMap(p.Map) })],
    };

    private static List<string> NormalizeExes(IEnumerable<string>? values)
    {
        var result = new List<string>();
        foreach (var value in values ?? [])
        {
            var exe = NormalizeExe(value);
            if (exe is not null && !result.Contains(exe, StringComparer.OrdinalIgnoreCase))
                result.Add(exe);
        }
        return result;
    }

    private static string? NormalizeExe(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string name;
        try { name = System.IO.Path.GetFileName(value.Trim()); }
        catch (ArgumentException) { return null; }
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name += ".exe";
        return name.ToLowerInvariant();
    }

    private static Dictionary<string, string> ToMap(IEnumerable<MappingDto> rows)
    {
        var map = new Dictionary<string, string>();
        foreach (var row in rows)
            if (!string.IsNullOrWhiteSpace(row.From) && !string.IsNullOrWhiteSpace(row.To)) map[row.From] = row.To;
        return map;
    }

    private static List<ProcessDto> RunningProcesses()
    {
        var names = new SortedDictionary<string, ProcessDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (p.MainWindowHandle == 0 || !IsWindowVisible(p.MainWindowHandle)) continue;
                    var exe = NormalizeExe(p.ProcessName);
                    if (exe is null) continue;
                    var label = string.IsNullOrWhiteSpace(p.MainWindowTitle) ? p.ProcessName : p.MainWindowTitle.Trim();
                    if (!names.ContainsKey(exe)) names[exe] = new ProcessDto(exe, p.ProcessName + ".exe", label);
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        return [.. names.Values];
    }
}
