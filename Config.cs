namespace AppKeys;

internal sealed class Profile
{
    /// <summary>Stable identity used to match profiles on import. Assigned by the host.</summary>
    public string Id { get; set; } = "";
    /// <summary>UTC time of the last content change, set by the host.</summary>
    public DateTime Modified { get; set; }
    public string Name { get; set; } = "";
    public List<string> Exe { get; set; } = [];
    /// <summary>Optional full path per exe name (lowercase), used only to extract icons.</summary>
    public Dictionary<string, string> ExePaths { get; set; } = [];
    public Dictionary<string, MacroDef> Macros { get; set; } = [];
    /// <summary>Layer 2 mappings. While layer 2 is active these replace Macros (and the global layer 2 replaces the global Macros).</summary>
    public Dictionary<string, MacroDef> Layer2 { get; set; } = [];
    /// <summary>Overrides of the global Action Ring by position. Positions not listed show the global slot.</summary>
    public List<RingSlot> Ring { get; set; } = [];
    /// <summary>Mouse speeds of this profile; null uses the ones from the device profile.</summary>
    public DpiSetup? Dpi { get; set; }
    /// <summary>Legacy fields, read only to migrate old files into Macros on load.</summary>
    public Dictionary<string, string> Map { get; set; } = [];
    public Dictionary<string, string> Types { get; set; } = [];
}

internal sealed class Config
{
    /// <summary>Mappings applied in every app unless a matching profile overrides them.</summary>
    public Dictionary<string, MacroDef> GlobalMacros { get; set; } = [];
    public Dictionary<string, MacroDef> GlobalLayer2 { get; set; } = [];
    public DateTime GlobalModified { get; set; }
    /// <summary>Show the dot near the pointer while a repeating macro that types text runs. The tray state is not affected.</summary>
    public bool ShowMacroOverlay { get; set; } = true;
    public bool LayerNotice { get; set; } = true;
    /// <summary>Divert the MX Master 4 Actions Ring, extra buttons and thumb wheel so they work as triggers.</summary>
    public bool ActionsRing { get; set; } = true;
    /// <summary>Thumb wheel sensitivity from 1 (very low) to 5 (very high); see SwipeDetector.</summary>
    public int ThumbSensitivity { get; set; } = SwipeDetector.DefaultSensitivity;
    /// <summary>Maximum gap between the first release and second press of a double-tap trigger.</summary>
    public int DoubleTapWindow { get; set; } = InputEngine.DefaultDoubleTapWindow;
    public RingConfig Ring { get; set; } = new();
    public PadConfig Pad { get; set; } = new();
    /// <summary>What the buttons and speeds of each mouse do in every app; see DeviceCatalog.</summary>
    public List<DeviceProfile> Devices { get; set; } = [];
    /// <summary>Legacy, read only to migrate old files into Devices on load.</summary>
    public GMouseConfig? Mouse { get; set; }
    /// <summary>Todo markdown file chosen in Settings. Empty means %AppData%\AppKeys\todo.md.</summary>
    public string TodoPath { get; set; } = "";
    public Dictionary<string, string> Global { get; set; } = [];
    public Dictionary<string, string> GlobalTypes { get; set; } = [];
    public List<Profile> Profiles { get; set; } = [];
}

