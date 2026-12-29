using System.Runtime.InteropServices;
using static AppKeys.Injector;
using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed partial class InputEngine : IDisposable
{
    public const int DefaultDoubleTapWindow = 250;
    public const int MinDoubleTapWindow = 100;
    public const int MaxDoubleTapWindow = 1000;

    private sealed record Active(Output Output, bool Suppressed);
    private sealed class PendingTap(int vk, Mod mods, Output? single, Output doubleTap)
    {
        public int Vk { get; } = vk;
        public Mod Mods { get; } = mods;
        public Output? Single { get; } = single;
        public Output DoubleTap { get; } = doubleTap;
        public bool Released { get; set; }
        public bool SecondDown { get; set; }
        public System.Threading.Timer? Timer { get; set; }
    }

    private readonly HookProc _kbProc;
    private readonly HookProc _msProc;
    private readonly Dictionary<int, Active> _held = [];
    private readonly Dictionary<int, PendingTap> _pending = [];
    private readonly BurstFilter _burst = new();
    private readonly SynchronizationContext _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
    private readonly ModifierState _mods = new();
    private Dictionary<Trigger, Output> _map = [];
    private nint _kbHook;
    private nint _msHook;
    private int _doubleTapWindow = DefaultDoubleTapWindow;

    public int DoubleTapWindow
    {
        get => _doubleTapWindow;
        set => _doubleTapWindow = Math.Clamp(value, MinDoubleTapWindow, MaxDoubleTapWindow);
    }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            if (!value)
            {
                CancelPending();
                StopMacros();
            }
        }
    }
    private bool _enabled = true;

    /// <summary>Set only while the live tester is on; must stay cheap and never throw.</summary>
    public Action<InputTrace>? Trace { get; set; }

    /// <summary>Set while the editor is capturing a key. WebView2 never sees browser and media keys, so the hook reports and swallows them.</summary>
    public Action<string>? MediaCapture { get; set; }
    /// <summary>While set, Win key presses are swallowed so Start never opens; the editor gets (vk, down) instead.</summary>
    public Action<int, bool>? WinCapture { get; set; }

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
        CancelPending();
        ReleaseAll();
        StopMacros();
        _mods.Reconcile();
        Install(map);
    }

    /// <summary>Replaces the map for a layer change. Unlike <see cref="SetMap"/> it leaves held triggers and running macros alone, because the macro that switches the layer is still running.</summary>
    public void SwapMap(Dictionary<Trigger, Output> map) => Install(map);

    private void Install(Dictionary<Trigger, Output> map)
    {
        _map = map;
        foreach (var output in map.Values.Distinct())
            output.Log = text => Trace?.Invoke(new InputTrace("macro", "", true, "", "block", text));
    }

    // Toggle macros keep running after their trigger is released, so they are not in _held.
    private void StopMacros()
    {
        foreach (var output in _map.Values.Distinct()) output.Stop();
    }

    private bool Handle(int vk, bool down, string kind)
    {
        try { return Process(vk, down, kind); }
        finally { _mods.Update(vk, down); }
    }

    private bool Process(int vk, bool down, string kind)
    {
        if (Enabled && !_burst.Accept(vk, down))
        {
            Emit(kind, vk, down, "consumed", "duplicate burst", null);
            return true;
        }

        if (kind == "key" && _pending.TryGetValue(vk, out var pending))
            return HandlePending(vk, down, pending);

        // Another key while a double-tap trigger is pending means it was a combo (Win+P), not a gesture.
        if (kind == "key" && down && _pending.Count > 0 && Enabled)
        {
            var aborted = _pending.Values.ToArray();
            CancelPending();
            Defer(() =>
            {
                foreach (var p in aborted)
                {
                    SendKey(p.Vk, false);
                    if (p.Released) SendKey(p.Vk, true);
                }
                SendKey(vk, false);
            });
            Emit(kind, vk, down, "consumed", "double-tap aborted, replayed", null);
            return true;
        }

        if (Enabled && kind == "key" && down && KeyParser.IsKeyboardKey(vk) && !_held.ContainsKey(vk) &&
            TryMatch(vk, doubleTap: true, out _, out var doubleOutput))
        {
            TryMatch(vk, doubleTap: false, out _, out var singleOutput);
            _pending[vk] = new PendingTap(vk, _mods.Mask, singleOutput, doubleOutput);
            return true;
        }

        // Key-up and repeats for a trigger we already pressed must be consumed even after a profile switch.
        if (vk == 0x1B && RingHost.IsOpen && !_held.ContainsKey(vk))
        {
            if (down) Defer(RingHost.Close);
            return down;
        }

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

        if (!down || !Enabled || !TryMatch(vk, doubleTap: false, out var mods, out var output))
        {
            Emit(kind, vk, down, "passed", down && !Enabled ? "AppKeys disabled" : "", null);
            return false;
        }

        if (output.Throttle is { } throttle && Throttle.IsWheelTrigger(vk) && !throttle.Allow())
        {
            Emit(kind, vk, down, "consumed", "sensitivity: ", output);
            return true;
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
    private bool HandlePending(int vk, bool down, PendingTap pending)
    {
        if (!down)
        {
            if (pending.SecondDown)
            {
                _pending.Remove(vk);
                pending.Timer?.Dispose();
                Defer(() => Fire(pending.DoubleTap));
            }
            else
            {
                pending.Released = true;
                pending.Timer = new System.Threading.Timer(_ => Defer(() => ExpirePending(pending)), null, DoubleTapWindow, Timeout.Infinite);
            }
            return true;
        }

        if (pending.Released && !pending.SecondDown && _mods.Mask == pending.Mods)
        {
            pending.SecondDown = true;
            pending.Timer?.Dispose();
        }
        return true;
    }

    private void ExpirePending(PendingTap pending)
    {
        if (!_pending.Remove(pending.Vk) || pending.SecondDown) return;
        pending.Timer?.Dispose();
        if (pending.Single is { } single) Fire(single);
        else
        {
            SendKey(pending.Vk, false);
            SendKey(pending.Vk, true);
        }
    }

    private static void Fire(Output output)
    {
        output.Down();
        output.Up(static () => { });
    }

    private void CancelPending()
    {
        foreach (var pending in _pending.Values) pending.Timer?.Dispose();
        _pending.Clear();
    }

    private bool TryMatch(int vk, bool doubleTap, out Mod matched, out Output output)
    {
        foreach (var sub in ModKeys.Subsets(_mods.Mask))
        {
            if (_map.TryGetValue(new Trigger(sub, vk, doubleTap), out output!))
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
        CancelPending();
        StopMacros();
        if (_kbHook != 0) UnhookWindowsHookEx(_kbHook);
        if (_msHook != 0) UnhookWindowsHookEx(_msHook);
        _kbHook = _msHook = 0;
    }
}
