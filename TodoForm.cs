using System.Diagnostics;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>The floating todo notepad: a movable, resizable window that hosts Web/todo.html and edits the todo file.</summary>
internal sealed class TodoForm : Form
{
    private static readonly Color Background = Color.FromArgb(0x0B, 0x0D, 0x12);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string BoundsPath = Path.Combine(ConfigStore.Directory, "todo-window.json");

    private readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Background };
    private readonly System.Windows.Forms.Timer _reload = new() { Interval = 250 };
    private FileSystemWatcher? _watcher;
    // Text of the last write made here, so the watcher can ignore it and only react to outside edits.
    private string _lastWritten = "";

    public TodoForm()
    {
        Text = "AppKeys Todo";
        Icon = AppIcon.Large();
        BackColor = Background;
        MinimumSize = new Size(300, 280);
        ApplySavedBounds();
        Controls.Add(_web);
        _reload.Tick += (_, _) => { _reload.Stop(); PostItems(); };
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
        ClientSize = new Size(380, 480);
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

    /// <summary>Points the file watcher at the current todo path (it changes in Settings) and refreshes the page.</summary>
    public void Rewatch()
    {
        _watcher?.Dispose();
        _watcher = null;
        var path = TodoStore.FilePath;
        var dir = Path.GetDirectoryName(path);
        if (dir is not null)
        {
            Directory.CreateDirectory(dir);
            _watcher = new FileSystemWatcher(dir, Path.GetFileName(path)) { EnableRaisingEvents = true };
            _watcher.Changed += (_, _) => Restart();
            _watcher.Created += (_, _) => Restart();
            _watcher.Renamed += (_, _) => Restart();
        }
        _lastWritten = "";
        PostItems();
    }

    // FileSystemWatcher raises on a thread-pool thread, and editors fire several events per save.
    private void Restart()
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() => { _reload.Stop(); _reload.Start(); });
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
        core.Navigate("https://appkeys.local/todo.html");
    }

    private void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            switch (doc.RootElement.GetProperty("type").GetString())
            {
                case "load":
                    Rewatch();
                    break;
                case "save":
                    var items = doc.RootElement.GetProperty("items").Deserialize<List<TodoItem>>(Json) ?? [];
                    _lastWritten = TodoStore.Save(TodoStore.Clean(items));
                    break;
                case "openFile":
                    OpenFile();
                    break;
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Post(new { type = "error", message = $"Todo file: {ex.Message}" });
        }
    }

    private void PostItems()
    {
        if (_web.CoreWebView2 is null) return;
        try
        {
            var text = TodoStore.ReadText();
            if (text.Length > 0 && text == _lastWritten) return;
            Post(new { type = "todo", items = TodoStore.Parse(text), path = TodoStore.FilePath });
        }
        catch (IOException ex) { Post(new { type = "error", message = $"Todo file: {ex.Message}" }); }
    }

    private static void OpenFile()
    {
        var path = TodoStore.FilePath;
        if (!File.Exists(path)) TodoStore.Save([]);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private void Post(object message) => _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message, Json));
}
