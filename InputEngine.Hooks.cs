using System.Runtime.InteropServices;
using static AppKeys.Injector;
using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed partial class InputEngine
{
    private static int s_logged;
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
                    if (MediaCapture is { } capture && s.vkCode is (>= 0xA6 and <= 0xB3) or 0x2C)
                    {
                        if (down) capture(ModKeys.KeyName((int)s.vkCode));
                        return 1;
                    }
                    if (WinCapture is { } winCapture && s.vkCode is 0x5B or 0x5C)
                    {
                        CrashLog.Write($"win capture: vk {s.vkCode:X} down {down}");
                        winCapture((int)s.vkCode, down);
                        return 1;
                    }
                    if (s.vkCode is 0x5B or 0x5C) CrashLog.Write($"win key, no capture: vk {s.vkCode:X} down {down}");
                    if ((down || up) && Handle((int)s.vkCode, down, "key")) return 1;
                }
                else if ((down || up) && s.vkCode != 0xE7)
                {
                    Emit("injected", (int)s.vkCode, down, "passed", "", null);
                }
            }
        }
        catch (Exception ex)
        {
            // A throwing hook would disable input system-wide; fall through to the next hook.
            if (s_logged++ < 5) CrashLog.Write($"keyboard hook threw: {ex}");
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
                // A click outside the ring dismisses it and still reaches the app. Middle and X buttons can be triggers, so they are left to their own mapping.
                if ((int)wParam is 0x201 or 0x204 && s.dwExtraInfo != Marker && RingHost.IsOpen && !RingHost.Contains(new Point(s.x, s.y)))
                    Defer(RingHost.Close);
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

    /// <summary>Feeds a button that never reaches the hooks (the Actions Ring, read over HID++) through the same matching as a key. Call on the UI thread.</summary>
    public void HandleVirtual(int vk, bool down)
    {
        if (down && MediaCapture is { } capture) capture(ModKeys.KeyName(vk));
        else Handle(vk, down, "mouse");
    }

    private static int XButton(uint mouseData) => ((mouseData >> 16) & 0xFFFF) == 1 ? 0x05 : 0x06;
}
