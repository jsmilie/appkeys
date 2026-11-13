namespace AppKeys;

/// <summary>Colors for one ring preset. Mirrored by the .ring-stage[data-style] tokens in Web/css/tokens.css; keep both in sync.</summary>
internal sealed record RingLook(
    Color Top, Color Bottom, int Sheen, Color Edge,
    Color HotTop, Color HotBottom, int HotSheen, Color Accent,
    Color Ink, Color Muted, Color Label, Color Center)
{
    public const string Default = "glass";

    private static Color C(int a, int rgb) => Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    private static readonly Dictionary<string, RingLook> Presets = new()
    {
        ["glass"] = new(C(95, 0xFFFFFF), C(185, 0x12151C), 70, C(150, 0xFFFFFF), C(200, 0x6A5CF0), C(190, 0x24205A), 120, C(255, 0x7C6CFF),
            C(255, 0xE8EAF0), C(255, 0x8A90A2), C(215, 0x12151C), C(200, 0x12151C)),
        ["solid"] = new(C(255, 0x242936), C(255, 0x181C26), 0, C(255, 0x3A4052), C(255, 0x2A2F40), C(255, 0x1F2430), 0, C(255, 0x7C6CFF),
            C(255, 0xE8EAF0), C(255, 0x8A90A2), C(255, 0x12151C), C(255, 0x181C26)),
        ["light"] = new(C(215, 0xFFFFFF), C(185, 0xE6E9F2), 90, C(170, 0x9AA0B4), C(235, 0xEEEAFF), C(220, 0xC9C2FF), 110, C(255, 0x6A5CF0),
            C(255, 0x1B1F2A), C(255, 0x5A6072), C(235, 0xFFFFFF), C(225, 0xFFFFFF)),
        ["violet"] = new(C(150, 0x9A8CFF), C(200, 0x2A2270), 80, C(170, 0xC8BEFF), C(230, 0xA89CFF), C(220, 0x3A2E90), 130, C(255, 0xB4A9FF),
            C(255, 0xF4F2FF), C(255, 0xC8C2F0), C(220, 0x1E1A4A), C(210, 0x2A2270)),
    };

    public static bool IsPreset(string? name) => name is not null && Presets.ContainsKey(name);

    public static RingLook Get(string? name) => name is not null && Presets.TryGetValue(name, out var look) ? look : Presets[Default];
}
