namespace AppKeys;

/// <summary>What the macro pad's screen shows. The same for every profile.</summary>
internal sealed record PadOptions(bool ShowKey = true, bool ShowAction = false, bool ShowProfile = true, bool Alerts = true,
    string Animation = PadOptions.Ripple, string Idle = PadOptions.Status)
{
    public const string None = "none", Ripple = "ripple", Burst = "burst", Slide = "slide", Sparkle = "sparkle", Random = "random";
    /// <summary>Both a key animation and an idle screen.</summary>
    public const string Critter = "critter";
    public const string Status = "status", Keys = "keys", Clock = "clock", Battery = "battery", Blank = "blank";

    public PadOptions Clean() => this with
    {
        Animation = Animation is None or Ripple or Burst or Slide or Sparkle or Random or Critter ? Animation : Ripple,
        Idle = Idle is Status or Keys or Clock or Battery or Critter or Blank ? Idle : Status,
    };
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
