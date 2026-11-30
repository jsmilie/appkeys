namespace AppKeys;

/// <summary>Turns the thumb wheel's stream of small rotation steps into notches, like a mouse wheel: one notch per StepSize of rotation.</summary>
internal sealed class SwipeDetector
{
    public const int MinSensitivity = 1, MaxSensitivity = 5, DefaultSensitivity = 5;
    private const long IdleResetMs = 300;
    private volatile int _stepSize = StepFor(DefaultSensitivity);
    private int _sum;
    private long _last;

    /// <summary>1 (very low) to 5 (very high). Very high is a step of 4; each level down adds 4.</summary>
    public int Sensitivity
    {
        set => _stepSize = StepFor(value);
    }

    private static int StepFor(int sensitivity) => (MaxSensitivity + 1 - Math.Clamp(sensitivity, MinSensitivity, MaxSensitivity)) * 4;

    /// <summary>Returns the notches to fire now (positive right, negative left). Status is the HID++ rotation status: 1 start, 2 active, 3 stop.</summary>
    public int Feed(short rotation, byte status, long nowMs)
    {
        if (status is 1 or 3 or 0 || nowMs - _last > IdleResetMs) _sum = 0;
        _last = nowMs;
        if (status is 0 or 3) return 0;
        var step = _stepSize;
        _sum += rotation;
        var notches = _sum / step;
        _sum -= notches * step;
        return notches;
    }
}
