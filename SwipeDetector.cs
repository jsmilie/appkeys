namespace AppKeys;

/// <summary>Turns the thumb wheel's stream of small rotation steps into notches, like a mouse wheel: one notch per StepSize of rotation.</summary>
internal sealed class SwipeDetector
{
    private const int StepSize = 4;
    private const long IdleResetMs = 300;
    private int _sum;
    private long _last;

    /// <summary>Returns the notches to fire now (positive right, negative left). Status is the HID++ rotation status: 1 start, 2 active, 3 stop.</summary>
    public int Feed(short rotation, byte status, long nowMs)
    {
        if (status is 1 or 3 or 0 || nowMs - _last > IdleResetMs) _sum = 0;
        _last = nowMs;
        if (status is 0 or 3) return 0;
        _sum += rotation;
        var notches = _sum / StepSize;
        _sum -= notches * StepSize;
        return notches;
    }
}
