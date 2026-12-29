namespace AppKeys;

/// <summary>Which mapping layer is active. One value for the whole app: keys, the tray menu and the editor all set it. Not persisted; every launch starts on layer 1.</summary>
internal static class Layers
{
    public const int Base = 1, Second = 2;

    public static int Active { get; private set; } = Base;

    /// <summary>Raised on the thread that called <see cref="Set"/> (the UI thread) after the active layer changed.</summary>
    public static event Action? Changed;

    public static void Set(int layer)
    {
        layer = layer == Second ? Second : Base;
        if (layer == Active) return;
        Active = layer;
        Changed?.Invoke();
    }

    public static void Flip() => Set(Active == Second ? Base : Second);
}
