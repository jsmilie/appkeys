namespace AppKeys;

internal static class KeyParser
{
    private static readonly Dictionary<string, int> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ctrl"] = 0x11, ["Control"] = 0x11, ["Shift"] = 0x10, ["Alt"] = 0x12, ["Win"] = 0x5B,
        ["LCtrl"] = 0xA2, ["RCtrl"] = 0xA3, ["LShift"] = 0xA0, ["RShift"] = 0xA1, ["LAlt"] = 0xA4, ["RAlt"] = 0xA5,
        ["Esc"] = 0x1B, ["Del"] = 0x2E, ["Enter"] = 0x0D,
        ["MButton"] = 0x04, ["XButton1"] = 0x05, ["XButton2"] = 0x06,
        ["WheelUp"] = ModKeys.WheelUp, ["WheelDown"] = ModKeys.WheelDown,
        ["WheelLeft"] = ModKeys.WheelLeft, ["WheelRight"] = ModKeys.WheelRight,
        ["ActionsRing"] = ModKeys.ActionsRing,
        ["MxRed"] = ModKeys.MxRed, ["MxButton1"] = ModKeys.MxButton1, ["MxButton2"] = ModKeys.MxButton2,
        ["ThumbWheelLeft"] = ModKeys.ThumbWheelLeft, ["ThumbWheelRight"] = ModKeys.ThumbWheelRight,
    };

    static KeyParser()
    {
        foreach (var vk in ModKeys.GButtons) Aliases[ModKeys.KeyName(vk)] = vk;
    }

    private static readonly HashSet<int> Modifiers = [0x10, 0x11, 0x12, 0x5B];

    public static bool TryKey(string text, out int vk)
    {
        text = text.Trim();
        vk = 0;
        if (Aliases.TryGetValue(text, out vk)) return true;
        if (text.Length == 1 && char.IsAsciiDigit(text[0]))
        {
            vk = 0x30 + (text[0] - '0');
            return true;
        }
        if (text.Length == 0 || char.IsAsciiDigit(text[0])) return false;
        if (Enum.TryParse<Keys>(text, true, out var key) && Enum.IsDefined(key))
        {
            vk = (int)key;
            return true;
        }
        return false;
    }

    public static bool TryCombo(string text, out Combo? combo)
    {
        combo = null;
        var parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !TryKey(parts[^1], out var key)) return false;

        var mods = new List<int>();
        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (!TryKey(parts[i], out var mod) || !Modifiers.Contains(mod)) return false;
            mods.Add(mod);
        }
        combo = new Combo([.. mods], key);
        return true;
    }

    /// <summary>Parses normal and DoubleTap: prefixed triggers. Modifier order is free.</summary>
    public static bool TryTrigger(string text, out Mod mods, out int key, out bool doubleTap)
    {
        mods = Mod.None;
        key = 0;
        doubleTap = TriggerSpec.IsDoubleTap(text);
        text = TriggerSpec.KeyText(text);
        var parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !TryKey(parts[^1], out key)) return false;
        if (doubleTap && !IsKeyboardKey(key)) return false;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (!TryKey(parts[i], out var mod) || !Modifiers.Contains(mod)) return false;
            mods |= ModKeys.ModOf(mod);
        }
        return true;
    }

    public static bool TryTrigger(string text, out Mod mods, out int key) =>
        TryTrigger(text, out mods, out key, out _);

    internal static bool IsKeyboardKey(int key) =>
        key is >= 0x08 and <= 0xA5 or >= 0xBA and <= 0xE7;

    /// <summary>Hooks report left/right modifier codes, so a generic modifier key expands to both.</summary>
    internal static int[] Expand(int key) => key switch
    {
        0x10 => [0xA0, 0xA1],
        0x11 => [0xA2, 0xA3],
        0x12 => [0xA4, 0xA5],
        0x5B => [0x5B, 0x5C],
        _ => [key],
    };

    public static void Compile(Dictionary<string, MacroDef> source, Dictionary<Trigger, Output> target, List<string> warnings)
    {
        foreach (var (from, def) in source)
        {
            var output = MacroCompiler.Build(def);
            if (output is not null && TryTrigger(from, out var mods, out var key, out var doubleTap))
                foreach (var vk in Expand(key)) target[new Trigger(mods, vk, doubleTap)] = output;
            else
                warnings.Add($"Ignored '{from}'");
        }
    }
}
