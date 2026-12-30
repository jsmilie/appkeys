using System.Diagnostics;
using Microsoft.Win32;

namespace AppKeys;

internal sealed record PadStatus(string State, string Name = "")
{
    public const string Off = "off", Missing = "missing", NeedsFirmware = "firmware", Paused = "paused", Connected = "connected";
}

/// <summary>What the pad has to show besides its settings: the profile in use, the layer, and what each trigger does.</summary>
internal sealed record PadView(string Profile, int Layer, IReadOnlyDictionary<Trigger, string> Labels)
{
    public static readonly PadView Empty = new("Global", Layers.Base, PadLabels.Empty);
}

/// <summary>Finds a macro pad with screen support and keeps its screen up to date. All device work runs off the UI thread.</summary>
internal sealed class PadScreen : IDisposable
{
    private const int RescanMs = 10_000, ReconnectMs = 500, RefusedMs = 60_000, VialCheckMs = 3000, MicCheckMs = 1000;
    private const string VialProcess = "Vial";

    private readonly SynchronizationContext _ui = UiThread.Context();
    private readonly PadState _state = new(Environment.TickCount64);
    private readonly SemaphoreSlim _wake = new(0, 1);
    private readonly CancellationTokenSource _cts = new();
    private readonly Dictionary<string, long> _refused = [];
    private readonly Task _run;
    private volatile bool _enabled;
    private long _vialChecked = long.MinValue / 2;
    private bool _vialOpen;
    private long _micChecked;

    public PadScreen()
    {
        SystemEvents.SessionSwitch += OnSessionSwitch;
        MicMute.Toggled += OnMicToggled;
        Layout.Requested += Wake;
        _run = Task.Run(Run);
    }

    public static PadStatus Status { get; private set; } = new(PadStatus.Off);

    /// <summary>Raised on the UI thread.</summary>
    public static event Action<PadStatus>? StatusChanged;

    /// <summary>Raised on the UI thread for every key and dial step, while the screen is in use.</summary>
    public static event Action<PadPress>? Pressed;

    /// <summary>Set on the UI thread.</summary>
    public static PadView View { get; private set; } = PadView.Empty;

    public static PadLayoutSync Layout { get; } = new(Path.Combine(ConfigStore.Directory, "pad-layout.json"));

    public void Show(PadConfig config, string profile, int layer, IReadOnlyDictionary<Trigger, string> labels)
    {
        View = new PadView(profile, layer, labels);
        lock (_state) _state.Show(config, profile, layer, labels, Environment.TickCount64);
        _enabled = config.Enabled;
        Wake();
    }

    public void SetMacro(PadMacro? macro)
    {
        lock (_state) _state.SetMacro(macro, Environment.TickCount64);
        Wake();
    }

    private void OnMicToggled()
    {
        Interlocked.Exchange(ref _micChecked, 0);
        Wake();
    }

