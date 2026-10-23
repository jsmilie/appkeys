namespace AppKeys;

/// <summary>Drops duplicate events that some keyboards and drivers send for one physical press.</summary>
internal sealed class BurstFilter
{
    public const int WindowMs = 30;

    private readonly Dictionary<int, long> _lastDown = [];

    public static bool IsMedia(int vk) => vk is >= 0xA6 and <= 0xB3;

    /// <summary>False when a media key goes down again inside the window of its last accepted down.</summary>
    public bool AcceptMediaDown(int vk)
    {
        long now = Environment.TickCount64;
        if (_lastDown.TryGetValue(vk, out long last) && now - last < WindowMs) return false;
        _lastDown[vk] = now;
        return true;
    }
}
