namespace AppKeys;

internal static class KeyParser
{
    private static readonly Dictionary<string, int> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ctrl"] = 0x11, ["Control"] = 0x11, ["Shift"] = 0x10, ["Alt"] = 0x12, ["Win"] = 0x5B,
        ["LCtrl"] = 0xA2, ["RCtrl"] = 0xA3, ["LShift"] = 0xA0, ["RShift"] = 0xA1, ["LAlt"] = 0xA4, ["RAlt"] = 0xA5,
        ["Esc"] = 0x1B, ["Del"] = 0x2E, ["Enter"] = 0x0D,
        ["MButton"] = 0x04, ["XButton1"] = 0x05, ["XButton2"] = 0x06,
    };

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

    public static void Compile(Dictionary<string, string> source, Dictionary<int, Combo> target, List<string> warnings)
    {
        foreach (var (from, to) in source)
        {
            if (TryKey(from, out var trigger) && TryCombo(to, out var combo))
                target[trigger] = combo!;
            else
                warnings.Add($"Ignored '{from}' -> '{to}'");
        }
    }
}
