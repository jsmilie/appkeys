namespace AppKeys;

/// <summary>Slows a wheel-type trigger: at most one fire per cooldown, and one fire per Every ticks. Dropped ticks do not count toward Every.</summary>
internal sealed class Throttle(int cooldownMs, int every)
{
    public const int MaxCooldown = 2000, MaxEvery = 20;
    private const long IdleResetMs = 1000;

    private long _lastFire = long.MinValue / 2, _lastTick = long.MinValue / 2;
    private int _count;

    public static bool IsWheelTrigger(int vk) => vk is >= ModKeys.WheelUp and <= ModKeys.WheelRight or ModKeys.ThumbWheelLeft or ModKeys.ThumbWheelRight;

    public bool Allow()
    {
        var now = Environment.TickCount64;
        if (now - _lastFire < cooldownMs) return false;
        // A pause between scrolls starts the divider over so the first tick of a new scroll is not lost to a stale count.
        if (now - _lastTick > IdleResetMs) _count = 0;
        _lastTick = now;
        if (every > 1 && ++_count < every) return false;
        _count = 0;
        _lastFire = now;
        return true;
    }
}
