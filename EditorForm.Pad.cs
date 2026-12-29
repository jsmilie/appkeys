namespace AppKeys;

internal sealed partial class EditorForm
{
    private void StartPad() => PadScreen.StatusChanged += PostPad;

    private void StopPad() => PadScreen.StatusChanged -= PostPad;

    private void PostPad(PadStatus status)
    {
        if (_web.CoreWebView2 is null || IsDisposed) return;
        Post(new { type = "padStatus", state = status.State, name = status.Name });
    }
}
