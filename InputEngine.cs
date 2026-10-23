using System.Runtime.InteropServices;
using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed record Combo(int[] Mods, int Key);

/// <summary>One observed input event. Kind is "key", "mouse" or "injected"; Result is "remapped", "consumed" or "passed".</summary>
internal sealed record InputTrace(string Kind, string Key, bool Down, string Mods, string Result, string Output);

/// <summary>Low-level keyboard/mouse hooks that swallow mapped inputs and inject replacements.</summary>
internal sealed class InputEngine : IDisposable
{
    // Tags our own injected events so the hooks ignore them.
    private const nuint Marker = 0x4150_4B53;

    private static readonly HashSet<int> ExtendedKeys =
        [0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E, 0x5B, 0x5C, 0x6F, 0x90, 0xA3, 0xA5];

    private readonly HookProc _kbProc;
    private readonly HookProc _msProc;
    private readonly Dictionary<int, Combo> _held = [];
    private Dictionary<int, Combo> _map = [];
    private nint _kbHook;
    private nint _msHook;

    public bool Enabled { get; set; } = true;

    /// <summary>Set only while the live tester is on; must stay cheap and never throw.</summary>
    public Action<InputTrace>? Trace { get; set; }

    public InputEngine()
    {
        _kbProc = KeyboardProc;
        _msProc = MouseProc;
        var module = GetModuleHandle(null);
        _kbHook = SetWindowsHookEx(WH_KEYBOARD_LL, _kbProc, module, 0);
        _msHook = SetWindowsHookEx(WH_MOUSE_LL, _msProc, module, 0);
    }

    public void SetMap(Dictionary<int, Combo> map)
    {
        ReleaseAll();
        _map = map;
    }

    private nint KeyboardProc(int code, nint wParam, nint lParam)
    {
        try
        {
            if (code >= 0)
            {
                var s = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                int msg = (int)wParam;
                bool down = msg is 0x100 or 0x104;
                bool up = msg is 0x101 or 0x105;
                if (s.dwExtraInfo != Marker)
                {
                    if ((down || up) && Handle((int)s.vkCode, down, "key")) return 1;
                }
                else if (down || up)
                {
                    Emit("injected", (int)s.vkCode, down, "passed", "", null);
                }
            }
        }
        catch
        {
            // A throwing hook would disable input system-wide; fall through to the next hook.
        }
        return CallNextHookEx(0, code, wParam, lParam);
    }

    private nint MouseProc(int code, nint wParam, nint lParam)
    {
        try
        {
            if (code >= 0)
            {
                var s = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                int vk = 0;
                bool down = false;
                switch ((int)wParam)
                {
                    case 0x207: vk = 0x04; down = true; break;
                    case 0x208: vk = 0x04; break;
                    case 0x20B: vk = XButton(s.mouseData); down = true; break;
                    case 0x20C: vk = XButton(s.mouseData); break;
                }
                if (vk != 0)
                {
                    if (s.dwExtraInfo != Marker)
                    {
                        if (Handle(vk, down, "mouse")) return 1;
                    }
                    else
                    {
                        Emit("injected", vk, down, "passed", "", null);
                    }
                }
            }
        }
        catch
        {
            // See KeyboardProc.
        }
        return CallNextHookEx(0, code, wParam, lParam);
    }

    private static int XButton(uint mouseData) => ((mouseData >> 16) & 0xFFFF) == 1 ? 0x05 : 0x06;

    private bool Handle(int vk, bool down, string kind)
    {
        // Key-up and repeats for a trigger we already pressed must be consumed even after a profile switch.
        if (_held.TryGetValue(vk, out var held))
        {
            if (down)
            {
                SendKey(held.Key, false);
                Emit(kind, vk, down, "consumed", "repeat of ", held);
            }
            else
            {
                Release(held);
                _held.Remove(vk);
                Emit(kind, vk, down, "consumed", "release of ", held);
            }
            return true;
        }

        if (!down || !Enabled || !_map.TryGetValue(vk, out var combo))
        {
            Emit(kind, vk, down, "passed", down && !Enabled ? "AppKeys disabled" : "", null);
            return false;
        }

        foreach (var mod in combo.Mods) SendKey(mod, false);
        SendKey(combo.Key, false);
        _held[vk] = combo;
        Emit(kind, vk, down, "remapped", "", combo);
        return true;
    }

    private void Emit(string kind, int vk, bool down, string result, string note, Combo? combo)
    {
        if (Trace is not { } trace) return;
        trace(new InputTrace(kind, KeyName(vk), down, HeldModifiers(), result, combo is null ? note : note + Format(combo)));
    }

    private static string Format(Combo combo) =>
        string.Join("+", combo.Mods.Select(KeyName).Append(KeyName(combo.Key)));

    private static string KeyName(int vk) => vk switch
    {
        0x10 or 0xA0 or 0xA1 => "Shift",
        0x11 or 0xA2 or 0xA3 => "Ctrl",
        0x12 or 0xA4 or 0xA5 => "Alt",
        0x5B or 0x5C => "Win",
        _ => ((Keys)vk).ToString(),
    };

    private static string HeldModifiers()
    {
        var held = new List<string>(4);
        if ((GetAsyncKeyState(0x11) & 0x8000) != 0) held.Add("Ctrl");
        if ((GetAsyncKeyState(0x10) & 0x8000) != 0) held.Add("Shift");
        if ((GetAsyncKeyState(0x12) & 0x8000) != 0) held.Add("Alt");
        if ((GetAsyncKeyState(0x5B) & 0x8000) != 0 || (GetAsyncKeyState(0x5C) & 0x8000) != 0) held.Add("Win");
        return string.Join("+", held);
    }

    private static void Release(Combo combo)
    {
        SendKey(combo.Key, true);
        for (int i = combo.Mods.Length - 1; i >= 0; i--) SendKey(combo.Mods[i], true);
    }

    private void ReleaseAll()
    {
        foreach (var combo in _held.Values) Release(combo);
        _held.Clear();
    }

    private static void SendKey(int vk, bool keyUp)
    {
        uint flags = keyUp ? KEYEVENTF_KEYUP : 0;
        if (ExtendedKeys.Contains(vk)) flags |= KEYEVENTF_EXTENDEDKEY;

        var input = new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = (ushort)vk,
                    wScan = (ushort)MapVirtualKey((uint)vk, 0),
                    dwFlags = flags,
                    dwExtraInfo = Marker,
                },
            },
        };
        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    public void Dispose()
    {
        ReleaseAll();
        if (_kbHook != 0) UnhookWindowsHookEx(_kbHook);
        if (_msHook != 0) UnhookWindowsHookEx(_msHook);
        _kbHook = _msHook = 0;
    }
}
