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

/// <summary>MX Master 4 haptic pulse; does nothing when the mouse is not connected.</summary>
internal sealed class HapticStep(int waveform, int level, int after) : Step(after)
{
    public override string Label => $"haptic {waveform} at {level}";

    public override Task Run(MacroState state, CancellationToken ct)
    {
        MxMaster.Current?.Haptic(waveform, level);
        return Task.CompletedTask;
    }
}
