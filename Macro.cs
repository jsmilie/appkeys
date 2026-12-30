namespace AppKeys;

/// <summary>One block in a macro. Value is a key or combo, text, milliseconds, a mouse button, a wheel direction or an exe path (env vars allowed), depending on Type. Amount applies to wheel, haptic and DPI blocks only; Args to app blocks only.</summary>
internal sealed record MacroAction(string Type, string Value, int? Delay = null, int? Amount = null, string? Args = null);

/// <summary>Cooldown (ms) and Every (ticks per fire) slow a wheel-type trigger; 0 and 1 leave it unchanged.</summary>
internal sealed record MacroDef(string Mode, List<MacroAction> Actions, int Cooldown = 0, int Every = 1);

internal static class MacroTypes
{
    public const string Tap = "tap", Down = "down", Up = "up", Text = "text", Delay = "delay", Click = "click", Wheel = "wheel", App = "app", Ring = "ring", Haptic = "haptic", Widget = "widget",     Layer = "layer", Indicator = "indicator", Dpi = "dpi";
    public const string Once = "once", Hold = "hold", Toggle = "toggle";
    public const int DefaultDelay = 50;
    public const int MaxText = 225;
    public const int MaxLabel = 60;
    public const int MaxWheel = 100;
    public const int MaxPath = 260;
    public const int MaxArgs = 1000;
    public const int MaxWaveform = 14;
    public const int DefaultHapticLevel = 50;
}

/// <summary>Turns the pre-macro Map and Types fields into macros so existing profiles keep working.</summary>
internal static class MacroMigration
{
    public static void Apply(Config config)
    {
        Move(config.Global, config.GlobalTypes, config.GlobalMacros);
        foreach (var p in config.Profiles) Move(p.Map, p.Types, p.Macros);
    }

    private static void Move(Dictionary<string, string> map, Dictionary<string, string> types, Dictionary<string, MacroDef> macros)
    {
        var migrated = new Dictionary<string, MacroDef>();
        foreach (var (from, to) in map)
        {
            var type = types.TryGetValue(from, out var t) && t == MacroTypes.Text ? MacroTypes.Text : MacroTypes.Tap;
            migrated[from] = new MacroDef(MacroTypes.Once, [new MacroAction(type, to)]);
        }
        foreach (var (from, def) in macros) migrated[from] = def;
        macros.Clear();
        foreach (var (from, def) in migrated) macros[from] = def;
        map.Clear();
        types.Clear();
    }
}
