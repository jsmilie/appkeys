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
}
