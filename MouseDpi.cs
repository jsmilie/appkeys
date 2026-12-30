namespace AppKeys;

/// <summary>The speeds a mouse steps through and the one it starts at.</summary>
internal sealed record DpiSetup(List<int> Levels, int Start)
{
    // The range and step of the G604. Newer mice go higher, which nobody needs.
    public const int Min = 100, Max = 25_600, StepSize = 50, MaxLevels = 8;

    public static DpiSetup Default => new([800, 1600, 3200], 1600);

    public static int Snap(int dpi) => Math.Clamp((int)Math.Round(dpi / (double)StepSize) * StepSize, Min, Max);

    public DpiSetup Clean()
    {
        List<int> levels = [.. (Levels ?? []).Select(Snap).Distinct().Order().Take(MaxLevels)];
        if (levels.Count == 0) return Default;
        var start = Snap(Start);
        return new DpiSetup(levels, levels.Contains(start) ? start : levels[0]);
    }

    public bool Same(DpiSetup other) => Start == other.Start && Levels.SequenceEqual(other.Levels);
}

/// <summary>Legacy G604 settings, read only to migrate them into a device profile.</summary>
internal sealed record GMouseConfig(bool Enabled = false, DpiSetup? Dpi = null);

/// <summary>The speed the mouse should have right now. Changed only on the UI thread; <see cref="GMouse"/> sends it.</summary>
internal static class MouseDpi
{
    private static DpiSetup _setup = DpiSetup.Default;
    private static int _base = DpiSetup.Default.Start;
    private static int? _shift;
    private static volatile int _current = DpiSetup.Default.Start;

    public static int Current => _current;
    public static event Action? Changed;

    /// <summary>Another profile applies. The same speeds keep the one chosen by hand.</summary>
    public static void Use(DpiSetup setup)
    {
        if (setup.Same(_setup)) return;
        _setup = setup;
        _base = setup.Start;
        Update();
    }

    /// <summary>One level up, and from the highest back to the lowest.</summary>
    public static void Next() => Set(Above() ?? _setup.Levels[0]);
    public static void Up() => Set(Above() ?? _base);
    public static void Down() => Set(_setup.Levels.Where(l => l < _base).Select(l => (int?)l).LastOrDefault() ?? _base);

    public static void Set(int dpi)
    {
        _base = DpiSetup.Snap(dpi);
        Update();
    }

    public static void Shift(int dpi)
    {
        _shift = DpiSetup.Snap(dpi);
        Update();
    }

    public static void Release()
    {
        _shift = null;
        Update();
    }

    private static int? Above() => _setup.Levels.Where(l => l > _base).Select(l => (int?)l).FirstOrDefault();

    private static void Update()
    {
        var now = _shift ?? _base;
        if (now == _current) return;
        _current = now;
        Changed?.Invoke();
    }
}
