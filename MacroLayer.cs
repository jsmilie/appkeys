namespace AppKeys;

internal static class LayerActions
{
    public const string On = "on", Off = "off", Flip = "flip";

    public static bool IsKnown(string value) => value is On or Off or Flip;
}

/// <summary>Turns layer 2 on, off or flips it.</summary>
internal sealed class LayerStep(string action, int after) : Step(after)
{
    public string Action { get; } = action;

    public override string Label => $"layer 2 {Action}";

    public override Task Run(MacroState state, CancellationToken ct)
    {
        switch (Action)
        {
            case LayerActions.On: Layers.Set(Layers.Second); break;
            case LayerActions.Off: Layers.Set(Layers.Base); break;
            default: Layers.Flip(); break;
        }
        return Task.CompletedTask;
    }
}

/// <summary>A hold-mode macro with a layer-on block: the layer stays on only while the trigger is held.</summary>
internal sealed class LayerHoldOutput(Output inner) : Output
{
    public override string Describe() => inner.Describe();
    public override bool HidesModifiers => inner.HidesModifiers;
    public override Action<string>? Log { get => inner.Log; set => inner.Log = value; }

    public override void Down() => inner.Down();

    public override void Up(Action after) => inner.Up(() =>
    {
        Layers.Set(Layers.Base);
        after();
    });

    // A profile switch or shutdown drops the held trigger without a release, which would leave the layer stuck on.
    public override void Cancel()
    {
        inner.Cancel();
        Layers.Set(Layers.Base);
    }

    public override void Stop() => inner.Stop();
}
