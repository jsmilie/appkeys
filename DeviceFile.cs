using System.Text.Json;

namespace AppKeys;

/// <summary>Reads and writes the .appkeys-device.json file, which holds one device profile. It can also describe a mouse AppKeys does not know yet.</summary>
internal static class DeviceFile
{
    private const string FormatName = "appkeys-device";
    private const int CurrentVersion = 1;
    public const string Extension = ".appkeys-device.json";
    public const string DialogFilter = "AppKeys device profile (*.appkeys-device.json)|*.appkeys-device.json";

    private sealed record Envelope(string Format, int Version, DeviceProfile? Device, PadLayout? Pad = null);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Write(DeviceProfile device) =>
        JsonSerializer.Serialize(new Envelope(FormatName, CurrentVersion, device), Options);

    public static string Write(PadLayout pad) =>
        JsonSerializer.Serialize(new Envelope(FormatName, CurrentVersion, null, pad), Options);

    public static DeviceProfile Read(string json) =>
        (Open(json).Device is { } device ? DeviceCatalog.Clean(device) : null) ?? throw new ExchangeException("That file describes no mouse buttons AppKeys can use.");

    /// <summary>The macro pad layout in the file, or null when it describes a mouse.</summary>
    public static PadLayout? ReadPad(string json)
    {
        var pad = Open(json).Pad;
        if (pad is { Valid: false }) throw new ExchangeException("That file holds no layout AppKeys can use.");
        return pad;
    }

    private static Envelope Open(string json)
    {
        Envelope? file;
        try { file = JsonSerializer.Deserialize<Envelope>(json, Options); }
        catch (JsonException) { throw new ExchangeException("That file is not a valid AppKeys device profile."); }
        if (file is null || file.Format != FormatName) throw new ExchangeException("That file is not an AppKeys device profile.");
        if (file.Version != CurrentVersion)
            throw new ExchangeException($"That file uses format version {file.Version}. This version of AppKeys reads version {CurrentVersion}.");
        return file;
    }
}
