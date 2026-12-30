using System.Text.Json;

namespace AppKeys;

internal sealed record ImportItem(
    string Key, string Kind, string Name, string Status,
    DateTime? ExistingModified, DateTime ImportedModified, int ExistingRows, int ImportedRows, bool Apply);

/// <summary>Compares an exchange file with the current config and applies the user's per-profile choices.</summary>
internal sealed class ImportPlan
{
    public const string GlobalKey = "global";

    private readonly ExchangeGlobal? _global;
    private readonly List<Profile> _profiles;

    public List<ImportItem> Items { get; }

    public ImportPlan(ExchangeFile file, Config current)
    {
        _profiles = [];
        Items = [];
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in file.Profiles ?? [])
        {
            var exes = ExeCatalog.NormalizeExes(raw.Exe);
            var profile = new Profile
            {
                Id = string.IsNullOrWhiteSpace(raw.Id) ? Guid.NewGuid().ToString() : raw.Id,
                Name = string.IsNullOrWhiteSpace(raw.Name) ? "Imported profile" : raw.Name,
                Modified = raw.Modified == default ? file.ExportedAt : raw.Modified,
                Exe = exes,
                ExePaths = ExchangeFormat.ResolvePaths(exes, raw.ExePaths),
                Macros = Clean(raw.Macros),
                Layer2 = Clean(raw.Layer2),
                Dpi = raw.Dpi?.Clean(),
            };
            if (!seen.Add(profile.Id)) continue;
            _profiles.Add(profile);
            var existing = current.Profiles.FirstOrDefault(p => string.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase));
            Items.Add(Compare(profile.Id, "profile", profile.Name, existing is null ? null : Same(existing, profile), existing?.Modified,
                profile.Modified, Rows(existing?.Macros, existing?.Layer2), Rows(profile.Macros, profile.Layer2)));
        }

        if (file.Global is not null)
        {
            _global = new ExchangeGlobal(file.Global.Modified == default ? file.ExportedAt : file.Global.Modified, Clean(file.Global.Macros), Clean(file.Global.Layer2));
            var same = Fingerprint(_global.Macros, _global.Layer2) == Fingerprint(current.GlobalMacros, current.GlobalLayer2);
            Items.Insert(0, Compare(GlobalKey, "global", "Global", same, current.GlobalModified, _global.Modified, Rows(current.GlobalMacros, current.GlobalLayer2), Rows(_global.Macros, _global.Layer2)));
        }
    }

    // existingSame is null when there is no existing counterpart.
    private static ImportItem Compare(string key, string kind, string name, bool? existingSame, DateTime? existingModified, DateTime importedModified, int existingRows, int importedRows)
    {
        var status = existingSame switch { null => "new", true => "identical", false => "different" };
        var apply = status == "new" || (status == "different" && importedModified > existingModified);
        return new ImportItem(key, kind, name, status, existingModified, importedModified, existingRows, importedRows, apply);
    }

    /// <summary>Applies the chosen keys to the config. Returns how many items changed.</summary>
    public int Apply(Config config, IEnumerable<string> keys)
    {
        var chosen = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
        var applied = 0;
        foreach (var item in Items.Where(i => i.Status != "identical" && chosen.Contains(i.Key)))
        {
            if (item.Kind == "global" && _global is not null)
            {
                config.GlobalMacros = _global.Macros;
                config.GlobalLayer2 = _global.Layer2 ?? [];
                config.GlobalModified = _global.Modified;
            }
            else
            {
                var profile = _profiles.First(p => p.Id == item.Key);
                var at = config.Profiles.FindIndex(p => string.Equals(p.Id, profile.Id, StringComparison.OrdinalIgnoreCase));
                if (at >= 0) { profile.Ring = config.Profiles[at].Ring; config.Profiles[at] = profile; } else config.Profiles.Add(profile);
            }
            applied++;
        }
        return applied;
    }

    private static Dictionary<string, MacroDef> Clean(Dictionary<string, MacroDef>? macros) =>
        ConfigMapper.ToMacros(ConfigMapper.ToRows(macros ?? []));

    private static string Fingerprint(Dictionary<string, MacroDef> macros, Dictionary<string, MacroDef>? layer2) => JsonSerializer.Serialize(new { macros, layer2 });

    private static int Rows(Dictionary<string, MacroDef>? macros, Dictionary<string, MacroDef>? layer2) => (macros?.Count ?? 0) + (layer2?.Count ?? 0);

    // Icon paths differ between machines, so they do not count as a content difference.
    private static bool Same(Profile a, Profile b) =>
        JsonSerializer.Serialize(new { a.Name, a.Exe, a.Macros, a.Layer2, a.Dpi }) == JsonSerializer.Serialize(new { b.Name, b.Exe, b.Macros, b.Layer2, b.Dpi });
}
