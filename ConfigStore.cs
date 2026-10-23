using System.Text.Json;

namespace AppKeys;

internal sealed class ConfigStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    public static string Directory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppKeys");

    public static string Path_ { get; } = System.IO.Path.Combine(Directory, "profiles.json");

    public static Config Load(out string? error)
    {
        error = null;
        try
        {
            if (!File.Exists(Path_)) Save(Sample());
            using var stream = File.OpenRead(Path_);
            var config = JsonSerializer.Deserialize<Config>(stream, Options) ?? new Config();
            MacroMigration.Apply(config);
            return config;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return new Config();
        }
    }

    public static void Save(Config config)
    {
        System.IO.Directory.CreateDirectory(Directory);
        File.WriteAllText(Path_, JsonSerializer.Serialize(config, Options));
    }

    private static Config Sample() => new()
    {
        Global = new() { ["CapsLock"] = "Escape" },
        Profiles =
        [
            new Profile
            {
                Name = "Browser",
                Exe = ["chrome.exe", "msedge.exe", "firefox.exe"],
                Map = new() { ["XButton1"] = "Ctrl+Shift+Tab", ["XButton2"] = "Ctrl+Tab" },
            },
        ],
    };
}
