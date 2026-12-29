namespace AppKeys;

/// <summary>What the macro pad's screen shows. The same for every profile.</summary>
internal sealed record PadOptions(bool ShowKey = true, bool ShowAction = false, bool ShowProfile = true, bool Alerts = true,
    string Animation = PadOptions.Ripple, string Idle = PadOptions.Status,
    string Cycle1 = PadOptions.Status, string Cycle2 = PadOptions.Clock, string Cycle3 = PadOptions.Critter, int CycleSeconds = PadOptions.DefaultCycle)
{
    public const string None = "none", Ripple = "ripple", Burst = "burst", Slide = "slide", Sparkle = "sparkle", Random = "random";
    /// <summary>Both a key animation and an idle screen.</summary>
    public const string Critter = "critter";
    public const string Status = "status", Keys = "keys", Clock = "clock", Battery = "battery", Blank = "blank";
    /// <summary>Takes turns between the three Cycle screens.</summary>
    public const string Cycle = "cycle";
    public const int DefaultCycle = 10, MinCycle = 2, MaxCycle = 600;

    public PadOptions Clean() => this with
    {
        Animation = Animation is None or Ripple or Burst or Slide or Sparkle or Random or Critter ? Animation : Ripple,
        Idle = Idle is Blank or Cycle || IsScreen(Idle) ? Idle : Status,
        Cycle1 = IsScreen(Cycle1) ? Cycle1 : Status,
        Cycle2 = IsScreen(Cycle2) ? Cycle2 : Clock,
        Cycle3 = IsScreen(Cycle3) ? Cycle3 : Critter,
        CycleSeconds = Math.Clamp(CycleSeconds, MinCycle, MaxCycle),
    };

    private static bool IsScreen(string idle) => idle is Status or Keys or Clock or Battery or Critter;
}

/// <summary>Macro pad screen settings. They describe this PC's pad, so they are not exported.</summary>
internal sealed record PadConfig(bool Enabled = true, int Brightness = PadConfig.DefaultBrightness, int TimeoutSeconds = PadConfig.DefaultTimeout, PadOptions? Options = null)
{
    public const int DefaultBrightness = 40, MinBrightness = 5, MaxBrightness = 100;
    /// <summary>Seconds without activity before the screen turns off; 0 means never.</summary>
    public const int DefaultTimeout = 120, MaxTimeout = 3600;

    public PadConfig Clean() => this with
    {
        Brightness = Math.Clamp(Brightness, MinBrightness, MaxBrightness),
        TimeoutSeconds = Math.Clamp(TimeoutSeconds, 0, MaxTimeout),
        Options = (Options ?? new PadOptions()).Clean(),
    };
}
