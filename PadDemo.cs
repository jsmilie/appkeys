namespace AppKeys;

/// <summary>
/// The simulated pad screen in Settings. It draws with the same <see cref="PadState"/> as the real screen, so the two always match, and plays
/// made-up events on request. Like PadState it gets the time passed in and does no I/O.
/// </summary>
internal sealed class PadDemo
{
    public const string Key = "key", Volume = "volume", Profile = "profile", Mic = "mic", Macro = "macro", Idle = "idle";
    public const int MacroMs = 4000;
    // Shorter than what people set, so all three screens pass by while someone is looking.
    private const int CycleSeconds = 3;
    private const int VolumeUp = 0xA9, VolumeSteps = 6, VolumeEveryMs = 150, VolumeStep = 2;

    private PadState _state = new(0);
    private PadConfig _config = new PadConfig().Clean();
    private PadView _view = PadView.Empty;
    private int _nextKey, _volume, _volumeLeft;
    private long _volumeAt, _macroUntil;

    public PadLayout Layout { get; set; } = PadLayout.Ladispad;

    /// <summary>The settings on the page, which may not be saved yet. The demo never turns off.</summary>
    public void Configure(PadConfig config)
    {
        var clean = config.Clean();
        _config = clean with { TimeoutSeconds = 0, Options = clean.Options! with { CycleSeconds = CycleSeconds } };
    }

    /// <param name="volume">The PC's volume, where the volume demo starts.</param>
    public void Play(string what, PadView view, int volume, long now)
    {
        // A key press keeps the state, because Random remembers the last effect. Everything else must not wait for what is playing.
        if (what != Key) _state = new PadState(now);
        (_volumeLeft, _macroUntil) = (0, 0);
        _state.SetMacro(null, now);
        _state.SetMic(null, now);
        Show(view, now);
        switch (what)
        {
            case Key:
                _state.Press(NextKey(), now);
                break;
            case Volume:
                (_volume, _volumeLeft, _volumeAt) = (Math.Min(volume, 100 - VolumeSteps * VolumeStep), VolumeSteps, now);
                TurnVolume(now);
                break;
            case Profile:
                _state.Show(_config, "", view.Layer, view.Labels, now);
                Show(view, now);
                break;
            case Mic:
                _state.SetMic(false, now);
                _state.SetMic(true, now);
                break;
            case Macro:
                _macroUntil = now + MacroMs;
                _state.SetMacro(new PadMacro(null, _macroUntil), now);
                break;
        }
    }

    public PadFrame Frame(PadView view, BatteryInfo? battery, DateTime time, long now)
    {
        Show(view, now);
        TurnVolume(now);
        if (_macroUntil > 0 && now >= _macroUntil)
        {
            _macroUntil = 0;
            _state.SetMacro(null, now);
        }
        (_state.Battery, _state.Time, _state.Volume) = (battery, time, new VolumeLevel(_volume, false));
        var frame = _state.Compose(now);
        return _volumeLeft > 0 ? frame with { NextMs = (int)Math.Clamp(_volumeAt - now, 1, frame.NextMs) } : frame;
    }

    private void Show(PadView view, long now)
    {
        _view = view;
        _state.SetKeys(Layout.Codes[..Plain]);
        _state.Show(_config, view.Profile, view.Layer, view.Labels, now);
    }

    private int Plain => Layout.Keys - Layout.Dials;

    // The next key that does something, so "what the key does" has something to show.
    private PadPress NextKey()
    {
        var keys = Enumerable.Range(0, Plain).ToList();
        if (keys.Count == 0) return new PadPress(0, Layout.Codes[0]);
        var mapped = keys.Where(i => PadLabels.Find(_view.Labels, Layout.Codes[i]) is not null).ToList();
        if (mapped.Count > 0) keys = mapped;
        var index = keys[_nextKey++ % keys.Count];
        return new PadPress(index, Layout.Codes[index]);
    }

    private void TurnVolume(long now)
    {
        while (_volumeLeft > 0 && now >= _volumeAt)
        {
            _volume += VolumeStep;
            _volumeLeft--;
            _state.Press(new PadPress(Layout.Keys - 1, VolumeUp, true), _volumeAt);
            _volumeAt += VolumeEveryMs;
        }
    }
}