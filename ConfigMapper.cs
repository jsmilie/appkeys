namespace AppKeys;

// Arrays of pairs keep mapping order stable; JS objects reorder integer-like keys such as "1".
internal sealed record MappingDto(string From, MacroDef Macro);
internal sealed record ProfileDto(string Name, List<string> Exe, List<MappingDto> Map, Dictionary<string, string>? ExePaths = null, string? Id = null, DateTime? Modified = null, List<RingSlot>? Ring = null, List<MappingDto>? Layer2 = null, DpiSetup? Dpi = null);
internal sealed record ConfigDto(List<MappingDto> Global, List<ProfileDto> Profiles, DateTime? GlobalModified = null, bool? ShowMacroOverlay = null, bool? ActionsRing = null, RingConfig? Ring = null, string? TodoPath = null, int? ThumbSensitivity = null, int? DoubleTapWindow = null, List<MappingDto>? GlobalLayer2 = null, bool? LayerNotice = null, PadConfig? Pad = null, List<DeviceProfile>? Devices = null);

/// <summary>Converts between the stored config and the shape sent over the editor bridge.</summary>
internal static class ConfigMapper
{
    public static ConfigDto ToDto(Config c) => new(
        ToRows(c.GlobalMacros),
        [.. c.Profiles.Select(p =>
        {
            var exes = ExeCatalog.NormalizeExes(p.Exe);
            return new ProfileDto(p.Name, exes, ToRows(p.Macros), KeepPaths(exes, p.ExePaths), p.Id, p.Modified, p.Ring, ToRows(p.Layer2), p.Dpi?.Clean());
        })],
        c.GlobalModified,
        c.ShowMacroOverlay,
        c.ActionsRing,
        c.Ring,
        c.TodoPath,
        c.ThumbSensitivity,
        c.DoubleTapWindow,
        ToRows(c.GlobalLayer2),
        c.LayerNotice,
        c.Pad.Clean(),
        DeviceCatalog.Clean(c.Devices));

    public static Config FromDto(ConfigDto d) => new()
    {
        GlobalMacros = ToMacros(d.Global),
        GlobalLayer2 = ToMacros(d.GlobalLayer2 ?? []),
        GlobalModified = d.GlobalModified ?? default,
        ShowMacroOverlay = d.ShowMacroOverlay ?? true,
        LayerNotice = d.LayerNotice ?? true,
        ActionsRing = d.ActionsRing ?? true,
        Ring = CleanRing(d.Ring),
        Pad = (d.Pad ?? new PadConfig()).Clean(),
        Devices = DeviceCatalog.Clean(d.Devices),
        TodoPath = d.TodoPath?.Trim() ?? "",
        ThumbSensitivity = Math.Clamp(d.ThumbSensitivity ?? SwipeDetector.DefaultSensitivity, SwipeDetector.MinSensitivity, SwipeDetector.MaxSensitivity),
        DoubleTapWindow = Math.Clamp(d.DoubleTapWindow ?? InputEngine.DefaultDoubleTapWindow, InputEngine.MinDoubleTapWindow, InputEngine.MaxDoubleTapWindow),
        Profiles = [.. d.Profiles.Select(p =>
        {
            var exes = ExeCatalog.NormalizeExes(p.Exe);
            return new Profile
            {
                Id = p.Id ?? "", Modified = p.Modified ?? default,
                Name = p.Name, Exe = exes, Macros = ToMacros(p.Map), Layer2 = ToMacros(p.Layer2 ?? []), ExePaths = KeepPaths(exes, p.ExePaths),
                Ring = RingLayout.CleanSlots(p.Ring ?? [], keepBlank: true),
                Dpi = p.Dpi?.Clean(),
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
        var clean = new RingConfig();
        RingLookStore.Clean(ring, clean);
        clean.Slots = RingLayout.CleanSlots(ring?.Slots ?? [], keepBlank: false);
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
