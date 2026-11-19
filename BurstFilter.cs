namespace AppKeys;

/// <summary>Drops duplicate events that some keyboards and drivers send for one physical press.</summary>
internal sealed class BurstFilter
{
    public const int WindowMs = 30;

    private readonly Dictionary<int, (long Tick, bool Down)> _last = [];

    // A wheel notch is sent as a down and up in one go, and a fast spin legitimately arrives inside the window.
    private static bool Applies(int vk) => vk is < ModKeys.WheelUp or > ModKeys.WheelRight;

    /// <summary>
    /// False when the event repeats the key's previous event (down after down, up after up) inside the window.
    /// Real auto-repeat is 33 ms or slower, and a down-up-down sequence is never treated as a duplicate.
    /// Rejected events do not update the state, so a stream of duplicates cannot extend the window.
    /// </summary>
    public bool Accept(int vk, bool down)
    {
        if (!Applies(vk)) return true;
        long now = Environment.TickCount64;
        if (_last.TryGetValue(vk, out var last) && last.Down == down && now - last.Tick < WindowMs) return false;
        _last[vk] = (now, down);
        return true;
    }
}
