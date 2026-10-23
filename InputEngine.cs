using System.Runtime.InteropServices;
using static AppKeys.Injector;
using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed class InputEngine : IDisposable
{
    private sealed record Active(Output Output, bool Suppressed);

    private readonly HookProc _kbProc;
    private readonly HookProc _msProc;
    private readonly Dictionary<int, Active> _held = [];
    private readonly Dictionary<int, long> _lastMediaDown = [];
    private const int MediaDebounceMs = 30;
    private readonly SynchronizationContext _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
    private readonly ModifierState _mods = new();
    private Dictionary<Trigger, Output> _map = [];
    private nint _kbHook;
    private nint _msHook;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            if (!value) StopMacros();
        }
    }
    private bool _enabled = true;

    /// <summary>Set only while the live tester is on; must stay cheap and never throw.</summary>
    public Action<InputTrace>? Trace { get; set; }

    /// <summary>Set while the editor is capturing a key. WebView2 never sees browser and media keys, so the hook reports and swallows them.</summary>
    public Action<string>? MediaCapture { get; set; }

    public InputEngine()
    {
        _kbProc = KeyboardProc;
        _msProc = MouseProc;
        var module = GetModuleHandle(null);
        _kbHook = SetWindowsHookEx(WH_KEYBOARD_LL, _kbProc, module, 0);
        _msHook = SetWindowsHookEx(WH_MOUSE_LL, _msProc, module, 0);
    }

    public void SetMap(Dictionary<Trigger, Output> map)
    {
        ReleaseAll();
        StopMacros();
        _mods.Reconcile();
        _map = map;
        foreach (var output in map.Values.Distinct())
            output.Log = text => Trace?.Invoke(new InputTrace("macro", "", true, "", "block", text));
    }

    // Toggle macros keep running after their trigger is released, so they are not in _held.
    private void StopMacros()
    {
        foreach (var output in _map.Values.Distinct()) output.Stop();
    }

    private nint KeyboardProc(int code, nint wParam, nint lParam)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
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
                    if (MediaCapture is { } capture && s.vkCode is >= 0xA6 and <= 0xB3)
                    {
                        if (down) capture(ModKeys.KeyName((int)s.vkCode));
                        return 1;
                    }
                    if ((down || up) && Handle((int)s.vkCode, down, "key")) return 1;
                }
                else if ((down || up) && s.vkCode != 0xE7)
                {
                    Emit("injected", (int)s.vkCode, down, "passed", "", null);
                }
            }
        }
        catch
        {
            // A throwing hook would disable input system-wide; fall through to the next hook.
        }
        finally
        {
            WatchSlow("keyboard", started);
        }
        return CallNextHookEx(0, code, wParam, lParam);
    }

    private nint MouseProc(int code, nint wParam, nint lParam)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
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
                    case 0x20A or 0x20E when s.dwExtraInfo != Marker:
                        if (HandleWheel((int)wParam == 0x20A, (short)(s.mouseData >> 16))) return 1;
                        break;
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
        finally
        {
            WatchSlow("mouse", started);
        }
        return CallNextHookEx(0, code, wParam, lParam);
    }

    // Windows silently drops a low-level hook whose callback exceeds its timeout, so slow calls are worth a log line.
    private static void WatchSlow(string hook, long started)
    {
        var ms = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (ms > 50) CrashLog.Write($"slow {hook} hook callback: {ms:F0} ms");
    }

    /// <summary>A notch has no release, so a matched trigger is pressed and released at once.</summary>
    private bool HandleWheel(bool vertical, int delta)
    {
        if (delta == 0) return false;
        int vk = vertical ? (delta > 0 ? ModKeys.WheelUp : ModKeys.WheelDown) : (delta > 0 ? ModKeys.WheelRight : ModKeys.WheelLeft);
        if (!Handle(vk, true, "mouse")) return false;
        Handle(vk, false, "mouse");
        return true;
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
                Defer(held.Output.Repeat);
                Emit(kind, vk, down, "consumed", "repeat of ", held.Output);
            }
            else
            {
                Defer(() => Finish(vk, held, fire: true));
                _held.Remove(vk);
                Emit(kind, vk, down, "consumed", "release of ", held.Output);
            }
            return true;
        }

        // Media keys come in bursts with duplicate key-ups, and the shell acts on a stray up.
        if (!down && Enabled && vk is >= 0xA6 and <= 0xB3 && _map.Keys.Any(t => t.Key == vk))
        {
            Emit(kind, vk, down, "consumed", "stray release", null);
            return true;
        }

        if (!down || !Enabled || !TryMatch(vk, out var mods, out var output))
        {
            Emit(kind, vk, down, "passed", down && !Enabled ? "AppKeys disabled" : "", null);
            return false;
        }

        if (vk is >= 0xA6 and <= 0xB3)
        {
            long now = Environment.TickCount64;
            if (_lastMediaDown.TryGetValue(vk, out long last) && now - last < MediaDebounceMs)
            {
                Emit(kind, vk, down, "consumed", "duplicate burst", null);
                return true;
            }
            _lastMediaDown[vk] = now;
        }

        // Combo triggers hide the modifiers that are part of them; text outputs hide all modifiers so they never become shortcuts.
        bool suppress = mods != Mod.None || output.HidesModifiers;
        int[] toRelease = suppress ? [.. _mods.HeldKeys().Where(k => k != vk)] : [];
        Defer(() =>
        {
            if (suppress) ReleaseModifiers(toRelease);
            output.Down();
        });
        _held[vk] = new Active(output, suppress);
        Emit(kind, vk, down, "remapped", "", output);
        return true;
    }

    // SendInput inside a hook callback re-enters our own hooks and stalls until Windows times the hook out and lets the original key through.
    private void Defer(Action action) => _ui.Post(_ =>
    {
        try { action(); }
        catch (Exception ex) { CrashLog.Write($"deferred output failed: {ex}"); }
    }, null);

    /// <summary>Exact modifier mask first, then the most specific subset, so a plain F22 still fires with Ctrl held.</summary>
    private bool TryMatch(int vk, out Mod matched, out Output output)
    {
        foreach (var sub in ModKeys.Subsets(_mods.Mask))
        {
            if (_map.TryGetValue(new Trigger(sub, vk), out output!))
            {
                matched = sub;
                return true;
            }
        }
        matched = Mod.None;
        output = null!;
        return false;
    }

    private void Finish(int vk, Active active, bool fire)
    {
        void Restore()
        {
            if (!active.Suppressed) return;
            foreach (var mod in _mods.HeldKeys().Where(k => k != vk)) SendKey(mod, false);
        }

        if (fire)
        {
            active.Output.Up(Restore);
            return;
        }
        active.Output.Cancel();
        Restore();
    }

    private void Emit(string kind, int vk, bool down, string result, string note, Output? output)
    {
        if (Trace is not { } trace) return;
        // Mask may already include the key being reported (modifier up), which showed as Ctrl+Ctrl.
        var mods = _mods.Mask & ~ModKeys.ModOf(vk);
        trace(new InputTrace(kind, ModKeys.KeyName(vk), down, ModKeys.Format(mods), result,
            output is null ? note : note + output.Describe()));
    }

    private void ReleaseAll()
    {
        foreach (var (vk, active) in _held) Finish(vk, active, fire: false);
        _held.Clear();
    }

    public void Dispose()
    {
        if (_kbHook == 0 && _msHook == 0) return;
        ReleaseAll();
        StopMacros();
        if (_kbHook != 0) UnhookWindowsHookEx(_kbHook);
        if (_msHook != 0) UnhookWindowsHookEx(_msHook);
        _kbHook = _msHook = 0;
    }
}
