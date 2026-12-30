namespace AppKeys;

/// <summary>Short text for what each trigger does, for the pad's key labels and the line under a pressed key.</summary>
internal static class PadLabels
{
    private const int MaxDepth = 8;

    public static readonly IReadOnlyDictionary<Trigger, string> Empty = new Dictionary<Trigger, string>();

    /// <summary>Later sources win, in the same order the engine compiles them (Global, then the profile).</summary>
    public static IReadOnlyDictionary<Trigger, string> Build(params Dictionary<string, MacroDef>?[] sources)
    {
        var defs = new Dictionary<Trigger, MacroDef>();
        foreach (var (from, def) in sources.OfType<Dictionary<string, MacroDef>>().SelectMany(s => s))
            if (KeyParser.TryTrigger(from, out var mods, out var key, out var doubleTap) && !doubleTap && MacroCompiler.Build(def) is not null)
                foreach (var vk in KeyParser.Expand(key)) defs[new Trigger(mods, vk)] = def;
        return defs.ToDictionary(d => d.Key, d => Of(Follow(d.Value, defs)));
    }

    public static string? Find(IReadOnlyDictionary<Trigger, string> labels, int code)
    {
        if (PadKeys.Trigger(code) is not { } trigger) return null;
        foreach (var mods in ModKeys.Subsets(trigger.Mods))
            if (labels.TryGetValue(trigger with { Mods = mods }, out var label)) return label;
        return null;
    }

    // A plain remap onto another trigger runs that trigger's action (see ChainResolver), so that is what the label names.
    private static MacroDef Follow(MacroDef def, Dictionary<Trigger, MacroDef> defs)
    {
        for (var depth = 0; depth < MaxDepth; depth++)
        {
            if (def is not { Mode: MacroTypes.Once, Actions: [{ Type: MacroTypes.Tap } tap] } || !KeyParser.TryCombo(tap.Value, out var combo)) break;
            var next = new Trigger(combo!.Mods.Aggregate(Mod.None, (m, vk) => m | ModKeys.ModOf(vk)), KeyParser.Expand(combo.Key)[0]);
            if (!defs.TryGetValue(next, out var target) || ReferenceEquals(target, def)) break;
            def = target;
        }
        return def;
    }

    private static string Of(MacroDef def)
    {
        if (def.Actions.FirstOrDefault(a => a.Type == MacroTypes.Indicator) is { } named) return named.Value.Trim();
        var actions = def.Actions.Where(a => a.Type != MacroTypes.Delay).ToList();
        if (actions.Count == 1) return Of(actions[0]);
        var telling = actions.FirstOrDefault(a => a.Type is MacroTypes.App or MacroTypes.Widget or MacroTypes.Ring or MacroTypes.Layer);
        return telling is null ? "Macro" : Of(telling);
    }

    private static string Of(MacroAction action) => action.Type switch
    {
        MacroTypes.Tap or MacroTypes.Down or MacroTypes.Up => KeyParser.TryCombo(action.Value, out var combo) ? PadKeys.Name(combo!) : action.Value,
        // Never the text itself: it may be private and the pad sits in plain view.
        MacroTypes.Text => "Text",
        MacroTypes.App => Path.GetFileNameWithoutExtension(action.Value.Trim()),
        MacroTypes.Click => $"{action.Value} click",
        MacroTypes.Wheel => $"Wheel {action.Value}",
        MacroTypes.Layer => action.Value switch { LayerActions.On => "Layer 2", LayerActions.Off => "Layer 1", _ => "Layer" },
        MacroTypes.Dpi => DpiActions.Label(action.Value, action.Amount),
        MacroTypes.Widget => action.Value == RingWidgets.RingLook ? "Look" : action.Value,
        _ => action.Type,
    };
}
