using static AppKeys.Injector;

namespace AppKeys;

internal sealed class WheelStep(string direction, int notches, int after) : Step(after)
{
    public override string Label => $"wheel {direction.ToLowerInvariant()} x{notches}";

    public override Task Run(MacroState state, CancellationToken ct)
    {
        SendWheel(direction, notches);
        return Task.CompletedTask;
    }
}
