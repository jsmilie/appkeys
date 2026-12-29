namespace AppKeys;

/// <summary>The global ring settings other than the slots (look, shape, animation, haptics), edited by the ring look window without opening the editor.</summary>
internal static class RingLookStore
{
    public static RingConfig Read(RingConfig ring) => new()
    {
        Style = ring.Style, Compact = ring.Compact, CustomTop = ring.CustomTop, CustomBottom = ring.CustomBottom,
        CustomGradient = ring.CustomGradient, CustomTransparency = ring.CustomTransparency,
        Layout = ring.Layout, Points = ring.Points, Motion = ring.Motion,
        Haptics = ring.Haptics, HapticWave = ring.HapticWave, HapticLevel = ring.HapticLevel,
    };

    /// <summary>Copies every setting but the slots from a source (a stored config or the window's message) onto the target, falling back to defaults for anything invalid.</summary>
    public static void Clean(RingConfig? source, RingConfig target)
    {
        var style = source?.Style;
        if (style == "violet") style = "custom";
        target.Style = RingLook.IsStyle(style) ? style! : RingLook.Default;
        target.Compact = source?.Compact ?? false;
        target.CustomTop = RingLook.NormalizeColor(source?.CustomTop, RingLook.CustomTopDefault);
        target.CustomBottom = RingLook.NormalizeColor(source?.CustomBottom, RingLook.CustomBottomDefault);
        target.CustomGradient = source?.CustomGradient ?? true;
        target.CustomTransparency = Math.Clamp(source?.CustomTransparency ?? RingLook.CustomTransparencyDefault, 0, 100);
        target.Layout = source?.Layout ?? RingLayout.Circle;
        target.Points = source?.Points ?? [];
        target.Motion = source?.Motion ?? true;
        target.Haptics = source?.Haptics ?? true;
        target.HapticWave = Math.Clamp(source?.HapticWave ?? 1, 0, MacroTypes.MaxWaveform);
        target.HapticLevel = Math.Clamp(source?.HapticLevel ?? MacroTypes.DefaultHapticLevel, 0, 100);
        RingLayout.Sanitize(target);
    }

    /// <summary>Writes the settings into profiles.json; the tray app's file watcher then reloads the live ring.</summary>
    public static void Save(RingConfig settings)
    {
        var config = ConfigStore.Load(out var error);
        // Load returns an empty config on a read error; saving that would wipe the user's profiles.
        if (error is not null) throw new IOException(error);
        Clean(settings, config.Ring);
        ConfigStore.SaveFromEditor(config);
    }
}
