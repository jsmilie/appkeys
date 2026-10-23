namespace AppKeys;

// Arrays of pairs keep mapping order stable; JS objects reorder integer-like keys such as "1".
internal sealed record MappingDto(string From, string To);
internal sealed record ProfileDto(string Name, List<string> Exe, List<MappingDto> Map);
internal sealed record ConfigDto(List<MappingDto> Global, List<ProfileDto> Profiles);

/// <summary>Converts between the stored config and the shape sent over the editor bridge.</summary>
internal static class ConfigMapper
{
    public static ConfigDto ToDto(Config c) => new(
        [.. c.Global.Select(kv => new MappingDto(kv.Key, kv.Value))],
        [.. c.Profiles.Select(p => new ProfileDto(p.Name, ExeCatalog.NormalizeExes(p.Exe), [.. p.Map.Select(kv => new MappingDto(kv.Key, kv.Value))]))]);

    public static Config FromDto(ConfigDto d) => new()
    {
        Global = ToMap(d.Global),
        Profiles = [.. d.Profiles.Select(p => new Profile { Name = p.Name, Exe = ExeCatalog.NormalizeExes(p.Exe), Map = ToMap(p.Map) })],
    };

    private static Dictionary<string, string> ToMap(IEnumerable<MappingDto> rows)
    {
        var map = new Dictionary<string, string>();
        foreach (var row in rows)
            if (!string.IsNullOrWhiteSpace(row.From) && !string.IsNullOrWhiteSpace(row.To)) map[row.From] = row.To;
        return map;
    }
}
