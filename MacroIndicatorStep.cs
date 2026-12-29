namespace AppKeys;

/// <summary>Carries the optional label the pointer overlay shows while a repeating macro runs. Does nothing when run.</summary>
internal sealed class IndicatorStep(string text) : Step(0)
{
    public string Text { get; } = text.Trim();
    public override string Label => "indicator";
    public override Task Run(MacroState state, CancellationToken ct) => Task.CompletedTask;
}
