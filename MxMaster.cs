using Microsoft.Win32;

namespace AppKeys;

/// <summary>
/// Reads MX Master 4 controls that never produce mouse input: the Actions Ring and three extra buttons (HID++ ReprogControlsV4)
/// and the thumb wheel (ThumbWheel 0x2150). AppKeys diverts them and receives notifications; the diverts are cleared again on stop.
/// </summary>
internal sealed partial class MxMaster : IDisposable
{
    private static readonly Dictionary<ushort, int> ButtonTriggers = new()
    {
        [0x01A0] = ModKeys.ActionsRing,
        [0x00C3] = ModKeys.MxRed,
        [0x0056] = ModKeys.MxButton1,
        [0x0053] = ModKeys.MxButton2,
    };
    private const ushort RingCid = 0x01A0;
    private const ushort ReprogControlsV4 = 0x1B04;
    private const ushort ThumbWheel = 0x2150;
    private const int ReassertMs = 10_000;
    private const int RescanMs = 10_000;
    private const int ResumeSettleMs = 3000;

    private TaskCompletionSource _nudge = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly SynchronizationContext _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
    private readonly Action<int, bool> _changed;
    private readonly HashSet<int> _down = [];
    private readonly SwipeDetector _swipe = new();
    private CancellationTokenSource? _cts;
    private Task? _run;
    private HidppChannel? _channel;
    private byte _device, _buttons, _wheel, _haptic;

    /// <param name="changed">Called on the creating (UI) thread with a trigger code and true for press, false for release.</param>
    public MxMaster(Action<int, bool> changed)
    {
        _changed = changed;
        Current = this;
    }

    /// <summary>The running instance, so macros and the ring can pulse the mouse without a reference to the tray.</summary>
    public static MxMaster? Current { get; private set; }

    public int ThumbSensitivity
    {
        set => _swipe.Sensitivity = value;
    }

    public bool Enabled
    {
        get => _cts is not null;
        set
        {
            if (value == Enabled) return;
            if (value) Start(); else Stop();
        }
    }

