using System.Runtime.InteropServices;
using static AppKeys.Injector;
using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed partial class InputEngine : IDisposable
{
    private sealed record Active(Output Output, bool Suppressed);

    private readonly HookProc _kbProc;
    private readonly HookProc _msProc;
    private readonly Dictionary<int, Active> _held = [];
    private readonly BurstFilter _burst = new();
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

        if (!down || !Enabled || !TryMatch(vk, out var mods, out var output))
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
