namespace AppKeys;

/// <summary>Owns the todo window and the reminder timer. Reminders run whenever the tray app does, with the window closed.</summary>
internal sealed class TodoHost : IDisposable
{
    private readonly NotifyIcon _tray;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 30_000 };
    private TodoForm? _form;

    public TodoHost(NotifyIcon tray)
    {
        _tray = tray;
        _timer.Tick += (_, _) => CheckReminders();
        _timer.Start();
    }

    public void Show()
    {
        if (_form is { IsDisposed: false })
        {
            if (_form.WindowState == FormWindowState.Minimized) _form.WindowState = FormWindowState.Normal;
            AppStep.FocusWindow(_form.Handle);
            _form.Activate();
            return;
        }
        _form = new TodoForm();
        _form.Show();
        AppStep.FocusWindow(_form.Handle);
    }

    /// <summary>The path changed in Settings.</summary>
    public void PathChanged(string path)
    {
        if (path == TodoStore.Custom) return;
        TodoStore.Custom = path;
        if (_form is { IsDisposed: false }) _form.Rewatch();
    }

    private void CheckReminders()
    {
        try
        {
            var items = TodoStore.Load();
            var due = items.Where(i => !i.Done && !i.Reminded && DueNow(i.Remind)).ToList();
            if (due.Count == 0) return;
            foreach (var i in due) i.Reminded = true;
            TodoStore.Save(items);
            _tray.ShowBalloonTip(10_000, due.Count == 1 ? "Todo reminder" : $"{due.Count} todo reminders",
                string.Join("\n", due.Take(5).Select(i => i.Text)), ToolTipIcon.Info);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
    }

    private static bool DueNow(string? remind) =>
        DateTime.TryParseExact(remind, "yyyy-MM-ddTHH:mm", null, System.Globalization.DateTimeStyles.None, out var at) && at <= DateTime.Now;

    public void Dispose()
    {
        _timer.Dispose();
        if (_form is { IsDisposed: false }) _form.Close();
    }
}
