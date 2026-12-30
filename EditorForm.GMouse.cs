using System.Text.Json;

namespace AppKeys;

// Device profiles: connection status, which button is pressed, and the file dialogs. The page applies an import itself and saves as usual.
internal sealed partial class EditorForm
{
    private void StartGMouse() => GMouse.StatusChanged += PostGMouse;

    private void StopGMouse() => GMouse.StatusChanged -= PostGMouse;

    private void PostGMouse(GMouseStatus status)
    {
        if (_web.CoreWebView2 is null || IsDisposed) return;
        Post(new { type = "gmouseStatus", state = status.State, name = status.Name });
    }

    /// <summary>Lets the device page show which button was pressed.</summary>
    public void PostMouseButton(string name)
    {
        if (_web.CoreWebView2 is null || IsDisposed) return;
        Post(new { type = "mouseButton", name });
    }

    // The page sends the profile along, because its latest changes may not be saved yet.
    private void ExportDevice(JsonElement element)
    {
        if (element.Deserialize<DeviceProfile>(Json) is not { } raw || DeviceCatalog.Clean(raw) is not { } device) return;
        SaveDeviceFile(device.Name, DeviceFile.Write(device));
    }

    private void SaveDeviceFile(string name, string text)
    {
        var invalid = Path.GetInvalidFileNameChars();
        using var dialog = new SaveFileDialog
        {
            Filter = DeviceFile.DialogFilter,
            Title = "Export device profile",
            FileName = new string([.. name.Select(c => invalid.Contains(c) ? '_' : c)]) + DeviceFile.Extension,
            OverwritePrompt = true,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllText(dialog.FileName, text);
            Post(new { type = "exchangeDone", message = $"Exported to {Path.GetFileName(dialog.FileName)}" });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Post(new { type = "exchangeError", message = ex.Message });
        }
    }

    private void ImportDevice()
    {
        using var dialog = new OpenFileDialog { Filter = DeviceFile.DialogFilter, Title = "Import device profile" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var text = File.ReadAllText(dialog.FileName);
            var file = Path.GetFileName(dialog.FileName);
            if (DeviceFile.ReadPad(text) is { } pad) Post(new { type = "padPreview", file, pad });
            else Post(new { type = "devicePreview", file, device = DeviceFile.Read(text) });
        }
        catch (Exception ex) when (ex is ExchangeException or IOException or UnauthorizedAccessException)
        {
            Post(new { type = "exchangeError", message = ex.Message });
        }
    }
}
