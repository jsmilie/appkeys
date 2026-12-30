using System.Text.Json;

namespace AppKeys;

internal sealed record ExchangeProfile(string Id, string Name, DateTime Modified, List<string> Exe, Dictionary<string, string> ExePaths, Dictionary<string, MacroDef> Macros, Dictionary<string, MacroDef>? Layer2 = null, DpiSetup? Dpi = null);
internal sealed record ExchangeGlobal(DateTime Modified, Dictionary<string, MacroDef> Macros, Dictionary<string, MacroDef>? Layer2 = null);
internal sealed record ExchangeFile(string Format, int Version, DateTime ExportedAt, ExchangeGlobal? Global, List<ExchangeProfile>? Profiles);

internal sealed class ExchangeException(string message) : Exception(message);

/// <summary>Reads and writes the .appkeys.json exchange file. Paths under the user folder are stored as env var tokens.</summary>
internal static class ExchangeFormat
{
    public const string FormatName = "appkeys-profiles";
    public const int CurrentVersion = 1;
    public const string Extension = ".appkeys.json";
    public const string DialogFilter = "AppKeys profile (*.appkeys.json)|*.appkeys.json";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // Most specific first: LOCALAPPDATA and APPDATA both live under USERPROFILE.
    private static readonly string[] TokenNames = ["LOCALAPPDATA", "APPDATA", "USERPROFILE"];

    public static string Write(Config config, string scope)
    {
        ExchangeGlobal? global = null;
        List<ExchangeProfile>? profiles = null;
        if (scope == "global" || scope == "all")
            global = new ExchangeGlobal(config.GlobalModified, TokenizeApps(config.GlobalMacros), TokenizeApps(config.GlobalLayer2));
        if (scope == "all")
            profiles = [.. config.Profiles.Select(ToExchange)];
        else if (scope != "global")
        {
            var match = config.Profiles.FirstOrDefault(p => p.Id == scope) ?? throw new ExchangeException("That profile no longer exists.");
            profiles = [ToExchange(match)];
        }
        return JsonSerializer.Serialize(new ExchangeFile(FormatName, CurrentVersion, DateTime.UtcNow, global, profiles), Options);
    }

    public static ExchangeFile Read(string json)
    {
        ExchangeFile? file;
        try { file = JsonSerializer.Deserialize<ExchangeFile>(json, Options); }
        catch (JsonException) { throw new ExchangeException("That file is not a valid AppKeys profile file."); }
        if (file is null || file.Format != FormatName) throw new ExchangeException("That file is not an AppKeys profile file.");
        if (file.Version != CurrentVersion)
            throw new ExchangeException($"That file uses format version {file.Version}. This version of AppKeys reads version {CurrentVersion}.");
        if (file.Global is null && file.Profiles is not { Count: > 0 }) throw new ExchangeException("That file has no profiles in it.");
        return file;
    }

    private static ExchangeProfile ToExchange(Profile p) => new(
        p.Id, p.Name, p.Modified, p.Exe,
        p.ExePaths.ToDictionary(kv => kv.Key, kv => Tokenize(kv.Value)), TokenizeApps(p.Macros), TokenizeApps(p.Layer2), p.Dpi);

    // App blocks hold exe paths, so they get the same user-folder tokens as profile exe paths.
    private static Dictionary<string, MacroDef> TokenizeApps(Dictionary<string, MacroDef> macros) =>
        macros.ToDictionary(kv => kv.Key, kv => kv.Value with
        {
            Actions = [.. kv.Value.Actions.Select(a => a.Type == MacroTypes.App ? a with { Value = Tokenize(a.Value) } : a)],
        });

    public static string Tokenize(string path)
    {
        foreach (var name in TokenNames)
        {
            var root = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(root)) continue;
            root = root.TrimEnd('\\');
            if (path.Length > root.Length && path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase))
                return $"%{name}%" + path[root.Length..];
        }
        return path;
    }

    /// <summary>Expands tokens and drops paths that do not exist on this machine.</summary>
    public static Dictionary<string, string> ResolvePaths(IEnumerable<string> exes, Dictionary<string, string>? paths)
    {
        var kept = new Dictionary<string, string>();
        foreach (var exe in exes)
        {
            if (paths is null || !paths.TryGetValue(exe, out var raw) || string.IsNullOrWhiteSpace(raw)) continue;
            var path = Environment.ExpandEnvironmentVariables(raw);
            if (File.Exists(path)) kept[exe] = path;
        }
        return kept;
    }
}
