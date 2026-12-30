namespace AppKeys;

/// <summary>What a pad key sends, in the words the editor uses. Type is tap, click, wheel or <see cref="None"/>.</summary>
internal sealed record PadAction(string Type, string Value);

/// <summary>Translates between QMK keycodes and the editor's actions.</summary>
internal static class PadActions
{
    public const string None = "none";
    private const int FirstClick = 0xF1, FirstWheel = 0xF9;
    private static readonly string[] Clicks = ["Left", "Right", "MButton", "XButton1", "XButton2"], Wheels = ["up", "down", "left", "right"];

    /// <summary>Null for what only Vial can set, such as layer keys, macros and tap dance.</summary>
    public static PadAction? FromCode(int code) => code switch
    {
        0 => new(None, ""),
        >= FirstClick and < FirstClick + 5 => new(MacroTypes.Click, Clicks[code - FirstClick]),
        >= FirstWheel and < FirstWheel + 4 => new(MacroTypes.Wheel, Wheels[code - FirstWheel]),
        // Bit 12 turns the modifiers into the right-hand ones, which a combo here cannot say.
        <= 0x0FFF when PadKeys.Trigger(code) is { Key: < ModKeys.WheelUp or > ModKeys.WheelRight } key => new(MacroTypes.Tap, Name(key)),
        _ => null,
    };

    /// <summary>Null when a pad cannot send it.</summary>
    public static int? ToCode(PadAction action)
    {
        switch (action.Type)
        {
            case None: return 0;
            case MacroTypes.Click: return Array.IndexOf(Clicks, action.Value) is >= 0 and var click ? FirstClick + click : null;
            case MacroTypes.Wheel: return Array.IndexOf(Wheels, action.Value) is >= 0 and var wheel ? FirstWheel + wheel : null;
            case MacroTypes.Tap when KeyParser.TryCombo(action.Value, out var combo):
                var mods = combo!.Mods.Aggregate(Mod.None, (all, vk) => all | ModKeys.ModOf(vk));
                return PadKeys.CodeOf(KeyParser.Expand(combo.Key)[0]) is { } code ? (int)mods << 8 | code : null;
            default: return null;
        }
    }

    private static string Name(Trigger key)
    {
        var name = key.Key switch
        {
            >= '0' and <= '9' => ((char)key.Key).ToString(),
            0xA1 => "RShift", 0xA3 => "RCtrl", 0xA5 => "RAlt", 0x5C => "RWin",
            // Windows Forms has two names for these; the editor uses the numbered ones.
            0xBA => "Oem1", 0xC0 => "Oem3", 0xDC => "Oem5", 0xDE => "Oem7",
            _ => ModKeys.KeyName(key.Key),
        };
        return key.Mods == Mod.None ? name : $"{ModKeys.Format(key.Mods)}+{name}";
    }
}