    private void Start()
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        SystemEvents.PowerModeChanged += OnPowerMode;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        _run = Task.Run(() => Run(token));
    }

    private void Stop()
    {
        SystemEvents.PowerModeChanged -= OnPowerMode;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        _cts?.Cancel();
        // The session clears the diverts on its way out; wait briefly so exit never leaves a control diverted.
        try { _run?.Wait(3000); } catch (AggregateException) { }
        _cts?.Dispose();
        _cts = null;
        _run = null;
    }

    private void OnPowerMode(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) _ = Reconnect();
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteDisconnect) _ = Reconnect();
    }

    // After wake or unlock (undocking, dock reconnect) the old channel is likely dead. Give Bluetooth a moment to bring the mouse back, then rebuild the session.
    private async Task Reconnect()
    {
        await Task.Delay(ResumeSettleMs).ConfigureAwait(false);
        var old = Interlocked.Exchange(ref _nudge, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        old.TrySetResult();
    }

    public void Dispose()
    {
        Stop();
        if (Current == this) Current = null;
    }

    private async Task Run(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await Session(ct).ConfigureAwait(false); }
            catch (Exception ex) { CrashLog.Write($"mx master session failed: {ex}"); }
            try { await Task.WhenAny(Task.Delay(RescanMs, ct), _nudge.Task).ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
    }

    private async Task Session(CancellationToken ct)
    {
        var channel = await Locate(ct).ConfigureAwait(false);
        if (channel is null) return;
        var nudged = _nudge.Task;
        _channel = channel;
        var closed = new TaskCompletionSource();
        channel.Closed += () => closed.TrySetResult();
        channel.Notification += OnNotification;
        var stale = false;
        try
        {
            var silent = 0;
            while (!ct.IsCancellationRequested && !closed.Task.IsCompleted && !nudged.IsCompleted)
            {
                // Repeating the diverts also recovers from the mouse reconnecting, which resets a temporary divert.
                silent = await SetDiverts(true).ConfigureAwait(false) ? 0 : silent + 1;
                // A channel that stops answering is stale (the Bluetooth device came back under a new handle); drop it and locate again.
                if (silent >= 2)
                {
                    Diagnose("device stopped answering, reconnecting");
                    stale = true;
                    break;
                }
                await Task.WhenAny(Task.Delay(ReassertMs, ct), closed.Task, nudged).ConfigureAwait(false);
            }
        }
        finally
        {
            if (!stale && !nudged.IsCompleted) await SetDiverts(false).ConfigureAwait(false);
            channel.Dispose();
            _channel = null;
            foreach (var vk in _down.ToArray()) Report(vk, false);
        }
    }

    private async Task<HidppChannel?> Locate(CancellationToken ct)
    {
        var all = LogiDevices.List(_ => { }).Where(d => d.CanQueryHidpp).ToList();
        if (all.Count == 0) Diagnose("no HID++ capable Logitech interface found");
        foreach (var info in all)
        {
            var channel = HidppChannel.Open(info);
            if (channel is null)
            {
                Diagnose($"could not open {info.Product} ({info.Connection}): {LogiDevices.Win32Message()}");
                continue;
            }
            // A receiver hosts up to six devices at indexes 1-6; a direct (wired or Bluetooth) device answers on 0xFF.
            byte[] indexes = info.IsReceiver ? [1, 2, 3, 4, 5, 6] : [0xFF, 0x00];
            foreach (var index in indexes)
            {
                if (ct.IsCancellationRequested) break;
                if (await FindRingFeature(channel, index).ConfigureAwait(false) is not { } feature) continue;
                (_device, _buttons) = (index, feature);
                _wheel = await FeatureIndex(channel, index, ThumbWheel).ConfigureAwait(false) ?? 0;
                _haptic = await FeatureIndex(channel, index, HapticFeature).ConfigureAwait(false) ?? 0;
                return channel;
            }
            Diagnose($"{info.Product} ({info.Connection}) did not report the Actions Ring");
            channel.Dispose();
        }
        return null;
    }

    // Logs once per distinct message so the 30 s rescan does not flood the log.
    private string? _lastDiagnosis;
    private void Diagnose(string message)
    {
        if (message == _lastDiagnosis) return;
        _lastDiagnosis = message;
        CrashLog.Write($"mx master: {message}");
    }

    internal static async Task<byte?> FeatureIndex(HidppChannel channel, byte device, ushort id)
    {
        var root = await channel.Request(device, 0, 0, (byte)(id >> 8), (byte)(id & 0xFF)).ConfigureAwait(false);
        return root is null || root[4] == 0 ? null : root[4];
    }

    private static async Task<byte?> FindRingFeature(HidppChannel channel, byte device)
    {
        if (await FeatureIndex(channel, device, ReprogControlsV4).ConfigureAwait(false) is not { } feature) return null;
        var count = (await channel.Request(device, feature, 0).ConfigureAwait(false))?[4] ?? 0;
        for (byte i = 0; i < count; i++)
        {
            var control = await channel.Request(device, feature, 1, i).ConfigureAwait(false);
            if (control is not null && (control[4] << 8 | control[5]) == RingCid) return feature;
        }
        return null;
    }

    // Button flags: bit 0 is the temporary divert, bit 1 says bit 0 is valid, so 0x02 clears it.
    // Thumb wheel setThumbwheelReporting (function 2): reporting mode 1 diverts, 0 restores normal scrolling.
    // Returns false when the device answered none of the requests (asleep, or the channel went stale after a reconnect).
    private async Task<bool> SetDiverts(bool on)
    {
        if (_channel is not { } channel) return false;
        var answered = false;
        foreach (var cid in ButtonTriggers.Keys)
            answered |= await channel.Request(_device, _buttons, 3, (byte)(cid >> 8), (byte)(cid & 0xFF), on ? (byte)0x03 : (byte)0x02, 0, 0).ConfigureAwait(false) is not null;
        if (_wheel != 0) answered |= await channel.Request(_device, _wheel, 2, on ? (byte)1 : (byte)0, 0).ConfigureAwait(false) is not null;
        return answered;
    }

    // Events carry software ID 0; a nonzero ID is a reply to some other channel's request.
    private void OnNotification(byte[] report)
    {
        if (report[1] != _device) return;
        if (report[2] == _buttons && report[3] == 0) OnButtons(report);
        else if (_wheel != 0 && report[2] == _wheel && report[3] == 0) OnThumbWheel(report);
    }

    // Event 0 of ReprogControlsV4 lists the diverted CIDs that are down right now; a CID that drops off the list is a release.
    private void OnButtons(byte[] report)
    {
        var now = new HashSet<int>();
        for (var i = 4; i + 1 < Math.Min(report.Length, 12); i += 2)
            if (ButtonTriggers.TryGetValue((ushort)(report[i] << 8 | report[i + 1]), out var vk)) now.Add(vk);
        foreach (var vk in ButtonTriggers.Values)
            if (now.Contains(vk) != _down.Contains(vk)) Report(vk, now.Contains(vk));
    }

    // Event 0 of ThumbWheel: rotation (int16), timestamp (16), rotation status (1 start, 2 active, 3 stop).
    private void OnThumbWheel(byte[] report)
    {
        var rotation = (short)(report[4] << 8 | report[5]);
        var notches = _swipe.Feed(rotation, report[8], Environment.TickCount64);
        if (notches == 0) return;
        var vk = notches > 0 ? ModKeys.ThumbWheelRight : ModKeys.ThumbWheelLeft;
        for (var i = 0; i < Math.Abs(notches); i++)
        {
            Report(vk, true);
            Report(vk, false);
        }
    }

    private void Report(int vk, bool down)
    {
        lock (_down) { if (down) _down.Add(vk); else _down.Remove(vk); }
        _ui.Post(_ => _changed(vk, down), null);
    }
}
