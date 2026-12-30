using System.Diagnostics;

namespace AppKeys;

/// <summary>State is "off", "missing", "ghub" (paused while G HUB runs) or "connected". Name is the model of the connected device profile.</summary>
internal sealed record GMouseStatus(string State, string Name = "");

/// <summary>
/// Takes over the buttons and speed of the first connected mouse that has a device profile while AppKeys runs. Host mode (OnboardProfiles 0x8100)
/// turns the stored profile off, the button feature (0x8110) silences the buttons in the profile and reports them instead. Nothing is written to the mouse's memory.
/// </summary>
internal sealed class GMouse : IDisposable
{
    public const int ButtonSlots = 16;
    private const ushort OnboardProfiles = 0x8100, ButtonReports = 0x8110, AdjustableDpi = 0x2201, WirelessStatus = 0x1D4B;
    private const byte OnboardMode = 1, HostMode = 2, ReceiverLinkEvent = 0x41;
    private const int CheckMs = 10_000, RescanMs = 5000;

    private readonly SynchronizationContext _ui = UiThread.Context();
    private readonly Action<int, bool> _changed;
    private readonly HashSet<int> _down = [];
    private CancellationTokenSource? _cts;
    private Task? _run;
    private IReadOnlyList<DeviceProfile> _devices = [];
    private string _wanted = "";
    private volatile Link? _link;
    private volatile TaskCompletionSource _wake = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private sealed record Link(HidppChannel Channel, DeviceProfile Profile, bool Receiver, byte Device, byte Onboard, byte Buttons, byte Dpi, byte Wireless)
    {
        // 0 silences a button's normal output; any other value is the button it acts as.
        public byte[] Silenced { get; } = [.. Enumerable.Range(1, ButtonSlots).Select(n => (byte)(Profile.Buttons!.Any(b => b.Number == n) ? 0 : n))];
        public (int Bit, int Vk)[] Triggers { get; } = [.. Profile.Buttons!.Select(b => (b.Number - 1, KeyParser.TryKey(b.Trigger, out var vk) ? vk : 0))];

        public async Task<byte[]?> Ask(byte feature, int function, params byte[] args) =>
            await Channel.Request(Device, feature, function, args).ConfigureAwait(false)
            ?? await Channel.Request(Device, feature, function, args).ConfigureAwait(false);
    }

    /// <param name="changed">Called on the creating (UI) thread with a trigger code and true for press, false for release.</param>
    public GMouse(Action<int, bool> changed)
    {
        _changed = changed;
        MouseDpi.Changed += SendDpi;
    }

    public static GMouseStatus Status { get; private set; } = new("off");
    /// <summary>Raised on the UI thread.</summary>
    public static event Action<GMouseStatus>? StatusChanged;

    /// <summary>The device profiles to look for; none turns the service off. What a button does is not decided here, so only other buttons need a restart.</summary>
    public void Use(IReadOnlyList<DeviceProfile> devices)
    {
        var wanted = string.Join("|", devices.Select(d => $"{d.Model}:{string.Join(",", d.Buttons!.Select(b => $"{b.Number}={b.Trigger}"))}"));
        if (wanted == _wanted) return;
        if (_cts is not null) Stop();
        (_wanted, _devices) = (wanted, devices);
        if (devices.Count > 0) Start();
    }

