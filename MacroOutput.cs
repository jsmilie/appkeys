namespace AppKeys;

/// <summary>Runs a list of blocks. Hook callbacks only start or stop it; the work resumes on the UI thread after each await.</summary>
internal sealed class MacroOutput(List<Step> steps, string mode) : Output
{
    private readonly MacroState _state = new();
    private CancellationTokenSource? _cts;
    private Action? _pendingRestore;

    private bool Loops => mode is MacroTypes.Hold or MacroTypes.Toggle;

    public override string Describe() => $"macro ({steps.Count} blocks, {mode})";
    public override bool HidesModifiers => true;

    public override void Down()
    {
        if (_cts is not null)
        {
            if (mode == MacroTypes.Toggle) Stop();
            return;
        }
        _ = Run(_cts = new CancellationTokenSource());
    }

    public override void Up(Action after)
    {
        if (mode == MacroTypes.Hold) Stop();
        if (_cts is null) after();
        else _pendingRestore = after;
    }

    public override void Cancel() => Stop();

    public override void Stop()
    {
        var cts = _cts;
        _cts = null;
        _pendingRestore = null;
        if (cts is null) return;
        Log?.Invoke("stopped");
        cts.Cancel();
        _state.ReleaseAll();
    }

    private async Task Run(CancellationTokenSource cts)
    {
        try
        {
            do
            {
                for (int i = 0; i < steps.Count; i++)
                {
                    Log?.Invoke(steps[i].Label);
                    await steps[i].Run(_state, cts.Token);
                    if (steps[i].After > 0 && (Loops || i < steps.Count - 1)) await Task.Delay(steps[i].After, cts.Token);
                }
                if (Loops) await Task.Delay(1, cts.Token);
            } while (Loops);
        }
        catch (OperationCanceledException)
        {
            // Stop() already released everything.
        }
        catch
        {
            // A failed send must not crash the app; fall through to cleanup.
        }
        finally
        {
            if (ReferenceEquals(_cts, cts))
            {
                _cts = null;
                _state.ReleaseAll();
                var restore = _pendingRestore;
                _pendingRestore = null;
                restore?.Invoke();
            }
            cts.Dispose();
        }
    }
}
