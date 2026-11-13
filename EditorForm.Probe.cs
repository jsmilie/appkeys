using static AppKeys.NativeMethods;

namespace AppKeys;

internal sealed partial class EditorForm
{
    private LogiProbe? _probe;

    private void SetProbe(bool on)
    {
        _probe ??= new LogiProbe(Handle, EmitProbeLine);
        if (on) _probe.Start();
        else _probe.Stop();
        Post(new { type = "probeState", on = _probe.Running });
    }

    // The probe also logs from worker threads, so lines are marshalled to the UI thread before posting.
    private void EmitProbeLine(string line)
    {
        var stamped = $"{DateTime.Now:HH:mm:ss.fff}  {line}";
        try
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(() =>
            {
                if (!IsDisposed && _web.CoreWebView2 is not null) Post(new { type = "probeLog", line = stamped });
            });
        }
        catch (InvalidOperationException) { }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_INPUT) _probe?.OnRawInput(m.LParam);
        base.WndProc(ref m);
    }
}
