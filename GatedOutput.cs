namespace AppKeys;

/// <summary>Gives a chained trigger its own throttle while sharing the output it resolved to.</summary>
internal sealed class GatedOutput : Output
{
    private readonly Output _inner;

    public GatedOutput(Output inner, Throttle throttle)
    {
        _inner = inner;
        Throttle = throttle;
    }

    public override Action<string>? Log
    {
        get => _inner.Log;
        set => _inner.Log = value;
    }

    public override bool HidesModifiers => _inner.HidesModifiers;
    public override string Describe() => _inner.Describe();
    public override void Down() => _inner.Down();
    public override void Repeat() => _inner.Repeat();
    public override void Up(Action after) => _inner.Up(after);
    public override void Cancel() => _inner.Cancel();
    public override void Stop() => _inner.Stop();
}
