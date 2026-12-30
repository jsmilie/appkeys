namespace AppKeys;

internal static class DpiActions
{
    public const string Next = "next", Up = "up", Down = "down", Set = "set", Shift = "shift";

    public static bool IsKnown(string value) => value is Next or Up or Down or Set or Shift;

    public static string Label(string value, int? dpi) => value switch
    {
        Next => "Next DPI",
        Up => "DPI up",
        Down => "DPI down",
        _ => $"DPI {DpiSetup.Snap(dpi ?? DpiSetup.Default.Start)}",
    };
}

/// <summary>Changes the mouse speed; does nothing visible when no supported mouse is connected.</summary>
internal sealed class DpiStep(string action, int? dpi, int after) : Step(after)
{
    public string Action { get; } = action;

    public override string Label => DpiActions.Label(Action, dpi) + (Action == DpiActions.Shift ? " while held" : "");

    public override Task Run(MacroState state, CancellationToken ct)
    {
        var value = dpi ?? DpiSetup.Default.Start;
        switch (Action)
        {
            case DpiActions.Next: MouseDpi.Next(); break;
            case DpiActions.Up: MouseDpi.Up(); break;
            case DpiActions.Down: MouseDpi.Down(); break;
            case DpiActions.Set: MouseDpi.Set(value); break;
            default: MouseDpi.Shift(value); break;
        }
        return Task.CompletedTask;
    }
}

/// <summary>A macro with a DPI shift block: the shifted speed lasts only while the trigger is held.</summary>
internal sealed class DpiShiftOutput(Output inner) : Output
{
    public override string Describe() => inner.Describe();
    public override bool HidesModifiers => inner.HidesModifiers;
    public override Action<string>? Log { get => inner.Log; set => inner.Log = value; }

    public override void Down() => inner.Down();

    public override void Up(Action after) => inner.Up(() =>
    {
        MouseDpi.Release();
        after();
    });

    // A profile switch or shutdown drops the held trigger without a release, which would leave the speed shifted.
    public override void Cancel()
    {
        inner.Cancel();
        MouseDpi.Release();
    }

    public override void Stop() => inner.Stop();
}
