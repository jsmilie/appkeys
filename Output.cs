using static AppKeys.Injector;

namespace AppKeys;

/// <summary>What a trigger does. New output types add a subclass; the engine only calls these members.</summary>
internal abstract class Output
{
    public abstract string Describe();

    /// <summary>Set by the engine while the live tester is on; macros report each block here.</summary>
    public virtual Action<string>? Log { get; set; }
    /// <summary>Set for mappings that slow a wheel-type trigger; the engine checks it before firing.</summary>
    public Throttle? Throttle { get; set; }
    /// <summary>True when held modifiers must not reach the target app while this output runs.</summary>
    public virtual bool HidesModifiers => false;

    public abstract void Down();
    public virtual void Repeat() { }

    /// <summary>Trigger released. Call <paramref name="after"/> once the output has finished sending.</summary>
    public abstract void Up(Action after);

    /// <summary>Trigger dropped without a release (profile switch or shutdown); must not fire anything new.</summary>
    public virtual void Cancel() { }

    /// <summary>Stops any work still running after the trigger was released (toggle macros).</summary>
    public virtual void Stop() { }
}

internal sealed class KeyOutput(Combo combo) : Output
{
    public Combo Combo => combo;

    public override string Describe() =>
        string.Join("+", combo.Mods.Select(ModKeys.KeyName).Append(ModKeys.KeyName(combo.Key)));

    public override void Down()
    {
        foreach (var mod in combo.Mods) SendKey(mod, false);
        SendKey(combo.Key, false);
    }

    public override void Repeat() => SendKey(combo.Key, false);

    public override void Up(Action after)
    {
        Release(combo);
        after();
    }

    public override void Cancel() => Release(combo);
}
