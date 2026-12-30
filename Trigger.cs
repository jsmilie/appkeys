using System.Numerics;

namespace AppKeys;

[Flags]
internal enum Mod { None = 0, Ctrl = 1, Shift = 2, Alt = 4, Win = 8 }

/// <summary>A remap trigger: zero or more modifiers plus one key or mouse button. Left and right modifiers count the same.</summary>
internal readonly record struct Trigger(Mod Mods, int Key, bool DoubleTap = false);

internal static class TriggerSpec
{
    public const string DoubleTapPrefix = "DoubleTap:";

    public static bool IsDoubleTap(string text) =>
        text.StartsWith(DoubleTapPrefix, StringComparison.OrdinalIgnoreCase);

    public static string KeyText(string text) =>
        IsDoubleTap(text) ? text[DoubleTapPrefix.Length..] : text;
}

internal sealed record Combo(int[] Mods, int Key);

/// <summary>One observed input event. Kind is "key", "mouse" or "injected"; Result is "remapped", "consumed" or "passed".</summary>
internal sealed record InputTrace(string Kind, string Key, bool Down, string Mods, string Result, string Output);

internal static class ModKeys
{
    // Unassigned virtual-key codes stand in for wheel notches, which have no real key.
    public const int WheelUp = 0x97, WheelDown = 0x98, WheelLeft = 0x99, WheelRight = 0x9A;
    /// <summary>The MX Master 4 Actions Ring button, which only reaches us over HID++ (see MxMaster).</summary>
    public const int ActionsRing = 0x9B;
    /// <summary>More MX Master 4 controls that only reach us over HID++ (see MxMaster).</summary>
    public const int MxRed = 0x9C, MxButton1 = 0x9D, MxButton2 = 0x9E, ThumbWheelLeft = 0x9F, ThumbWheelRight = 0xE8;

    // Past the range of real keys, so nothing Windows reports can be mistaken for a G button.
    private const int GBase = 0x100, GFirst = 3, GLast = 20;
    /// <summary>A G button of a Logitech mouse, which only reaches us over HID++ (see GMouse).</summary>
    public static int GButton(int number) => GBase + number;
    public static IEnumerable<int> GButtons => Enumerable.Range(GBase + GFirst, GLast - GFirst + 1);

    public static string KeyName(int vk) => vk switch
    {
        >= GBase + GFirst and <= GBase + GLast => $"G{vk - GBase}",
        ActionsRing => "ActionsRing",
        MxRed => "MxRed",
        MxButton1 => "MxButton1",
        MxButton2 => "MxButton2",
        ThumbWheelLeft => "ThumbWheelLeft",
        ThumbWheelRight => "ThumbWheelRight",
        WheelUp => "WheelUp",
        WheelDown => "WheelDown",
        WheelLeft => "WheelLeft",
        WheelRight => "WheelRight",
        0x10 or 0xA0 or 0xA1 => "Shift",
        0x11 or 0xA2 or 0xA3 => "Ctrl",
        0x12 or 0xA4 or 0xA5 => "Alt",
        0x5B or 0x5C => "Win",
        0x2C => "PrintScreen",
        _ => ((Keys)vk).ToString(),
    };

    public static Mod ModOf(int vk) => vk switch
    {
        0x10 or 0xA0 or 0xA1 => Mod.Shift,
        0x11 or 0xA2 or 0xA3 => Mod.Ctrl,
        0x12 or 0xA4 or 0xA5 => Mod.Alt,
        0x5B or 0x5C => Mod.Win,
        _ => Mod.None,
    };

    /// <summary>Every subset of each mask, most modifiers first, so lookups try the most specific trigger first.</summary>
    private static readonly Mod[][] SubsetsByMask = Enumerable.Range(0, 16)
        .Select(mask => Enumerable.Range(0, 16)
            .Where(sub => (sub & mask) == sub)
            .OrderByDescending(sub => BitOperations.PopCount((uint)sub))
            .Select(sub => (Mod)sub)
            .ToArray())
        .ToArray();

    public static Mod[] Subsets(Mod mask) => SubsetsByMask[(int)mask];

    public static string Format(Mod mask)
    {
        var parts = new List<string>(4);
        if (mask.HasFlag(Mod.Ctrl)) parts.Add("Ctrl");
        if (mask.HasFlag(Mod.Shift)) parts.Add("Shift");
        if (mask.HasFlag(Mod.Alt)) parts.Add("Alt");
        if (mask.HasFlag(Mod.Win)) parts.Add("Win");
        return string.Join("+", parts);
    }
}
