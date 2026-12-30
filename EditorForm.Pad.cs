using System.Text.Json;

namespace AppKeys;

// The macro pad: its status, its layout, and which key was pressed.
internal sealed partial class EditorForm
{
    private readonly SynchronizationContext _padUi = UiThread.Context();

    private void StartPad()
    {
        PadScreen.StatusChanged += PostPad;
        PadScreen.Pressed += PostPadPress;
        PadScreen.Layout.Changed += OnPadLayoutChanged;
    }

    private void StopPad()
    {
        StopPadDemo();
        _demoTimer.Dispose();
        PadScreen.StatusChanged -= PostPad;
        PadScreen.Pressed -= PostPadPress;
        PadScreen.Layout.Changed -= OnPadLayoutChanged;
    }

    private void PostPad(PadStatus status)
    {
        if (_web.CoreWebView2 is null || IsDisposed) return;
        Post(new { type = "padStatus", state = status.State, name = status.Name });
    }

    private void PostPadPress(PadPress press)
    {
        if (_web.CoreWebView2 is null || IsDisposed || ActiveForm != this) return;
        Post(new { type = "padPress", index = press.Index, turned = press.Turned });
    }

    private void OnPadLayoutChanged() => _padUi.Post(_ => PostPadLayout(), null);

    private void PostPadLayout(string message = "")
    {
        if (_web.CoreWebView2 is null || IsDisposed) return;
        var state = PadScreen.Layout.State;
        var layout = state.Layout is not { } pad ? null : new { pad.Name, pad.Dials, actions = pad.Codes.Select(PadActions.FromCode), hasDefault = pad.Default() is not null };
        Post(new { type = "padLayout", layout, state.Saving, state.Differs, state.Failed, message });
    }

    private void HandlePad(JsonElement message)
    {
        switch (message.GetProperty("action").GetString())
        {
            case "set":
                if (message.GetProperty("value").Deserialize<PadAction>(Json) is { } action && PadActions.ToCode(action) is { } code)
                    PadScreen.Layout.Set(message.GetProperty("slot").GetInt32(), code);
                else
                    PostPadLayout("The pad can't send that key. Choose another one.");
                break;
            case "restore": PadScreen.Layout.Restore(); break;
            case "keep": PadScreen.Layout.Keep(); break;
            case "revert": PadScreen.Layout.Revert(); break;
            case "apply":
                if (message.GetProperty("pad").Deserialize<PadLayout>(Json) is { } layout) PadScreen.Layout.Apply(layout);
                break;
            case "export":
                if (PadScreen.Layout.State.Layout is { } current) SaveDeviceFile(current.Name, DeviceFile.Write(current));
                break;
        }
    }
}