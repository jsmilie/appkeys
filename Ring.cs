namespace AppKeys;

/// <summary>One ring position. In a profile, Blank hides the global slot at the same position. A Folder has Children (one level, no folders inside) instead of a Macro. A Widget slot (an id from RingWidgets) has neither and draws its own icon.</summary>
internal sealed record RingSlot(int Pos, string Label, string Icon, MacroDef? Macro, bool Blank = false, bool Folder = false, List<RingSlot>? Children = null, string? Widget = null, Dictionary<string, string>? Icons = null,
    [property: System.Text.Json.Serialization.JsonIgnore] bool InFolder = false)
{
    public string ShownIcon() => RingWidgets.IconOf(this);
}

/// <summary>Saved location of one node in the Free layout, in device-independent pixels from the ring center.</summary>
internal sealed record RingPoint(double X, double Y);

internal sealed class RingConfig
{
    public string Layout { get; set; } = RingLayout.Circle;
    /// <summary>Look preset name; see RingLook.</summary>
    public string Style { get; set; } = RingLook.Default;
    public bool Compact { get; set; }
    public string CustomTop { get; set; } = RingLook.CustomTopDefault;
    public string CustomBottom { get; set; } = RingLook.CustomBottomDefault;
    public bool CustomGradient { get; set; } = true;
    public int CustomTransparency { get; set; } = RingLook.CustomTransparencyDefault;
    /// <summary>Whether the ring springs open from the center.</summary>
    public bool Motion { get; set; } = true;
    /// <summary>Whether hovering a node pulses the MX Master 4, with the waveform and intensity to use.</summary>
    public bool Haptics { get; set; } = true;
    public int HapticWave { get; set; } = 1;
    public int HapticLevel { get; set; } = MacroTypes.DefaultHapticLevel;
    /// <summary>Filled global positions. Only the global ring decides which of the positions exist.</summary>
    public List<RingSlot> Slots { get; set; } = [];
    /// <summary>Per-position coordinates used only by the Free layout; missing entries start on the circle.</summary>
    public List<RingPoint> Points { get; set; } = [];
}

/// <summary>What the live ring shows for the active profile: the global layout with profile overrides applied.</summary>
internal sealed record RingView(string Layout, List<RingPoint> Points, RingSlot?[] Slots, string Style = RingLook.Default, bool Motion = true,
    bool Haptics = false, int HapticWave = 1, int HapticLevel = MacroTypes.DefaultHapticLevel, bool Compact = false,
    string CustomTop = RingLook.CustomTopDefault, string CustomBottom = RingLook.CustomBottomDefault,
    bool CustomGradient = true, int CustomTransparency = RingLook.CustomTransparencyDefault)
{
    public static readonly RingView Empty = new(RingLayout.Circle, [], new RingSlot?[RingLayout.Count]);

    public static RingView Resolve(RingConfig global, Profile? profile)
    {
        var slots = new RingSlot?[RingLayout.Count];
        foreach (var g in global.Slots)
        {
            if (g.Pos is < 0 or >= RingLayout.Count) continue;
            var over = profile?.Ring.FirstOrDefault(o => o.Pos == g.Pos);
            slots[g.Pos] = over is null ? g : over.Blank ? null : over;
        }
        return new RingView(global.Layout, global.Points, slots, global.Style, global.Motion, global.Haptics, global.HapticWave,
            global.HapticLevel, global.Compact, global.CustomTop, global.CustomBottom, global.CustomGradient, global.CustomTransparency);
    }
}
