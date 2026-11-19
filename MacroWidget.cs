namespace AppKeys;

/// <summary>Runs a ring widget (mic mute, lock, todo...) as a block. A looping macro runs it on the first pass only, so a held key does not toggle the mic over and over.</summary>
internal sealed class WidgetStep(string id, int after) : Step(after)
{
    private CancellationToken _ran;

    public override string Label => $"widget {id}";

    public override Task Run(MacroState state, CancellationToken ct)
    {
        if (_ran.Equals(ct)) return Task.CompletedTask;
        _ran = ct;
        RingWidgets.Click(id, false);
        return Task.CompletedTask;
    }
}
