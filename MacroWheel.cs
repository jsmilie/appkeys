using static AppKeys.Injector;

namespace AppKeys;

internal sealed class WheelStep(string direction, int notches, int[] mods, int after) : Step(after)
{
    public override string Label
    {
        get
        {
            var held = mods.Length == 0 ? "" : string.Join("+", mods.Select(ModKeys.KeyName)) + "+";
            return $"wheel {held}{direction.ToLowerInvariant()} x{notches}";
        }
    }

    public override Task Run(MacroState state, CancellationToken ct)
    {
        SendWheel(direction, notches, mods);
        return Task.CompletedTask;
    }
}
