namespace AppKeys;

/// <summary>A built-in ring widget: the icon it shows right now and what a click does. A slot picks one by id. The flag says the slot sits inside a folder.</summary>
internal sealed record WidgetKind(string Id, Func<bool, string> Icon, Action<bool> Click);

internal static class RingWidgets
{
    public const string Mic = "mic", AppKeysEditor = "appkeys", Minimize = "minimize", Lock = "lock", Todo = "todo", RingLook = "ringlook", Battery = "battery", Layer = "layer";

    /// <summary>Set by the tray app; opens the editor window.</summary>
    public static Action? OpenEditor { get; set; }

    /// <summary>Set by the tray app; opens the todo window.</summary>
    public static Action? OpenTodo { get; set; }

    private static readonly Dictionary<string, WidgetKind> Kinds = new()
    {
        [Mic] = new(Mic, _ => MicMute.IsMuted() ? "mic-off" : "mic", _ => MicMute.Toggle()),
        [AppKeysEditor] = new(AppKeysEditor, _ => RingIcons.AppIcon, _ => OpenEditor?.Invoke()),
        [Lock] = new(Lock, _ => "lock", _ => NativeMethods.LockWorkStation()),
        [Todo] = new(Todo, _ => "list-todo", _ => OpenTodo?.Invoke()),
        [RingLook] = new(RingLook, _ => "palette", _ => RingLookForm.Open()),
        [Battery] = new(Battery, _ => BatteryIcon(), _ => { }),
        [Layer] = new(Layer, _ => Layers.Active == Layers.Second ? "layers-2" : "layers", _ => Layers.Flip()),
        // Top level: a click minimizes and the restore choices open as an arc. A folder has no room for that arc, so there it restores the newest window.
        [Minimize] = new(Minimize, inFolder => inFolder && MinimizedWindows.Valid() is [{ } next, ..] ? RingIcons.ExePrefix + next.Exe : "minimize",
            inFolder =>
            {
                if (inFolder && MinimizedWindows.Valid() is [{ } next, ..]) MinimizedWindows.Restore(next);
                else MinimizedWindows.Minimize();
            }),
    };

    public static bool IsKnown(string? id) => id is not null && Kinds.ContainsKey(id);

    /// <summary>The battery widget has nothing to show without a mouse, so the ring leaves it out.</summary>
    public static bool Hidden(RingSlot slot) => slot.Widget == Battery && BatteryMonitor.Mice.Count == 0;

    /// <summary>Text drawn under the widget's icon, or null for widgets that have none.</summary>
    public static string? BadgeOf(RingSlot slot) =>
        slot.Widget == Battery && BatteryMonitor.Mice is [{ } lowest, ..] ? $"{lowest.Percent}%" : null;

    private static string BatteryIcon() => BatteryMonitor.Mice switch
    {
        [] => "battery",
        [{ Charging: true }, ..] => "battery-charging",
        [{ Percent: <= BatteryMonitor.LowPercent }, ..] => "battery-warning",
        [{ Percent: < 35 }, ..] => "battery-low",
        [{ Percent: < 70 }, ..] => "battery-medium",
        _ => "battery-full",
    };

    // Render runs every animation frame and mouse move; reading the live state is a COM call, so reuse it briefly.
    private static readonly Dictionary<string, (long At, string Icon)> Cache = [];
    private const long CacheMs = 250;

    /// <summary>The widget's current state icon, or the slot's own icon chosen for that state (Icons maps a state icon to its replacement).</summary>
    public static string IconOf(RingSlot slot)
    {
        if (slot.Widget is not { } id || !Kinds.TryGetValue(id, out var kind)) return slot.Icon;
        var now = Environment.TickCount64;
        var key = CacheKey(id, slot.InFolder);
        string icon;
        if (Cache.TryGetValue(key, out var hit) && now - hit.At < CacheMs) icon = hit.Icon;
        else
        {
            icon = kind.Icon(slot.InFolder);
            Cache[key] = (now, icon);
        }
        return slot.Icons is { } custom && custom.TryGetValue(icon, out var own) && own.Length > 0 ? own : icon;
    }

    public static void Click(string id, bool inFolder)
    {
        Cache.Remove(CacheKey(id, inFolder));
        if (Kinds.TryGetValue(id, out var kind)) kind.Click(inFolder);
    }

    private static string CacheKey(string id, bool inFolder) => inFolder ? id + "/folder" : id;
}
