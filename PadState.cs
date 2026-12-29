namespace AppKeys;

/// <summary>One thing to put on the pad: the image, whether the screen is lit, its raw brightness, and when to look again.</summary>
internal sealed record PadFrame(byte[] Image, bool On, byte Brightness, int NextMs);

/// <summary>A key pressed on the pad, or one step of a dial: its position and QMK keycode.</summary>
internal sealed record PadPress(int Index, int Code, bool Turned = false);

/// <summary>The repeating macro that runs now. WaitEnd is the tick count when its current Wait ends, 0 when it is not in one.</summary>
internal sealed record PadMacro(string? Label, long WaitEnd);

/// <summary>
/// Decides what the pad shows. Times are milliseconds passed in by the caller, and there is no I/O, so it can be tested without a pad.
/// Only real activity (keys, profile, layer and mic changes, a macro starting, unlocking) keeps the screen on; redraws never do, or it
/// would never turn off.
/// </summary>
internal sealed partial class PadState
{
    public const int KeyMs = 1200, VolumeMs = 1800, ProfileMs = 2500, MicMs = 1800, DimMs = 30_000, ShiftMs = 60_000;
    private const int MaxWaitMs = 60_000, CountdownStepMs = 100, VolumeStepMs = 50;

    private PadConfig _config = new PadConfig().Clean();
    private IReadOnlyDictionary<Trigger, string> _labels = PadLabels.Empty;
    private string? _profile;
    private int _layer = Layers.Base;
    private bool _locked;
    private PadPress _key = new(0, 0);
    private string _keyName = "";
    private string? _keyAction;
    private string _effect = PadOptions.None;
    private bool _volumeKey;
    private int[]? _codes;
    private bool? _muted;
    private PadMacro? _macro;
    private long _macroWait;
    private long _keyAt = long.MinValue / 2, _profileUntil, _micUntil, _active;

    public PadState(long now) => _active = now;

    /// <summary>Lowest mouse battery, or null without one.</summary>
    public BatteryInfo? Battery { get; set; }
    public DateTime Time { get; set; }
    /// <summary>Read by the caller while <see cref="WantsVolume"/>; null shows the key's name instead.</summary>
    public VolumeLevel? Volume { get; set; }
    public PadOptions Options => _config.Options!;

    public void Show(PadConfig config, string profile, int layer, IReadOnlyDictionary<Trigger, string> labels, long now)
    {
        var changed = _profile is not null && _profile != profile;
        if (changed)
        {
            _profileUntil = now + ProfileMs;
            _keyAt = long.MinValue / 2;
        }
        if (changed || _layer != layer || _config != config) _active = now;
        (_config, _profile, _layer, _labels) = (config, profile, layer, labels);
        // Not watched while alerts are off, so the next reading must not count as a change.
        if (!Options.Alerts) _muted = null;
    }

    /// <summary>Keycodes of the pad's keys in order, without the knobs; null when the pad did not tell.</summary>
    public void SetKeys(int[]? codes) => _codes = codes;

    public void Press(PadPress press, long now)
    {
        // The label is taken now: the key may switch the layer or profile, which changes what it does next.
        (_key, _keyName, _keyAction) = (press, PadKeys.Name(press.Code, press.Index), PadLabels.Find(_labels, press.Code));
        (_keyAt, _profileUntil, _active) = (now, 0, now);
        // Not for dials: every step would restart the animation, and redrawing all the time could make the pad miss steps.
        if (press.Turned) _effect = PadOptions.None;
        else _effect = PadAnimation.Choose(Options.Animation, _effect, Options.ShowKey);
        // A remapped volume key does something else, so the level would say nothing about it.
        _volumeKey = _keyAction is null && PadKeys.IsVolume(press.Code);
    }

    /// <summary>Whether the last press changes the volume, so the level is shown. Windows applies it a moment later, so it is read again and again.</summary>
    public bool WantsVolume(long now) => _volumeKey && Options.ShowKey && now - _keyAt < VolumeMs;

    /// <summary>Null means there is no microphone.</summary>
    public void SetMic(bool? muted, long now)
    {
        if (!Options.Alerts) return;
        if (_muted is not null && muted is not null && _muted != muted) (_micUntil, _active) = (now + MicMs, now);
        _muted = muted;
    }

    public void SetMacro(PadMacro? macro, long now)
    {
        if (_macro is null && macro is not null && Options.Alerts) _active = now;
        if (macro is not null && macro.WaitEnd != _macro?.WaitEnd) _macroWait = Math.Max(macro.WaitEnd - now, 1);
        _macro = macro;
    }

    public void SetLocked(bool locked, long now)
    {
        _locked = locked;
        if (!locked) _active = now;
    }

    public PadFrame Compose(long now)
    {
        var idle = now - _active;
        var timeout = _config.TimeoutSeconds * 1000L;
        var canvas = new PadCanvas();
        if (_locked || (timeout > 0 && idle >= timeout)) return new PadFrame(canvas.Bytes, false, 0, MaxWaitMs);

        long next = now + MaxWaitMs;
        void Until(long time) { if (time > now && time < next) next = time; }
        if (timeout > 0) Until(_active + timeout);
        Until(_active + DimMs);

        var on = true;
        var pressed = now - _keyAt;
        var nextEffect = pressed < KeyMs ? PadAnimation.NextMs(_effect, pressed) : null;
        if (Options.ShowProfile && now < _profileUntil)
        {
            Until(_profileUntil);
            Center(canvas, "Profile", 1, 1);
            Center(canvas, _profile ?? "", 14, 2);
        }
        else if (WantsVolume(now) && Volume is not null)
        {
            Until(_keyAt + VolumeMs);
            Until(now + VolumeStepMs);
            DrawVolume(canvas, Volume);
        }
        else if (pressed < KeyMs && (Options.ShowKey || nextEffect is not null))
        {
            Until(_keyAt + KeyMs);
            if (nextEffect is { } at) Until(_keyAt + at);
            DrawPress(canvas, pressed);
        }
        else if (Options.Alerts && now < _micUntil)
        {
            Until(_micUntil);
            Center(canvas, _muted == true ? "Mic off" : "Mic on", 9, 2);
        }
        else
        {
            // The offset walks a small square so no pixel stays lit for good.
            var step = now / ShiftMs;
            Until((step + 1) * ShiftMs);
            (canvas.OffsetX, canvas.OffsetY) = (step % 4) switch { 1 => (1, 0), 2 => (1, 1), 3 => (0, 1), _ => (0, 0) };
            if (Options.Alerts && _macro is not null)
            {
                if (_macro.WaitEnd > now) Until(now + CountdownStepMs);
                DrawMacro(canvas, _macro, now);
            }
            else if (IdleScreen(now, out var turnEnds) is var screen && screen == PadOptions.Blank) on = false;
            else if (screen == PadOptions.Critter)
            {
                Until(turnEnds);
                Until(PadCritter.DrawIdle(canvas, now, _active, timeout));
            }
            else
            {
                Until(turnEnds);
                if (screen == PadOptions.Clock) Until(now + 60_000 - Time.Second * 1000 - Time.Millisecond);
                DrawIdle(canvas, screen);
            }
        }

        var level = _config.Brightness * 255 / 100;
        if (idle >= DimMs) level /= 3;
        return new PadFrame(canvas.Bytes, on, (byte)Math.Max(level, 1), (int)Math.Max(next - now, 1));
    }
}
