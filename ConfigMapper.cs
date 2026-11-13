namespace AppKeys;

// Arrays of pairs keep mapping order stable; JS objects reorder integer-like keys such as "1".
internal sealed record MappingDto(string From, MacroDef Macro);
internal sealed record ProfileDto(string Name, List<string> Exe, List<MappingDto> Map, Dictionary<string, string>? ExePaths = null, string? Id = null, DateTime? Modified = null);
internal sealed record ConfigDto(List<MappingDto> Global, List<ProfileDto> Profiles, DateTime? GlobalModified = null, bool? ShowMacroOverlay = null, bool? ActionsRing = null);

/// <summary>Converts between the stored config and the shape sent over the editor bridge.</summary>
internal static class ConfigMapper
{
    public static ConfigDto ToDto(Config c) => new(
        ToRows(c.GlobalMacros),
        [.. c.Profiles.Select(p =>
        {
            var exes = ExeCatalog.NormalizeExes(p.Exe);
            return new ProfileDto(p.Name, exes, ToRows(p.Macros), KeepPaths(exes, p.ExePaths), p.Id, p.Modified);
        })],
        c.GlobalModified,
        c.ShowMacroOverlay,
        c.ActionsRing);

    public static Config FromDto(ConfigDto d) => new()
    {
        GlobalMacros = ToMacros(d.Global),
        GlobalModified = d.GlobalModified ?? default,
        ShowMacroOverlay = d.ShowMacroOverlay ?? true,
        ActionsRing = d.ActionsRing ?? true,
        Profiles = [.. d.Profiles.Select(p =>
        {
            var exes = ExeCatalog.NormalizeExes(p.Exe);
            return new Profile
            {
                Id = p.Id ?? "", Modified = p.Modified ?? default,
                Name = p.Name, Exe = exes, Macros = ToMacros(p.Map), ExePaths = KeepPaths(exes, p.ExePaths),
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
            var actions = row.Macro?.Actions?.Where(a => !string.IsNullOrWhiteSpace(a.Value)).ToList();
            if (string.IsNullOrWhiteSpace(row.From) || actions is not { Count: > 0 }) continue;
            macros[row.From] = new MacroDef(row.Macro!.Mode ?? MacroTypes.Once, actions);
        }
        return macros;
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
