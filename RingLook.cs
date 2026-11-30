namespace AppKeys;

/// <summary>Colors for one ring preset. Mirrored by the .ring-stage[data-style] tokens in Web/css/tokens.css; keep both in sync.</summary>
internal sealed record RingLook(
    Color Top, Color Bottom, int Sheen, Color Edge,
    Color HotTop, Color HotBottom, int HotSheen, Color Accent,
    Color Ink, Color Muted, Color Label, Color Center)
{
    public const string Default = "glass";
    public const string CustomTopDefault = "#7C6CFF";
    public const string CustomBottomDefault = "#38BDF8";
    public const int CustomTransparencyDefault = 15;

    private static Color C(int a, int rgb) => Color.FromArgb(a, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    private static readonly Dictionary<string, RingLook> Presets = new()
    {
        ["glass"] = new(C(95, 0xFFFFFF), C(185, 0x12151C), 70, C(150, 0xFFFFFF), C(200, 0x6A5CF0), C(190, 0x24205A), 120, C(255, 0x7C6CFF),
            C(255, 0xE8EAF0), C(255, 0x8A90A2), C(215, 0x12151C), C(200, 0x12151C)),
        ["solid"] = new(C(255, 0x242936), C(255, 0x181C26), 0, C(255, 0x3A4052), C(255, 0x2A2F40), C(255, 0x1F2430), 0, C(255, 0x7C6CFF),
            C(255, 0xE8EAF0), C(255, 0x8A90A2), C(255, 0x12151C), C(255, 0x181C26)),
        ["light"] = new(C(215, 0xFFFFFF), C(185, 0xE6E9F2), 90, C(170, 0x9AA0B4), C(235, 0xEEEAFF), C(220, 0xC9C2FF), 110, C(255, 0x6A5CF0),
            C(255, 0x1B1F2A), C(255, 0x5A6072), C(235, 0xFFFFFF), C(225, 0xFFFFFF)),
        ["frost"] = new(C(210, 0xE8F1FF), C(175, 0x9FB5D8), 35, C(230, 0xDCE8FF), C(235, 0xFFFFFF), C(210, 0xB8D5FF), 65, C(255, 0x6A5CF0),
            C(255, 0x1B1F2A), C(255, 0x4D5870), C(225, 0xFFFFFF), C(220, 0xE8F1FF)),
    };

    public static bool IsStyle(string? name) => name is "glass" or "solid" or "light" or "frost" or "custom";

    public static RingLook Get(string? name) => name is not null && Presets.TryGetValue(name, out var look) ? look : Presets[Default];

    public static RingLook For(RingConfig config)
    {
        if (config.Style != "custom") return Get(config.Style);
        var top = WithAlpha(ParseColor(config.CustomTop, CustomTopDefault), config.CustomTransparency);
        var bottom = config.CustomGradient ? WithAlpha(ParseColor(config.CustomBottom, CustomBottomDefault), config.CustomTransparency) : top;
        var hotTop = Blend(top, Color.White, 0.18f);
        var hotBottom = Blend(bottom, Color.White, 0.12f);
        var ink = Luminance(top) > 0.62 ? Color.FromArgb(255, 0x1B, 0x1F, 0x2A) : Color.White;
        var muted = Blend(ink, Color.FromArgb(255, 0x8A, 0x90, 0xA2), 0.35f);
        return new(top, bottom, 35, Blend(top, Color.White, 0.35f), hotTop, hotBottom, 65,
            Blend(top, Color.White, 0.35f), ink, muted, Blend(bottom, Color.Black, 0.25f), bottom);
    }

    public static string NormalizeColor(string? value, string fallback) =>
        TryParse(value, out var color) ? $"#{color.R:X2}{color.G:X2}{color.B:X2}" : fallback;

    private static Color ParseColor(string? value, string fallback) => TryParse(value, out var color) ? color : TryParse(fallback, out color) ? color : Color.Black;

    private static bool TryParse(string? value, out Color color)
    {
        color = default;
        if (value is null || value.Length != 7 || value[0] != '#' || !uint.TryParse(value[1..], System.Globalization.NumberStyles.HexNumber, null, out var rgb)) return false;
        color = Color.FromArgb((int)(rgb >> 16) & 0xFF, (int)(rgb >> 8) & 0xFF, (int)rgb & 0xFF);
        return true;
    }

    private static Color WithAlpha(Color color, int transparency) => Color.FromArgb(255 * (100 - Math.Clamp(transparency, 0, 100)) / 100, color);

    private static Color Blend(Color from, Color to, float amount) => Color.FromArgb(from.A, (int)(from.R + (to.R - from.R) * amount), (int)(from.G + (to.G - from.G) * amount), (int)(from.B + (to.B - from.B) * amount));

    private static float Luminance(Color color) => (0.2126f * color.R + 0.7152f * color.G + 0.0722f * color.B) / 255f;
}
