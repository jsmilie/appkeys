using static AppKeys.Injector;

namespace AppKeys;

/// <summary>Keys and buttons a running macro has pressed, so cancel can release them.</summary>
internal sealed class MacroState
{
    public HashSet<int> Keys { get; } = [];
    public HashSet<string> Buttons { get; } = [];

    public void ReleaseAll()
    {
        foreach (var vk in Keys) SendKey(vk, true);
        foreach (var b in Buttons) SendButton(b, true);
        Keys.Clear();
        Buttons.Clear();
    }
}

/// <summary>One compiled macro block. After is the pause that follows it.</summary>
internal abstract class Step(int after)
{
    public int After { get; } = after;
    public abstract string Label { get; }
    /// <summary>Length of a Wait block, 0 for every other block.</summary>
    public virtual int WaitMs => 0;
    public abstract Task Run(MacroState state, CancellationToken ct);

    protected static string Name(Combo c) => string.Join("+", c.Mods.Select(ModKeys.KeyName).Append(ModKeys.KeyName(c.Key)));
}

internal sealed class TapStep(Combo combo, int after) : Step(after)
{
    public override string Label => $"tap {Name(combo)}";
    public override Task Run(MacroState state, CancellationToken ct)
    {
        foreach (var mod in combo.Mods) SendKey(mod, false);
        SendKey(combo.Key, false);
        Release(combo);
        return Task.CompletedTask;
    }
}

internal sealed class DownStep(Combo combo, int after) : Step(after)
{
    public override string Label => $"hold {Name(combo)} (stays down until an Up block or stop)";
    public override Task Run(MacroState state, CancellationToken ct)
    {
        foreach (var mod in combo.Mods) { SendKey(mod, false); state.Keys.Add(mod); }
        SendKey(combo.Key, false);
        state.Keys.Add(combo.Key);
        return Task.CompletedTask;
    }
}

internal sealed class UpStep(Combo combo, int after) : Step(after)
{
    public override string Label => $"release {Name(combo)}";
    public override Task Run(MacroState state, CancellationToken ct)
    {
        Release(combo);
        state.Keys.Remove(combo.Key);
        foreach (var mod in combo.Mods) state.Keys.Remove(mod);
        return Task.CompletedTask;
    }
}

/// <summary>Types in small paced pieces; one big batch let the target app drop or repeat characters.</summary>
internal sealed class TextStep(string text, int after) : Step(after)
{
    // Notepad garbles text (repeats the next character) once the document has content if packets arrive faster than this.
    private const int PaceMs = 35;

    public override string Label => $"type \"{(text.Length > 30 ? text[..30] + "..." : text)}\"";

    public override async Task Run(MacroState state, CancellationToken ct)
    {
        foreach (var chunk in TextChunks(text))
        {
            ct.ThrowIfCancellationRequested();
            SendText(chunk);
            await Task.Delay(PaceMs, ct);
        }
    }
}

internal sealed class DelayStep(int ms) : Step(0)
{
    public override string Label => $"wait {ms} ms";
    public override int WaitMs => ms;
    public override Task Run(MacroState state, CancellationToken ct) => Task.Delay(ms, ct);
}

internal sealed class ClickStep(string button, int after) : Step(after)
{
    public override string Label => $"click {button}";
    public override Task Run(MacroState state, CancellationToken ct)
    {
        SendButton(button, false);
        SendButton(button, true);
        return Task.CompletedTask;
    }
}

internal static class MacroCompiler
{
    private const int MaxMs = 60_000;

    /// <summary>Builds the output for a macro, or null when any block is invalid. A single key tap stays a plain KeyOutput.</summary>
    public static Output? Build(MacroDef def)
    {
        var output = BuildCore(def);
        if (output is not null && (def.Cooldown > 0 || def.Every > 1)) output.Throttle = new Throttle(def.Cooldown, def.Every);
        return output;
    }

