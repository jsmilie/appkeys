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

    private readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Background };

    public EditorForm()
    {
        Text = "AppKeys";
        Icon = SystemIcons.Application;
        BackColor = Background;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1040, 700);
        MinimumSize = new Size(860, 540);
        Controls.Add(_web);
        Load += async (_, _) => await InitAsync();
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
        using var doc = JsonDocument.Parse(e.WebMessageAsJson);
        switch (doc.RootElement.GetProperty("type").GetString())
        {
            case "load":
                var config = ConfigStore.Load(out _);
                _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(
                    new { type = "config", config = ToDto(config), processes = RunningExes() }, Json));
                break;
            case "save":
                var dto = doc.RootElement.GetProperty("config").Deserialize<ConfigDto>(Json);
                if (dto is not null) ConfigStore.Save(FromDto(dto));
                break;
        }
    }

    private static ConfigDto ToDto(Config c) => new(
        [.. c.Global.Select(kv => new MappingDto(kv.Key, kv.Value))],
        [.. c.Profiles.Select(p => new ProfileDto(p.Name, p.Exe, [.. p.Map.Select(kv => new MappingDto(kv.Key, kv.Value))]))]);

    private static Config FromDto(ConfigDto d) => new()
    {
        Global = ToMap(d.Global),
        Profiles = [.. d.Profiles.Select(p => new Profile { Name = p.Name, Exe = p.Exe, Map = ToMap(p.Map) })],
    };

    private static Dictionary<string, string> ToMap(IEnumerable<MappingDto> rows)
    {
        var map = new Dictionary<string, string>();
        foreach (var row in rows)
            if (!string.IsNullOrWhiteSpace(row.From) && !string.IsNullOrWhiteSpace(row.To)) map[row.From] = row.To;
        return map;
    }

    private static List<string> RunningExes()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (p.MainWindowHandle != 0) names.Add(p.ProcessName.ToLowerInvariant() + ".exe");
                }
                catch (InvalidOperationException)
                {
                    // Process exited while enumerating.
                }
            }
        }
        return [.. names];
    }
}
