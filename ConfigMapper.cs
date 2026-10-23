namespace AppKeys;

// Arrays of pairs keep mapping order stable; JS objects reorder integer-like keys such as "1".
internal sealed record MappingDto(string From, string To, string? Type = null);
internal sealed record ProfileDto(string Name, List<string> Exe, List<MappingDto> Map, Dictionary<string, string>? ExePaths = null);
internal sealed record ConfigDto(List<MappingDto> Global, List<ProfileDto> Profiles);

/// <summary>Converts between the stored config and the shape sent over the editor bridge.</summary>
internal static class ConfigMapper
{
    public static ConfigDto ToDto(Config c) => new(
        ToRows(c.Global, c.GlobalTypes),
        [.. c.Profiles.Select(p =>
        {
            var exes = ExeCatalog.NormalizeExes(p.Exe);
            return new ProfileDto(p.Name, exes, ToRows(p.Map, p.Types), KeepPaths(exes, p.ExePaths));
        })]);

    public static Config FromDto(ConfigDto d) => new()
    {
        Global = ToMap(d.Global),
        GlobalTypes = ToTypes(d.Global),
        Profiles = [.. d.Profiles.Select(p =>
        {
            var exes = ExeCatalog.NormalizeExes(p.Exe);
            return new Profile { Name = p.Name, Exe = exes, Map = ToMap(p.Map), Types = ToTypes(p.Map), ExePaths = KeepPaths(exes, p.ExePaths) };
        })],
    };

    private static List<MappingDto> ToRows(Dictionary<string, string> map, Dictionary<string, string> types) =>
        [.. map.Select(kv => new MappingDto(kv.Key, kv.Value, types.GetValueOrDefault(kv.Key)))];

    // Only non-key types are stored; a missing type means 'key', which keeps old profiles unchanged.
    private static Dictionary<string, string> ToTypes(IEnumerable<MappingDto> rows)
    {
        var types = new Dictionary<string, string>();
        foreach (var row in rows)
            if (!string.IsNullOrWhiteSpace(row.From) && !string.IsNullOrWhiteSpace(row.To)
                && !string.IsNullOrEmpty(row.Type) && row.Type != "key") types[row.From] = row.Type;
        return types;
    }

    // Drops paths whose exe was removed from the profile.
    private static Dictionary<string, string> KeepPaths(List<string> exes, Dictionary<string, string>? paths)
    {
        var kept = new Dictionary<string, string>();
        foreach (var exe in exes)
            if (paths is not null && paths.TryGetValue(exe, out var path) && !string.IsNullOrWhiteSpace(path)) kept[exe] = path;
        return kept;
    }

    private static Dictionary<string, string> ToMap(IEnumerable<MappingDto> rows)
    {
        var map = new Dictionary<string, string>();
        foreach (var row in rows)
            if (!string.IsNullOrWhiteSpace(row.From) && !string.IsNullOrWhiteSpace(row.To)) map[row.From] = row.To;
        return map;
    }
}
