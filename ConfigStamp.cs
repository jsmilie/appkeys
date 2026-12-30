using System.Text.Json;

namespace AppKeys;

/// <summary>Assigns profile ids and maintains Modified times. Only the host writes these values.</summary>
internal static class ConfigStamp
{
    public static string Fingerprint(Profile p) =>
        JsonSerializer.Serialize(new { p.Name, p.Exe, p.ExePaths, p.Macros, p.Layer2, p.Ring, p.Dpi });

    public static string GlobalFingerprint(Config c) => JsonSerializer.Serialize(new { c.GlobalMacros, c.GlobalLayer2, c.Ring, c.DoubleTapWindow });

    public static string EngineFingerprint(Config c) =>
        JsonSerializer.Serialize(new
        {
            c.GlobalMacros,
            c.GlobalLayer2,
            c.Ring,
            c.DoubleTapWindow,
            c.Devices,
            Profiles = c.Profiles.Select(p => new { p.Name, p.Exe, p.Macros, p.Layer2, p.Ring, p.Dpi }),
        });

    /// <summary>Fills missing ids and times on a freshly loaded config. Returns true if anything changed.</summary>
    public static bool Fill(Config config, DateTime fallback)
    {
        var changed = false;
        if (config.GlobalModified == default) { config.GlobalModified = fallback; changed = true; }
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in config.Profiles)
        {
            if (string.IsNullOrWhiteSpace(p.Id) || !seen.Add(p.Id))
            {
                p.Id = Guid.NewGuid().ToString();
                seen.Add(p.Id);
                changed = true;
            }
            if (p.Modified == default) { p.Modified = fallback; changed = true; }
        }
        return changed;
    }

    /// <summary>Compares an incoming config with the saved one and bumps Modified only on real content changes.</summary>
    public static void Apply(Config incoming, Config previous)
    {
        var now = DateTime.UtcNow;
        incoming.GlobalModified = GlobalFingerprint(incoming) == GlobalFingerprint(previous) ? previous.GlobalModified : now;
        var before = previous.Profiles.Where(p => p.Id != "").GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in incoming.Profiles)
        {
            if (string.IsNullOrWhiteSpace(p.Id) || !seen.Add(p.Id))
            {
                p.Id = Guid.NewGuid().ToString();
                seen.Add(p.Id);
                p.Modified = now;
            }
            else
                p.Modified = before.TryGetValue(p.Id, out var old) && Fingerprint(old) == Fingerprint(p) ? old.Modified : now;
        }
    }
}
