namespace AppKeys;

internal sealed partial class TrayApp
{
    private void OnLayerChanged()
    {
        Apply(swap: true);
        _editor?.PostLayer();
        if (_config.LayerNotice)
            _tray.ShowBalloonTip(1500, "AppKeys", $"Layer {Layers.Active}", ToolTipIcon.None);
    }
}
