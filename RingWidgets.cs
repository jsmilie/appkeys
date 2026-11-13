namespace AppKeys;

/// <summary>A built-in ring widget: the icon it shows right now and what a click does. A slot picks one by id.</summary>
internal sealed record WidgetKind(string Id, Func<string> Icon, Action Click);

internal static class RingWidgets
{
    public const string Mic = "mic", AppKeysEditor = "appkeys";

    /// <summary>Set by the tray app; opens the editor window.</summary>
    public static Action? OpenEditor { get; set; }

    private static readonly Dictionary<string, WidgetKind> Kinds = new()
    {
        [Mic] = new(Mic, () => MicMute.IsMuted() ? "mic-off" : "mic", MicMute.Toggle),
        [AppKeysEditor] = new(AppKeysEditor, () => RingIcons.AppIcon, () => OpenEditor?.Invoke()),
    };

    public static bool IsKnown(string? id) => id is not null && Kinds.ContainsKey(id);

    // Render runs every animation frame and mouse move; reading the live state is a COM call, so reuse it briefly.
    private static readonly Dictionary<string, (long At, string Icon)> Cache = [];
    private const long CacheMs = 250;

    /// <summary>The widget's current state icon, or the slot's own icon chosen for that state (Icons maps a state icon to its replacement).</summary>
    public static string IconOf(RingSlot slot)
    {
        if (slot.Widget is not { } id || !Kinds.TryGetValue(id, out var kind)) return slot.Icon;
        var now = Environment.TickCount64;
        string icon;
        if (Cache.TryGetValue(id, out var hit) && now - hit.At < CacheMs) icon = hit.Icon;
        else
        {
            icon = kind.Icon();
            Cache[id] = (now, icon);
        }
        return slot.Icons is { } custom && custom.TryGetValue(icon, out var own) && own.Length > 0 ? own : icon;
    }

    public static void Click(string id)
    {
        Cache.Remove(id);
        if (Kinds.TryGetValue(id, out var kind)) kind.Click();
    }
}
