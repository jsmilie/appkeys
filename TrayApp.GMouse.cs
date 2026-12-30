namespace AppKeys;

// Runs the device profiles: which mouse is in use, what its buttons do and which speeds the current profile uses.
internal sealed partial class TrayApp
{
    private readonly GMouse _gmouse;
    private string _deviceModel = "";

    /// <summary>The mouse that was connected last, so its mappings stay in place while it sleeps.</summary>
    private DeviceProfile? ActiveDevice =>
        _config.Devices.FirstOrDefault(d => d.Enabled && d.Model == _deviceModel) ?? _config.Devices.FirstOrDefault(d => d.Enabled);

    private void OnDeviceButton(int vk, bool down)
    {
        if (down && _editorActive) _editor?.PostMouseButton(ModKeys.KeyName(vk));
        _engine.HandleVirtual(vk, down);
    }

    private void OnGMouseStatus(GMouseStatus status)
    {
        if (status.State != "connected") return;
        _battery.Refresh();
        if (status.Name == ActiveDevice?.Model) return;
        _deviceModel = status.Name;
        _maps.Clear();
        Apply();
    }

    // With AppKeys turned off the mouse goes back to its stored profile, otherwise its G buttons would do nothing.
    private void UpdateGMouse() => _gmouse.Use(_engine.Enabled ? [.. _config.Devices.Where(d => d.Enabled)] : []);

    private void UpdateDpi(Profile? profile) => MouseDpi.Use((profile?.Dpi ?? ActiveDevice?.Dpi ?? DpiSetup.Default).Clean());
}
