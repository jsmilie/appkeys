using System.Runtime.InteropServices;
using static AppKeys.Injector;
using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed class InputEngine : IDisposable
{
    private sealed record Active(Combo Combo, bool Suppressed);

    private readonly HookProc _kbProc;
    private readonly HookProc _msProc;
    private readonly Dictionary<int, Active> _held = [];
    private readonly ModifierState _mods = new();
    private Dictionary<Trigger, Combo> _map = [];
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

    public void SetMap(Dictionary<Trigger, Combo> map)
    {
        ReleaseAll();
        _mods.Reconcile();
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
        try { return Process(vk, down, kind); }
        finally { _mods.Update(vk, down); }
    }

    private bool Process(int vk, bool down, string kind)
    {
        // Key-up and repeats for a trigger we already pressed must be consumed even after a profile switch.
        if (_held.TryGetValue(vk, out var held))
        {
            if (down)
            {
                SendKey(held.Combo.Key, false);
                Emit(kind, vk, down, "consumed", "repeat of ", held.Combo);
            }
            else
            {
                ReleaseActive(vk, held);
                _held.Remove(vk);
                Emit(kind, vk, down, "consumed", "release of ", held.Combo);
            }
            return true;
        }

        if (!down || !Enabled || !TryMatch(vk, out var mods, out var combo))
        {
            Emit(kind, vk, down, "passed", down && !Enabled ? "AppKeys disabled" : "", null);
            return false;
        }

        // A combo trigger hides the modifiers that are part of it; plain triggers let modifiers through.
        bool suppress = mods != Mod.None;
        if (suppress) ReleaseModifiers([.. _mods.HeldKeys().Where(k => k != vk)]);
        foreach (var mod in combo.Mods) SendKey(mod, false);
        SendKey(combo.Key, false);
        _held[vk] = new Active(combo, suppress);
        Emit(kind, vk, down, "remapped", "", combo);
        return true;
    }

    /// <summary>Exact modifier mask first, then the most specific subset, so a plain F22 still fires with Ctrl held.</summary>
    private bool TryMatch(int vk, out Mod matched, out Combo combo)
    {
        foreach (var sub in ModKeys.Subsets(_mods.Mask))
        {
            if (_map.TryGetValue(new Trigger(sub, vk), out combo!))
            {
                matched = sub;
                return true;
            }
        }
        matched = Mod.None;
        combo = null!;
        return false;
    }

    private void ReleaseActive(int vk, Active active)
    {
        Release(active.Combo);
        if (!active.Suppressed) return;
        foreach (var mod in _mods.HeldKeys().Where(k => k != vk)) SendKey(mod, false);
    }

    private void Emit(string kind, int vk, bool down, string result, string note, Combo? combo)
    {
        if (Trace is not { } trace) return;
        trace(new InputTrace(kind, ModKeys.KeyName(vk), down, ModKeys.Format(_mods.Mask), result,
            combo is null ? note : note + Format(combo)));
    }

    private static string Format(Combo combo) =>
        string.Join("+", combo.Mods.Select(ModKeys.KeyName).Append(ModKeys.KeyName(combo.Key)));

    private void ReleaseAll()
    {
        foreach (var (vk, active) in _held) ReleaseActive(vk, active);
        _held.Clear();
    }

    public void Dispose()
    {
        ReleaseAll();
        if (_kbHook != 0) UnhookWindowsHookEx(_kbHook);
        if (_msHook != 0) UnhookWindowsHookEx(_msHook);
        _kbHook = _msHook = 0;
    }
}
