namespace AppKeys;

internal sealed class Profile
{
    public string Name { get; set; } = "";
    public List<string> Exe { get; set; } = [];
    /// <summary>Optional full path per exe name (lowercase), used only to extract icons.</summary>
    public Dictionary<string, string> ExePaths { get; set; } = [];
    public Dictionary<string, string> Map { get; set; } = [];
    /// <summary>Output type per trigger (from text); triggers not listed are 'key'.</summary>
    public Dictionary<string, string> Types { get; set; } = [];
}

internal sealed class Config
{
    /// <summary>Mappings applied in every app unless a matching profile overrides them.</summary>
    public Dictionary<string, string> Global { get; set; } = [];
    public Dictionary<string, string> GlobalTypes { get; set; } = [];
    public List<Profile> Profiles { get; set; } = [];
}