    private void Start()
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        var devices = _devices;
        _run = Task.Run(() => Run(devices, token));
    }

    private void Stop()
    {
        _cts?.Cancel();
        // The session hands the buttons back on its way out; wait so exit never leaves them silent.
        try { _run?.Wait(3000); } catch (AggregateException) { }
        _cts?.Dispose();
        _cts = null;
        _run = null;
        Report("off");
    }

    public void Dispose()
    {
        MouseDpi.Changed -= SendDpi;
        Stop();
    }

    private async Task Run(IReadOnlyList<DeviceProfile> devices, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await Session(devices, ct).ConfigureAwait(false); }
            catch (Exception ex) { CrashLog.Write($"g mouse session failed: {ex}"); }
            try { await Task.Delay(RescanMs, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
    }

    private async Task Session(IReadOnlyList<DeviceProfile> devices, CancellationToken ct)
    {
        if (GHubRuns()) { Report("ghub"); return; }
        if (await Locate(devices, ct).ConfigureAwait(false) is not { } link) { if (!ct.IsCancellationRequested) Report("missing"); return; }
        using var channel = link.Channel;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.Closed += () => closed.TrySetResult();
        channel.Notification += report => OnNotification(link, report);
        var ghub = false;
        try
        {
            var silent = 0;
            while (!ct.IsCancellationRequested && !closed.Task.IsCompleted)
            {
                if (ghub = GHubRuns()) break;
                var wake = _wake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                if (await TakeOver(link).ConfigureAwait(false))
                {
                    silent = 0;
                    _link = link;
                    Report("connected", link.Profile.Model);
                }
                else
                {
                    ReleaseButtons(link);
                    // Behind a receiver the channel outlives a sleeping mouse; a direct connection comes back under a new handle.
                    if (++silent >= 2 && !link.Receiver) break;
                }
                await Task.WhenAny(Task.Delay(CheckMs, ct), closed.Task, wake.Task).ConfigureAwait(false);
            }
        }
        finally
        {
            _link = null;
            if (!ghub && !closed.Task.IsCompleted) await HandBack(link).ConfigureAwait(false);
            ReleaseButtons(link);
            if (ghub) Report("ghub");
        }
    }

    private static bool GHubRuns()
    {
        var found = Process.GetProcessesByName("lghub_agent");
        foreach (var process in found) process.Dispose();
        return found.Length > 0;
    }

    private static async Task<Link?> Locate(IReadOnlyList<DeviceProfile> devices, CancellationToken ct)
    {
        foreach (var info in LogiDevices.List(_ => { }).Where(d => d.CanQueryHidpp))
        {
            if (ct.IsCancellationRequested) return null;
            if (HidppChannel.Open(info) is not { } channel) continue;
            // A LIGHTSPEED receiver has one mouse, at index 1; a direct connection answers on 0xFF.
            var device = info.IsReceiver ? (byte)1 : (byte)0xFF;
            if (await Connect(channel, devices, info.IsReceiver, device).ConfigureAwait(false) is { } link) return link;
            channel.Dispose();
        }
        return null;
    }

    private static async Task<Link?> Connect(HidppChannel channel, IReadOnlyList<DeviceProfile> devices, bool receiver, byte device)
    {
        var name = await BatteryHidpp.NameOf(channel, device).ConfigureAwait(false);
        if (devices.FirstOrDefault(d => name?.Text.Contains(d.Model, StringComparison.OrdinalIgnoreCase) == true) is not { } profile) return null;
        var onboard = await Index(channel, device, OnboardProfiles).ConfigureAwait(false);
        var buttons = await Index(channel, device, ButtonReports).ConfigureAwait(false);
        var dpi = await Index(channel, device, AdjustableDpi).ConfigureAwait(false);
        if (onboard == 0 || buttons == 0 || dpi == 0) return null;
        return new Link(channel, profile, receiver, device, onboard, buttons, dpi, await Index(channel, device, WirelessStatus).ConfigureAwait(false));
    }

    // The answer does not say which feature it is for, so another program asking at the same moment could be answered instead. Two equal answers rule that out.
    private static async Task<byte> Index(HidppChannel channel, byte device, ushort id)
    {
        for (var i = 0; i < 3; i++)
        {
            var first = await MxMaster.FeatureIndex(channel, device, id).ConfigureAwait(false);
            if (first is { } index && await MxMaster.FeatureIndex(channel, device, id).ConfigureAwait(false) == index) return index;
        }
        return 0;
    }

    // Repeated on a timer and after every reconnect, because the mouse forgets all of this when it is switched off.
    private static async Task<bool> TakeOver(Link link)
    {
        if (await link.Ask(link.Onboard, 2).ConfigureAwait(false) is not { } mode) return false;
        if (mode[4] != HostMode) await link.Ask(link.Onboard, 1, HostMode).ConfigureAwait(false);
        if (await link.Ask(link.Buttons, 3).ConfigureAwait(false) is not { } map) return false;
        if (!map.AsSpan(4, ButtonSlots).SequenceEqual(link.Silenced)) await link.Ask(link.Buttons, 4, link.Silenced).ConfigureAwait(false);
        await SetDpi(link).ConfigureAwait(false);
        return await link.Ask(link.Buttons, 1).ConfigureAwait(false) is not null;
    }

    private static async Task HandBack(Link link)
    {
        await link.Ask(link.Buttons, 2).ConfigureAwait(false);
        await link.Ask(link.Onboard, 1, OnboardMode).ConfigureAwait(false);
    }

    private static async Task SetDpi(Link link)
    {
        var dpi = MouseDpi.Current;
        if (await link.Ask(link.Dpi, 2, 0).ConfigureAwait(false) is { } now && (now[5] << 8 | now[6]) == dpi) return;
        await link.Ask(link.Dpi, 3, 0, (byte)(dpi >> 8), (byte)dpi).ConfigureAwait(false);
    }

    private void SendDpi()
    {
        if (_link is { } link) _ = Task.Run(() => SetDpi(link));
    }

    // Events carry software ID 0; a nonzero ID is a reply to some other channel's request.
    private void OnNotification(Link link, byte[] report)
    {
        if (report[1] != link.Device) return;
        if (report[2] == link.Buttons && report[3] == 0) OnButtons(link, report[4] << 8 | report[5]);
        else if (report[2] == ReceiverLinkEvent || link.Wireless != 0 && report[2] == link.Wireless && report[3] == 0) _wake.TrySetResult();
    }

    /// <param name="pressed">Bit 0 is button 1. All buttons are listed, also the ones that keep working normally.</param>
    private void OnButtons(Link link, int pressed)
    {
        foreach (var (bit, vk) in link.Triggers) Press(vk, (pressed >> bit & 1) != 0);
    }

    private void ReleaseButtons(Link link) => OnButtons(link, 0);

    private void Press(int vk, bool down)
    {
        lock (_down) { if (!(down ? _down.Add(vk) : _down.Remove(vk))) return; }
        _ui.Post(_ => _changed(vk, down), null);
    }

    private void Report(string state, string name = "") => _ui.Post(_ =>
    {
        var status = new GMouseStatus(state, name);
        // A session that ends late must not overwrite "off".
        if (status == Status || state != "off" && _cts is null) return;
        Status = status;
        StatusChanged?.Invoke(status);
    }, null);
}
