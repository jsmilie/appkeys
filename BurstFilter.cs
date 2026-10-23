namespace AppKeys;

/// <summary>Drops duplicate events that some keyboards and drivers send for one physical press.</summary>
internal sealed class BurstFilter
{
    public const int WindowMs = 30;

    private readonly Dictionary<int, long> _lastDown = [];
    private readonly Dictionary<int, long> _lastRelease = [];

    // A wheel notch is sent as a down and up in one go, and a fast spin legitimately arrives inside the window.
    private static bool Applies(int vk) => vk is < ModKeys.WheelUp or > ModKeys.WheelRight;

    /// <summary>False when the key goes down again inside the window of its last accepted down. Real auto-repeat is slower.</summary>
    public bool AcceptDown(int vk)
    {
        if (!Applies(vk)) return true;
        long now = Environment.TickCount64;
        if (_lastDown.TryGetValue(vk, out long last) && now - last < WindowMs) return false;
        _lastDown[vk] = now;
        return true;
    }

    public void NoteRelease(int vk)
    {
        if (Applies(vk)) _lastRelease[vk] = Environment.TickCount64;
    }

    /// <summary>True for an up that follows a release we already handled. Other stray ups are left alone so no key sticks.</summary>
    public bool IsDuplicateRelease(int vk) =>
        Applies(vk) && _lastRelease.TryGetValue(vk, out long last) && Environment.TickCount64 - last < WindowMs;
}