    private void Wake()
    {
        lock (_wake) if (_wake.CurrentCount == 0) _wake.Release();
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is not (SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock)) return;
        lock (_state) _state.SetLocked(e.Reason == SessionSwitchReason.SessionLock, Environment.TickCount64);
        Wake();
    }

    private async Task Run()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var lost = false;
                if (VialOpen()) Report(new PadStatus(PadStatus.Paused));
                else lost = await Connect().ConfigureAwait(false);
                if (lost) await Task.Delay(ReconnectMs, _cts.Token).ConfigureAwait(false);
                else await _wake.WaitAsync(!VialOpen() ? RescanMs : VialCheckMs, _cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                CrashLog.Write($"pad screen failed: {ex}");
                try { await Task.Delay(RescanMs, _cts.Token).ConfigureAwait(false); } catch (OperationCanceledException) { }
            }
        }
    }

    /// <returns>True when a working pad stopped answering, so it is worth trying again soon.</returns>
    private async Task<bool> Connect()
    {
        var found = PadChannel.Candidates();
        var now = Environment.TickCount64;
        foreach (var gone in _refused.Keys.Except(found.Select(d => d.Path)).ToArray()) _refused.Remove(gone);
        foreach (var info in found)
        {
            // Other keyboards share this interface with their own tools, so one that said no is left alone for a while.
            if (_refused.TryGetValue(info.Path, out var at) && now - at < RefusedMs) continue;
            using var channel = PadChannel.Open(info);
            if (channel is null) continue;
            var hello = await channel.Request(PadProtocol.Message(PadProtocol.Hello)).ConfigureAwait(false);
            if (!PadProtocol.Supported(hello))
            {
                _refused[info.Path] = now;
                continue;
            }
            await Layout.Connect(channel, hello!, info.Product).ConfigureAwait(false);
            ShowKeys();
            Report(new PadStatus(PadStatus.Connected, info.Product));
            return await Serve(channel, hello!).ConfigureAwait(false);
        }
        Report(found.Count > 0 ? new PadStatus(PadStatus.NeedsFirmware, found[0].Product) : new PadStatus(PadStatus.Missing));
        return false;
    }

    private void ShowKeys()
    {
        var layout = Layout.State.Layout;
        lock (_state) _state.SetKeys(layout?.Codes[..(layout.Keys - layout.Dials)]);
    }

    private async Task<bool> Serve(PadChannel channel, byte[] hello)
    {
        PadSession? session = null;
        try
        {
            while (!_cts.IsCancellationRequested && !VialOpen())
            {
                if (Layout.Pending)
                {
                    await Layout.Write(channel, hello).ConfigureAwait(false);
                    ShowKeys();
                }
                if (!_enabled)
                {
                    // Without a session the pad shows its own logo; its keys can still be changed.
                    if (session is not null) await End(session).ConfigureAwait(false);
                    session = null;
                    if (await channel.Request(PadProtocol.Message(PadProtocol.Hello)).ConfigureAwait(false) is null) return true;
                    await _wake.WaitAsync(VialCheckMs, _cts.Token).ConfigureAwait(false);
                    continue;
                }
                session ??= new PadSession(channel, Frame, OnPressed);
                var alerts = CheckMic();
                var started = Environment.TickCount64;
                var wait = await session.Update(started).ConfigureAwait(false);
                if (wait < 0)
                {
                    CrashLog.Write("pad screen: no answer, reconnecting");
                    return true;
                }
                // The wait counts from when the image was drawn, and sending it can take longer than an animation step.
                if (wait > 0) wait = (int)Math.Max(wait - (Environment.TickCount64 - started), 1);
                await _wake.WaitAsync(alerts ? Math.Min(wait, MicCheckMs) : wait, _cts.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (session is not null) await End(session).ConfigureAwait(false);
            Layout.Disconnect();
        }
        return false;
    }

    private static Task End(PadSession session)
    {
        session.Detach();
        return session.Close();
    }

    private PadFrame Frame()
    {
        bool volume;
        lock (_state) volume = _state.WantsVolume(Environment.TickCount64);
        var level = volume ? SystemVolume.Read() : null;
        lock (_state)
        {
            _state.Volume = level;
            _state.Battery = BatteryMonitor.Mice.FirstOrDefault();
            _state.Time = DateTime.Now;
            return _state.Compose(Environment.TickCount64);
        }
    }

    // Other apps and hotkeys mute the microphone too, and Windows only reports that per device, so it is read on a timer.
    private bool CheckMic()
    {
        bool alerts;
        lock (_state) alerts = _state.Options.Alerts;
        var now = Environment.TickCount64;
        if (!alerts || now - Interlocked.Read(ref _micChecked) < MicCheckMs) return alerts;
        Interlocked.Exchange(ref _micChecked, now);
        bool? muted;
        try { muted = MicMute.Read(); }
        catch (System.Runtime.InteropServices.COMException) { return alerts; }
        lock (_state) _state.SetMic(muted, now);
        return alerts;
    }

    private void OnPressed(PadPress press)
    {
        lock (_state) _state.Press(press, Environment.TickCount64);
        Wake();
        _ui.Post(_ => Pressed?.Invoke(press), null);
    }

    // Every program with the interface open receives every answer, so AppKeys and Vial would confuse each other.
    private bool VialOpen()
    {
        var now = Environment.TickCount64;
        if (now - _vialChecked < VialCheckMs) return _vialOpen;
        _vialChecked = now;
        var processes = Process.GetProcessesByName(VialProcess);
        foreach (var p in processes) p.Dispose();
        return _vialOpen = processes.Length > 0;
    }

    private void Report(PadStatus status)
    {
        if (status == Status) return;
        Status = status;
        CrashLog.Write($"pad screen: {status.State} {status.Name}".TrimEnd());
        _ui.Post(_ => StatusChanged?.Invoke(status), null);
    }

    public void Dispose()
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        MicMute.Toggled -= OnMicToggled;
        Layout.Requested -= Wake;
        _cts.Cancel();
        // Gives the session a moment to turn the screen off; the firmware does it by itself if this fails.
        try { _run.Wait(1500); } catch (AggregateException) { }
    }
}
