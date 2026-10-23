namespace AppKeys;

internal sealed class Profile
{
    public string Name { get; set; } = "";
    public List<string> Exe { get; set; } = [];
    public Dictionary<string, string> Map { get; set; } = [];
}

internal sealed class Config
{
    /// <summary>Mappings applied in every app unless a matching profile overrides them.</summary>
    public Dictionary<string, string> Global { get; set; } = [];
    public List<Profile> Profiles { get; set; } = [];
}

