namespace AppKeys;

// Arrays of pairs keep mapping order stable; JS objects reorder integer-like keys such as "1".
internal sealed record MappingDto(string From, MacroDef Macro);
internal sealed record ProfileDto(string Name, List<string> Exe, List<MappingDto> Map, Dictionary<string, string>? ExePaths = null, string? Id = null, DateTime? Modified = null, List<RingSlot>? Ring = null);
internal sealed record ConfigDto(List<MappingDto> Global, List<ProfileDto> Profiles, DateTime? GlobalModified = null, bool? ShowMacroOverlay = null, bool? ActionsRing = null, RingConfig? Ring = null, string? TodoPath = null);

/// <summary>Converts between the stored config and the shape sent over the editor bridge.</summary>
internal static class ConfigMapper
{
    public static ConfigDto ToDto(Config c) => new(
        ToRows(c.GlobalMacros),
        [.. c.Profiles.Select(p =>
        {
            var exes = ExeCatalog.NormalizeExes(p.Exe);
            return new ProfileDto(p.Name, exes, ToRows(p.Macros), KeepPaths(exes, p.ExePaths), p.Id, p.Modified, p.Ring);
        })],
        c.GlobalModified,
        c.ShowMacroOverlay,
        c.ActionsRing,
        c.Ring,
        c.TodoPath);

    public static Config FromDto(ConfigDto d) => new()
    {
        GlobalMacros = ToMacros(d.Global),
        GlobalModified = d.GlobalModified ?? default,
        ShowMacroOverlay = d.ShowMacroOverlay ?? true,
        ActionsRing = d.ActionsRing ?? true,
        Ring = CleanRing(d.Ring),
        TodoPath = d.TodoPath?.Trim() ?? "",
        Profiles = [.. d.Profiles.Select(p =>
        {
            var exes = ExeCatalog.NormalizeExes(p.Exe);
            return new Profile
            {
                Id = p.Id ?? "", Modified = p.Modified ?? default,
                Name = p.Name, Exe = exes, Macros = ToMacros(p.Map), ExePaths = KeepPaths(exes, p.ExePaths),
                Ring = RingLayout.CleanSlots(p.Ring ?? [], keepBlank: true),
            };
        })],
    };

    internal static List<MappingDto> ToRows(Dictionary<string, MacroDef> macros) =>
        [.. macros.Select(kv => new MappingDto(kv.Key, kv.Value))];

    // Rows without a trigger or without any action are dropped, like empty rows were before.
    internal static Dictionary<string, MacroDef> ToMacros(IEnumerable<MappingDto> rows)
    {
        var macros = new Dictionary<string, MacroDef>();
        foreach (var row in rows)
        {
            var macro = row.Macro is null ? null : CleanMacro(row.Macro);
            if (string.IsNullOrWhiteSpace(row.From) || macro is null) continue;
            macros[row.From] = macro;
        }
        return macros;
    }

    /// <summary>Drops blocks without a value; null when nothing is left.</summary>
    internal static MacroDef? CleanMacro(MacroDef macro)
    {
        var actions = macro.Actions?.Where(a => !string.IsNullOrWhiteSpace(a.Value)).ToList();
        return actions is { Count: > 0 } ? new MacroDef(macro.Mode ?? MacroTypes.Once, actions, Math.Clamp(macro.Cooldown, 0, Throttle.MaxCooldown), Math.Clamp(macro.Every, 1, Throttle.MaxEvery)) : null;
    }

    private static RingConfig CleanRing(RingConfig? ring)
    {
        var clean = new RingConfig
        {
            Layout = ring?.Layout ?? RingLayout.Circle, Points = ring?.Points ?? [],
            Style = RingLook.IsPreset(ring?.Style) ? ring!.Style : RingLook.Default, Motion = ring?.Motion ?? true,
            Haptics = ring?.Haptics ?? true,
            HapticWave = Math.Clamp(ring?.HapticWave ?? 1, 0, MacroTypes.MaxWaveform),
            HapticLevel = Math.Clamp(ring?.HapticLevel ?? MacroTypes.DefaultHapticLevel, 0, 100),
        };
        clean.Slots = RingLayout.CleanSlots(ring?.Slots ?? [], keepBlank: false);
        RingLayout.Sanitize(clean);
        return clean;
    }

    // Drops paths whose exe was removed from the profile.
    private static Dictionary<string, string> KeepPaths(List<string> exes, Dictionary<string, string>? paths)
    {
        var kept = new Dictionary<string, string>();
        foreach (var exe in exes)
            if (paths is not null && paths.TryGetValue(exe, out var path) && !string.IsNullOrWhiteSpace(path)) kept[exe] = path;
        return kept;
    }
}
