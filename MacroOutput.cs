namespace AppKeys;

/// <summary>Runs a list of blocks. Hook callbacks only start or stop it; the work resumes on the UI thread after each await.</summary>
internal sealed class MacroOutput(List<Step> steps, string mode) : Output
{
    private readonly MacroState _state = new();
    private CancellationTokenSource? _cts;
    private Action? _pendingRestore;

    private bool Loops => mode is MacroTypes.Hold or MacroTypes.Toggle;

    /// <summary>Text shown beside the overlay dot, or null when the macro has none.</summary>
    public string? IndicatorLabel { get; } = steps.OfType<IndicatorStep>().Select(s => s.Text).FirstOrDefault(t => t.Length > 0);
    /// <summary>The pointer overlay is for macros that type text or carry an indicator label.</summary>
    public bool ShowsOverlay { get; } = steps.Any(s => s is TextStep) || steps.OfType<IndicatorStep>().Any(s => s.Text.Length > 0);
    /// <summary>Environment.TickCount64 when the current countdown Wait ends; 0 when not in one.</summary>
    public long WaitEndTicks { get; private set; }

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
        if (Loops && _cts is not null) MacroActivity.Add(this);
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
        MacroActivity.Remove(this);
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
                    WaitEndTicks = steps[i].WaitMs >= MacroActivity.MinCountdownMs ? Environment.TickCount64 + steps[i].WaitMs : 0;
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
                MacroActivity.Remove(this);
                _state.ReleaseAll();
                var restore = _pendingRestore;
                _pendingRestore = null;
                restore?.Invoke();
            }
            cts.Dispose();
        }
    }
}
