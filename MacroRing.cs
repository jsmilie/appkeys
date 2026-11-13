namespace AppKeys;

/// <summary>Opens the Action Ring at the pointer; running the same block again closes it.</summary>
internal sealed class RingStep(int after) : Step(after)
{
    public override string Label => "show action ring";

    public override Task Run(MacroState state, CancellationToken ct)
    {
        RingHost.Toggle();
        return Task.CompletedTask;
    }
}
