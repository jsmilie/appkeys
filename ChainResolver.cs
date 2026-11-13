namespace AppKeys;

/// <summary>
/// Injected keys carry Marker and the hooks ignore them, so a remap never triggers another remap at run time.
/// Instead, a plain key remap whose output is itself a trigger takes over that trigger's output when the map is built.
/// </summary>
internal static class ChainResolver
{
    private const int MaxDepth = 8;

    public static void Resolve(Dictionary<Trigger, Output> map)
    {
        var original = new Dictionary<Trigger, Output>(map);
        foreach (var (trigger, output) in original)
            if (output is KeyOutput && Follow(trigger, output, original) is { } resolved)
                map[trigger] = output.Throttle is { } throttle ? new GatedOutput(resolved, throttle) : resolved;
    }

    /// <summary>The end of the chain, or null when it cycles, runs too deep, or has no link to follow.</summary>
    private static Output? Follow(Trigger start, Output first, Dictionary<Trigger, Output> map)
    {
        var seen = new HashSet<Trigger> { start };
        var current = first;
        for (var depth = 0; depth < MaxDepth; depth++)
        {
            if (current is not KeyOutput key) return current == first ? null : current;
            var next = new Trigger(key.Combo.Mods.Aggregate(Mod.None, (m, vk) => m | ModKeys.ModOf(vk)), key.Combo.Key);
            if (!map.TryGetValue(next, out var target)) return current == first ? null : current;
            if (!seen.Add(next)) return null;
            current = target;
        }
        return null;
    }
}
