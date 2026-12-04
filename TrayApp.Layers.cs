namespace AppKeys;

internal sealed partial class TrayApp
{
    private void OnLayerChanged()
    {
        Apply(swap: true);
        _editor?.PostLayer();
        if (Layers.Active == Layers.Second && !_editorActive)
            _tray.ShowBalloonTip(1500, "AppKeys", "Layer 2", ToolTipIcon.None);
    }
}
