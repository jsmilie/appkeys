using System.Text.Json;

namespace AppKeys;

// Runs the simulated pad screen while the page shows it, and sends its images.
internal sealed partial class EditorForm
{
    private const int DemoMinMs = 15, DemoMaxMs = 1000, DemoVolume = 40;

    private readonly System.Windows.Forms.Timer _demoTimer = new();
    private PadDemo? _demo;

    private void HandlePadDemo(JsonElement message)
    {
        if (!message.GetProperty("on").GetBoolean())
        {
            StopPadDemo();
            return;
        }
        if (message.GetProperty("config").Deserialize<PadConfig>(Json) is not { } config) return;
        if (_demo is null)
        {
            _demo = new PadDemo();
            _demoTimer.Tick += OnDemoTick;
        }
        _demo.Layout = PadScreen.Layout.State.Layout ?? PadLayout.Ladispad;
        _demo.Configure(config);
        if (message.TryGetProperty("play", out var play) && play.GetString() is { } what)
            _demo.Play(what, PadScreen.View, what == PadDemo.Volume ? SystemVolume.Read()?.Percent ?? DemoVolume : 0, Environment.TickCount64);
        PostPadDemo();
    }

    private void OnDemoTick(object? sender, EventArgs e) => PostPadDemo();

    private void PostPadDemo()
    {
        if (_demo is null || _web.CoreWebView2 is null || IsDisposed) return;
        var next = DemoMaxMs;
        if (WindowState != FormWindowState.Minimized)
        {
            _demo.Layout = PadScreen.Layout.State.Layout ?? PadLayout.Ladispad;
            var frame = _demo.Frame(PadScreen.View, BatteryMonitor.Mice.FirstOrDefault(), DateTime.Now, Environment.TickCount64);
            // Sent even when nothing changed: the page answers with a stop once it no longer shows the screen.
            Post(new { type = "padFrame", image = frame.On ? frame.Image : new byte[frame.Image.Length] });
            next = Math.Clamp(frame.NextMs, DemoMinMs, DemoMaxMs);
        }
        _demoTimer.Interval = next;
        _demoTimer.Start();
    }

    private void StopPadDemo()
    {
        _demoTimer.Stop();
        _demoTimer.Tick -= OnDemoTick;
        _demo = null;
    }
}