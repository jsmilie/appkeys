namespace AppKeys;

/// <summary>Translates the QMK keycodes a pad reports into short names and into the virtual-key codes that triggers use.</summary>
internal static class PadKeys
{
    private const int FirstCode = 0x04, LastCode = 0xFF;

    private static readonly Dictionary<int, (string Name, int Vk)> Special = new()
    {
        [0x28] = ("Enter", 0x0D), [0x29] = ("Esc", 0x1B), [0x2A] = ("Bksp", 0x08), [0x2B] = ("Tab", 0x09), [0x2C] = ("Space", 0x20),
        [0x2D] = ("-", 0xBD), [0x2E] = ("=", 0xBB), [0x2F] = ("[", 0xDB), [0x30] = ("]", 0xDD), [0x31] = ("\\", 0xDC), [0x33] = (";", 0xBA),
        [0x34] = ("'", 0xDE), [0x35] = ("`", 0xC0), [0x36] = (",", 0xBC), [0x37] = (".", 0xBE), [0x38] = ("/", 0xBF), [0x39] = ("Caps", 0x14),
        [0x46] = ("PrtSc", 0x2C), [0x47] = ("ScrLk", 0x91), [0x48] = ("Pause", 0x13), [0x49] = ("Ins", 0x2D), [0x4A] = ("Home", 0x24),
        [0x4B] = ("PgUp", 0x21), [0x4C] = ("Del", 0x2E), [0x4D] = ("End", 0x23), [0x4E] = ("PgDn", 0x22), [0x4F] = ("Right", 0x27),
        [0x50] = ("Left", 0x25), [0x51] = ("Down", 0x28), [0x52] = ("Up", 0x26),
        [0xA8] = ("Mute", 0xAD), [0xA9] = ("Vol+", 0xAF), [0xAA] = ("Vol-", 0xAE), [0xAB] = ("Next", 0xB0), [0xAC] = ("Prev", 0xB1),
        [0xAD] = ("Stop", 0xB2), [0xAE] = ("Play", 0xB3),
        [0x53] = ("Num Lock", 0x90), [0x54] = ("Num /", 0x6F), [0x55] = ("Num *", 0x6A), [0x56] = ("Num -", 0x6D), [0x57] = ("Num +", 0x6B),
        [0x58] = ("Enter", 0x0D), [0x62] = ("Num 0", 0x60), [0x63] = ("Num .", 0x6E), [0x65] = ("Menu", 0x5D),
        [0xB4] = ("Search", 0xAA), [0xB5] = ("Web home", 0xAC), [0xB6] = ("Back", 0xA6), [0xB7] = ("Forward", 0xA7), [0xB9] = ("Refresh", 0xA8),
        [0xF9] = ("Wheel up", ModKeys.WheelUp), [0xFA] = ("Wheel down", ModKeys.WheelDown),
        [0xFB] = ("Wheel left", ModKeys.WheelLeft), [0xFC] = ("Wheel right", ModKeys.WheelRight),
        [0xE0] = ("Ctrl", 0xA2), [0xE1] = ("Shift", 0xA0), [0xE2] = ("Alt", 0xA4), [0xE3] = ("Win", 0x5B),
        [0xE4] = ("Ctrl", 0xA3), [0xE5] = ("Shift", 0xA1), [0xE6] = ("Alt", 0xA5), [0xE7] = ("Win", 0x5C),
    };

    /// <param name="code">QMK keycode. 0x0100 to 0x1FFF is a basic key with modifiers in the high byte.</param>
    /// <param name="index">Position on the pad, used when the keycode has no short name (macros, layer keys).</param>
    public static string Name(int code, int index) =>
        Find(code) is { } key ? Prefix(ModsOf(code)) + key.Name : $"Key {index + 1}";

    public static bool IsVolume(int code) => code is 0xA8 or 0xA9 or 0xAA;

    /// <summary>The key as a trigger with every modifier it holds, or null when Windows never sees it as a key.</summary>
    public static Trigger? Trigger(int code) => Find(code) is { } key ? new Trigger(ModsOf(code), key.Vk) : null;

    /// <summary>The keycode of a virtual key, or null when a pad cannot send it.</summary>
    public static int? CodeOf(int vk)
    {
        for (var code = FirstCode; code <= LastCode; code++)
            if (Find(code)?.Vk == vk) return code;
        return null;
    }

    /// <summary>Short name of a key or combo that a remap sends.</summary>
    public static string Name(Combo combo)
    {
        var mods = combo.Mods.Aggregate(Mod.None, (m, vk) => m | ModKeys.ModOf(vk));
        var known = Special.Values.FirstOrDefault(k => k.Vk == combo.Key).Name;
        return Prefix(mods) + (known ?? ModKeys.KeyName(combo.Key) switch
        {
            "ActionsRing" => "Ring",
            ['D', >= '0' and <= '9'] digit => digit[1..],
            var name => name,
        });
    }

    private static Mod ModsOf(int code) => (Mod)(code >> 8 & 0xF);

    private static string Prefix(Mod mods) => mods == Mod.None ? "" : ModKeys.Format(mods) + "+";

    private static (string Name, int Vk)? Find(int code)
    {
        if (code > 0x1FFF) return null;
        return (code & 0xFF) switch
        {
            >= 0x04 and <= 0x1D and var c => (((char)('A' + c - 0x04)).ToString(), 'A' + c - 0x04),
            >= 0x1E and <= 0x26 and var c => ((c - 0x1D).ToString(), '1' + c - 0x1E),
            0x27 => ("0", '0'),
            >= 0x3A and <= 0x45 and var c => ($"F{c - 0x39}", 0x70 + c - 0x3A),
            >= 0x59 and <= 0x61 and var c => ($"Num {c - 0x58}", 0x61 + c - 0x59),
            >= 0x68 and <= 0x73 and var c => ($"F{c - 0x68 + 13}", 0x7C + c - 0x68),
            var c => Special.TryGetValue(c, out var key) ? key : null,
        };
    }
}