    private static Output? BuildCore(MacroDef def)
    {
        var steps = new List<Step>();
        Combo? only = null;
        foreach (var a in def.Actions)
        {
            int after = Math.Clamp(a.Delay ?? MacroTypes.DefaultDelay, 0, MaxMs);
            Step? step = null;
            Combo? combo = null;
            switch (a.Type)
            {
                case MacroTypes.Tap or MacroTypes.Down or MacroTypes.Up:
                    if (!KeyParser.TryCombo(a.Value, out combo)) return null;
                    step = a.Type switch
                    {
                        MacroTypes.Tap => new TapStep(combo!, after),
                        MacroTypes.Down => new DownStep(combo!, after),
                        _ => new UpStep(combo!, after),
                    };
                    break;
                case MacroTypes.Text:
                    step = new TextStep(a.Value.Length > MacroTypes.MaxText ? a.Value[..MacroTypes.MaxText] : a.Value, after);
                    break;
                case MacroTypes.Delay:
                    if (!int.TryParse(a.Value, out var ms)) return null;
                    step = new DelayStep(Math.Clamp(ms, 0, MaxMs));
                    break;
                case MacroTypes.Click:
                    if (!IsButton(a.Value)) return null;
                    step = new ClickStep(a.Value, after);
                    break;
                case MacroTypes.Wheel:
                    if (!IsWheelDirection(a.Value)) return null;
                    step = new WheelStep(a.Value, Math.Clamp(a.Amount ?? 1, 1, MacroTypes.MaxWheel), after);
                    break;
                case MacroTypes.App:
                    if (a.Value.Length > MacroTypes.MaxPath || a.Value.Any(char.IsControl)) return null;
                    step = new AppStep(a.Value.Trim(), (a.Args ?? "")[..Math.Min((a.Args ?? "").Length, MacroTypes.MaxArgs)], after);
                    break;
                case MacroTypes.Haptic:
                    if (!int.TryParse(a.Value, out var waveform) || waveform is < 0 or > MacroTypes.MaxWaveform) return null;
                    step = new HapticStep(waveform, Math.Clamp(a.Amount ?? MacroTypes.DefaultHapticLevel, 0, 100), after);
                    break;
                case MacroTypes.Widget:
                    if (!RingWidgets.IsKnown(a.Value)) return null;
                    step = new WidgetStep(a.Value, after);
                    break;
                case MacroTypes.Ring:
                    step = new RingStep(after);
                    break;
                case MacroTypes.Indicator:
                    step = new IndicatorStep(a.Value.Length > MacroTypes.MaxLabel ? a.Value[..MacroTypes.MaxLabel] : a.Value);
                    break;
                case MacroTypes.Layer:
                    if (!LayerActions.IsKnown(a.Value)) return null;
                    step = new LayerStep(a.Value, after);
                    break;
                case MacroTypes.Dpi:
                    if (!DpiActions.IsKnown(a.Value)) return null;
                    step = new DpiStep(a.Value, a.Amount, after);
                    break;
                default:
                    return null;
            }
            steps.Add(step);
            if (a.Type == MacroTypes.Tap) only = combo;
        }
        steps.RemoveAll(s => s is IndicatorStep && def.Mode is not (MacroTypes.Hold or MacroTypes.Toggle));
        if (steps.All(s => s is IndicatorStep)) return null;
        if (steps.Count == 1 && only is not null && def.Mode != MacroTypes.Hold && def.Mode != MacroTypes.Toggle)
            return new KeyOutput(only);
        // Layer blocks run once per press; hold mode means "layer on while held" instead of repeating.
        if (steps.Any(s => s is LayerStep))
        {
            var once = new MacroOutput(steps, MacroTypes.Once);
            return def.Mode == MacroTypes.Hold && steps.Any(s => s is LayerStep { Action: LayerActions.On }) ? new LayerHoldOutput(once) : once;
        }
        // DPI blocks run once per press too; a shift block then lasts until the release.
        if (steps.Any(s => s is DpiStep))
        {
            var once = new MacroOutput(steps, MacroTypes.Once);
            return steps.Any(s => s is DpiStep { Action: DpiActions.Shift }) ? new DpiShiftOutput(once) : once;
        }
        // The ring opens once per press; a looping mode would toggle it open and closed on every pass.
        var mode = steps.Any(s => s is RingStep) ? MacroTypes.Once : def.Mode;
        return new MacroOutput(steps, mode);
    }
}
