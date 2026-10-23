using static AppKeys.Injector;

namespace AppKeys;

/// <summary>What a trigger does. New output types add a subclass; the engine only calls these members.</summary>
internal abstract class Output
{
    public abstract string Describe();

    /// <summary>True when held modifiers must not reach the target app while this output runs.</summary>
    public virtual bool HidesModifiers => false;

    public abstract void Down();
    public virtual void Repeat() { }

    /// <summary>Trigger released. Call <paramref name="after"/> once the output has finished sending.</summary>
    public abstract void Up(Action after);

    /// <summary>Trigger dropped without a release (profile switch or shutdown); must not fire anything new.</summary>
    public virtual void Cancel() { }
}

internal sealed class KeyOutput(Combo combo) : Output
{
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

/// <summary>Types fixed text on trigger key-up, so the text never overlaps the key the user is still holding.</summary>
internal sealed class TextOutput(string text) : Output
{
    public const int MaxLength = 225;

    // Queued to the UI thread so the hook callback returns immediately.
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;

    public override string Describe() => "types \"" + (text.Length > 40 ? text[..40] + "…" : text).Replace("\n", "\\n") + "\"";
    public override bool HidesModifiers => true;

    public override void Down() { }

    public override void Up(Action after)
    {
        void Run()
        {
            try { SendText(text); }
            finally { after(); }
        }
        if (_ui is null) Run(); else _ui.Post(_ => Run(), null);
    }
}
