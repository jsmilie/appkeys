namespace AppKeys;

/// <summary>One button of a mouse. Number is what the mouse reports, Trigger the name remaps use. Action null means Default, what the button does without AppKeys.</summary>
internal sealed record DeviceButton(int Number, string Trigger, string Label = "", MacroAction? Default = null, MacroAction? Action = null);

/// <summary>What the buttons and speeds of one mouse do in every app. Model is found in the name the mouse reports.</summary>
internal sealed record DeviceProfile(string Model, string Name, List<DeviceButton>? Buttons = null, bool Enabled = false, DpiSetup? Dpi = null, DpiSetup? DefaultDpi = null)
{
    public bool BuiltIn => DeviceCatalog.Find(Model) is not null;
}

/// <summary>The mice AppKeys knows, and the rules a device profile must follow. Others come in through <see cref="DeviceFile"/>.</summary>
internal static class DeviceCatalog
{
    // Buttons 1 and 2 are left and right click; taking those over could leave the user without a working mouse.
    private const int FirstButton = 3, MaxModel = 40, MinModel = 3, MaxLabel = 40;

    // The defaults are the mouse's own factory profile. The first assignments are F-keys, so app profiles work with any device.
    private static readonly DeviceProfile G604 = new("G604", "Logitech G604",
    [
        new(4, "G4", "G4", new(MacroTypes.Dpi, DpiActions.Shift, Amount: 800), Key("F15")),
        new(5, "G5", "G5", new(MacroTypes.Click, "XButton1"), Key("F14")),
        new(6, "G6", "G6", new(MacroTypes.Click, "XButton2"), Key("F13")),
        new(7, "G7", "G7", Key("3"), Key("F18")),
        new(8, "G8", "G8", Key("2"), Key("F17")),
        new(9, "G9", "G9", Key("1"), Key("F16")),
        new(10, "G10", "G10", new(MacroTypes.Dpi, DpiActions.Down), Key("F24")),
        new(11, "G11", "G11", new(MacroTypes.Dpi, DpiActions.Up), Key("F23")),
        // Not WheelLeft and WheelRight: those are also what every other mouse and touchpad sends when it scrolls sideways.
        new(12, "G12", "Wheel left (G12)", new(MacroTypes.Wheel, "left")),
        new(13, "G13", "Wheel right (G13)", new(MacroTypes.Wheel, "right")),
    ], Dpi: new([400, 800, 1600, 3200], 1600), DefaultDpi: new([400, 800, 1600, 3200], 1600));

    private static readonly DeviceProfile[] BuiltIns = [G604];

    public static DeviceProfile? Find(string? model) =>
        BuiltIns.FirstOrDefault(d => string.Equals(d.Model, model, StringComparison.OrdinalIgnoreCase));

    /// <summary>Every known mouse, then the imported ones. Invalid entries are dropped.</summary>
    public static List<DeviceProfile> Clean(IEnumerable<DeviceProfile>? devices)
    {
        var clean = (devices ?? []).Where(d => d is not null).Select(Clean).OfType<DeviceProfile>()
            .DistinctBy(d => d.Model, StringComparer.OrdinalIgnoreCase).ToList();
        return [.. BuiltIns.Select(b => clean.FirstOrDefault(d => d.Model == b.Model) ?? b), .. clean.Where(d => !d.BuiltIn)];
    }

    /// <summary>Null when the profile describes no usable mouse. For a known mouse only the assignments, speeds and switch count.</summary>
    public static DeviceProfile? Clean(DeviceProfile raw)
    {
        if (Find(raw.Model) is { } known)
            return known with
            {
                Enabled = raw.Enabled,
                Dpi = (raw.Dpi ?? known.Dpi!).Clean(),
                Buttons = raw.Buttons is null ? known.Buttons : [.. known.Buttons!.Select(b => b with { Action = Valid(raw.Buttons.FirstOrDefault(r => r?.Trigger == b.Trigger)?.Action) })],
            };

        var model = raw.Model?.Trim() ?? "";
        var buttons = (raw.Buttons ?? [])
            .Where(b => b is { Number: >= FirstButton and <= GMouse.ButtonSlots } && KeyParser.TryTrigger(b.Trigger ?? "", out var mods, out var key) && mods == Mod.None && ModKeys.GButtons.Contains(key))
            .DistinctBy(b => b.Number).DistinctBy(b => b.Trigger, StringComparer.OrdinalIgnoreCase)
            .Select(b => b with { Trigger = b.Trigger.ToUpperInvariant(), Label = Text(b.Label, b.Trigger, MaxLabel), Default = Valid(b.Default), Action = Valid(b.Action) })
            .ToList();
        if (model.Length is < MinModel or > MaxModel || buttons.Count == 0) return null;
        var speeds = (raw.DefaultDpi ?? DpiSetup.Default).Clean();
        return new DeviceProfile(model, Text(raw.Name, model, MaxModel), buttons, raw.Enabled, (raw.Dpi ?? speeds).Clean(), speeds);
    }

    /// <summary>Moves the G604 settings of 0.7.5 and older into its device profile.</summary>
    public static void Migrate(Config config)
    {
        if (config.Mouse is { } old && config.Devices.Count == 0)
            config.Devices = [G604 with { Enabled = old.Enabled, Dpi = old.Dpi ?? G604.Dpi }];
        config.Mouse = null;
        config.Devices = Clean(config.Devices);
    }

    private static MacroAction Key(string name) => new(MacroTypes.Tap, name);

    private static string Text(string? text, string fallback, int max) =>
        string.IsNullOrWhiteSpace(text) ? fallback : text.Trim()[..Math.Min(text.Trim().Length, max)];

    private static MacroAction? Valid(MacroAction? action) => action switch
    {
        { Type: MacroTypes.Tap, Value: not null } => KeyParser.TryCombo(action.Value, out var combo) && IsRealKey(combo!.Key) ? Key(action.Value.Trim()) : null,
        { Type: MacroTypes.Click or MacroTypes.Wheel or MacroTypes.Dpi, Value: not null } when DeviceMap.Build(action) is not null => new MacroAction(action.Type, action.Value, Amount: action.Amount),
        _ => null,
    };

    // The stand-in codes for wheel notches and device buttons are no keys, and a mouse button is a click.
    private static bool IsRealKey(int vk) => vk is > 0x07 and < 0xFF and not (>= ModKeys.WheelUp and <= ModKeys.ThumbWheelLeft) and not ModKeys.ThumbWheelRight;
}
