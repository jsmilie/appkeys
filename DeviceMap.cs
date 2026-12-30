namespace AppKeys;

/// <summary>Turns a device profile into mappings. Compiled before Global, so a remap of the button itself wins, and a button that sends F13 runs what F13 does in the current app.</summary>
internal static class DeviceMap
{
    public static void Add(DeviceProfile device, Dictionary<Trigger, Output> target)
    {
        foreach (var button in device.Buttons ?? [])
            if ((button.Action ?? button.Default) is { } action && Build(action) is { } output && KeyParser.TryTrigger(button.Trigger, out var mods, out var key))
                target[new Trigger(mods, key)] = output;
    }

    /// <summary>Unlike a macro block, a click or scroll lasts as long as the button is held, as it would on the mouse itself.</summary>
    public static Output? Build(MacroAction action) => action.Type switch
    {
        MacroTypes.Click => Injector.IsButton(action.Value) ? new ButtonOutput(action.Value) : null,
        MacroTypes.Wheel => Injector.IsWheelDirection(action.Value) ? new ScrollOutput(action.Value) : null,
        _ => MacroCompiler.Build(new MacroDef(MacroTypes.Once, [action])),
    };
}

/// <summary>Holds a mouse button while the trigger is held, so dragging works.</summary>
internal sealed class ButtonOutput(string button) : Output
{
    private bool _down;

    public override string Describe() => $"click {button}";

    public override void Down()
    {
        _down = true;
        Injector.SendButton(button, false);
    }

    public override void Up(Action after)
    {
        Cancel();
        after();
    }

    public override void Cancel()
    {
        if (!_down) return;
        _down = false;
        Injector.SendButton(button, true);
    }
}

/// <summary>Scrolls once, and keeps scrolling while the trigger is held. Runs on the UI thread like every output.</summary>
internal sealed class ScrollOutput(string direction) : Output
{
    private const int DelayMs = 350, RepeatMs = 70;
    private System.Windows.Forms.Timer? _timer;

    public override string Describe() => $"scroll {direction}";

    public override void Down()
    {
        Cancel();
        Injector.SendWheel(direction, 1);
        _timer = new System.Windows.Forms.Timer { Interval = DelayMs };
        _timer.Tick += (_, _) =>
        {
            _timer.Interval = RepeatMs;
            Injector.SendWheel(direction, 1);
        };
        _timer.Start();
    }

    public override void Up(Action after)
    {
        Cancel();
        after();
    }

    public override void Cancel()
    {
        _timer?.Dispose();
        _timer = null;
    }
}
