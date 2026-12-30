namespace AppKeys;

// Tells the macro pad's screen which profile, layer, key labels and running macro apply.
internal sealed partial class TrayApp
{
    // Holding a repeating macro for a moment should not flash the macro screen.
    private const int PadMacroDelayMs = 500;

    private readonly PadScreen _pad = new();
    private readonly System.Windows.Forms.Timer _padMacroTimer = new() { Interval = 100 };
    private long _padMacroSince;
    private string _padProfileId = "";

    private void StartPad()
    {
        MacroActivity.Changed += OnPadMacroChanged;
        _padMacroTimer.Tick += (_, _) => UpdatePadMacro();
    }

    private void StopPad()
    {
        MacroActivity.Changed -= OnPadMacroChanged;
        _padMacroTimer.Dispose();
        _pad.Dispose();
    }

    private void OnPadMacroChanged()
    {
        if (MacroActivity.Any == _padMacroTimer.Enabled) return;
        _padMacroSince = Environment.TickCount64;
        _padMacroTimer.Enabled = MacroActivity.Any;
        if (!MacroActivity.Any) _pad.SetMacro(null);
    }

    private void UpdatePadMacro()
    {
        if (Environment.TickCount64 - _padMacroSince >= PadMacroDelayMs)
            _pad.SetMacro(new PadMacro(MacroActivity.OverlayLabels(), MacroActivity.WaitEndTicks));
    }

    private void UpdatePad(Profile? profile)
    {
        _padProfileId = profile?.Id ?? "";
        UpdatePad();
    }

    /// <summary>Settings or the layer changed, or the editor has focus: keep showing the last profile.</summary>
    private void UpdatePad()
    {
        var profile = _config.Profiles.FirstOrDefault(p => p.Id != "" && p.Id == _padProfileId);
        UpdateDpi(profile);
        var config = _config.Pad.Clean();
        var name = profile is null ? "Global" : string.IsNullOrWhiteSpace(profile.Name) ? "Untitled" : profile.Name;
        // With AppKeys turned off the keys do what the pad sends, so there is nothing to label.
        var labels = !_engine.Enabled || !config.Enabled ? PadLabels.Empty
            : Layers.Active == Layers.Second ? PadLabels.Build(_config.GlobalLayer2, profile?.Layer2)
            : PadLabels.Build(_config.GlobalMacros, profile?.Macros);
        _pad.Show(config, name, Layers.Active, labels);
    }
}
