using System.Runtime.InteropServices;
using static AppKeys.NativeMethods;

namespace AppKeys;

/// <summary>Sends synthetic key events tagged with <see cref="Marker"/> so the hooks ignore them.</summary>
internal static class Injector
{
    // Tags our own injected events so the hooks ignore them. Do not drop it: it prevents feedback loops.
    internal const nuint Marker = 0x4150_4B53;

    // VK_OEM_RESET is unassigned; tapping it cancels Alt and Win menu activation.
    private const int UnassignedKey = 0xE8;

    private static readonly HashSet<int> ExtendedKeys =
        [0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E, 0x5B, 0x5C, 0x6F, 0x90, 0xA3, 0xA5];

    internal static void Release(Combo combo)
    {
        SendKey(combo.Key, true);
        for (int i = combo.Mods.Length - 1; i >= 0; i--) SendKey(combo.Mods[i], true);
    }

    /// <summary>Releases physically held modifiers. Alt or Win released alone would open a menu, so a dummy key goes first.</summary>
    internal static void ReleaseModifiers(int[] vks)
    {
        if (vks.Length == 0) return;
        if (vks.Any(vk => ModKeys.ModOf(vk) is Mod.Alt or Mod.Win))
        {
            SendKey(UnassignedKey, false);
            SendKey(UnassignedKey, true);
        }
        foreach (var vk in vks) SendKey(vk, true);
    }

    internal static void SendKey(int vk, bool keyUp) => Send([KeyInput(vk, keyUp)]);

    private static readonly Dictionary<string, (uint Down, uint Up, uint Data)> Buttons = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Left"] = (0x0002, 0x0004, 0), ["Right"] = (0x0008, 0x0010, 0), ["MButton"] = (0x0020, 0x0040, 0),
        ["XButton1"] = (0x0080, 0x0100, 1), ["XButton2"] = (0x0080, 0x0100, 2),
    };

    internal static bool IsButton(string name) => Buttons.ContainsKey(name);

    internal static void SendButton(string name, bool release)
    {
        if (!Buttons.TryGetValue(name, out var b)) return;
        Send([Make(new MOUSEINPUT { dwFlags = release ? b.Up : b.Down, mouseData = b.Data, dwExtraInfo = Marker })]);
    }

    private const uint WheelV = 0x0800, WheelH = 0x1000, NotchDelta = 120;

    internal static bool IsWheelDirection(string name) => name.ToLowerInvariant() is "up" or "down" or "left" or "right";

    /// <summary>Scrolls by whole notches. Up and right are positive. Modifiers are held around the scroll and released after.</summary>
    internal static void SendWheel(string direction, int notches, int[] mods)
    {
        bool horizontal = direction.Equals("left", StringComparison.OrdinalIgnoreCase) || direction.Equals("right", StringComparison.OrdinalIgnoreCase);
        bool positive = direction.Equals("up", StringComparison.OrdinalIgnoreCase) || direction.Equals("right", StringComparison.OrdinalIgnoreCase);
        uint data = unchecked((uint)(positive ? (int)NotchDelta : -(int)NotchDelta));
        foreach (var mod in mods) SendKey(mod, false);
        var wheel = Make(new MOUSEINPUT { dwFlags = horizontal ? WheelH : WheelV, mouseData = data, dwExtraInfo = Marker });
        for (int i = 0; i < notches; i++) Send([wheel]);
        ReleaseModifiers([.. mods.Reverse()]);
    }

    /// <summary>Splits text into small pieces for pacing. Newlines are normalized and surrogate pairs stay together.</summary>
    internal static IEnumerable<string> TextChunks(string text, int size = 1)
    {
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        for (int i = 0; i < text.Length;)
        {
            int len = Math.Min(size, text.Length - i);
            if (len < text.Length - i && char.IsHighSurrogate(text[i + len - 1])) len++;
            yield return text.Substring(i, len);
            i += len;
        }
    }

    /// <summary>Types text as Unicode packets in one batch. Newlines become Enter.</summary>
    internal static void SendText(string text)
    {
        var inputs = new List<INPUT>(text.Length * 2);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                inputs.Add(KeyInput(0x0D, false));
                inputs.Add(KeyInput(0x0D, true));
                continue;
            }
            inputs.Add(UnicodeInput(c, false));
            inputs.Add(UnicodeInput(c, true));
        }
        if (inputs.Count > 0) Send([.. inputs]);
    }

    private static void Send(INPUT[] inputs) => SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());

    private static INPUT KeyInput(int vk, bool keyUp)
    {
        uint flags = keyUp ? KEYEVENTF_KEYUP : 0;
        if (ExtendedKeys.Contains(vk)) flags |= KEYEVENTF_EXTENDEDKEY;
        return Make(new KEYBDINPUT { wVk = (ushort)vk, wScan = (ushort)MapVirtualKey((uint)vk, 0), dwFlags = flags, dwExtraInfo = Marker });
    }

    private static INPUT UnicodeInput(char c, bool keyUp) =>
        Make(new KEYBDINPUT { wScan = c, dwFlags = KEYEVENTF_UNICODE | (keyUp ? KEYEVENTF_KEYUP : 0), dwExtraInfo = Marker });

    private static INPUT Make(KEYBDINPUT ki) => new() { type = INPUT_KEYBOARD, u = new InputUnion { ki = ki } };

    private static INPUT Make(MOUSEINPUT mi) => new() { type = INPUT_MOUSE, u = new InputUnion { mi = mi } };
}
