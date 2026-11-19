namespace AppKeys;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(true, @"Local\AppKeys.SingleInstance", out var isFirst);
        if (!isFirst)
        {
            // A dead process can keep the mutex alive; only defer to an instance that is still running.
            if (OtherInstanceRunning())
            {
                if (!args.Contains("--startup")) SingleInstance.SignalRunning();
                CrashLog.Write("second launch ignored, another instance is running");
                return;
            }
            CrashLog.Write("mutex held by a dead instance, taking over");
        }

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => CrashLog.Write($"thread exception: {e.Exception}");

        var app = new TrayApp();
        RingWidgets.OpenEditor = app.ShowEditor;
        RingWidgets.OpenTodo = app.ShowTodo;
        using var listener = SingleInstance.Listen(app.ShowEditor);
        if (args.Contains("--settings")) SingleInstance.SignalRunning();
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            CrashLog.Write($"unhandled exception: {e.ExceptionObject}");
            app.Dispose();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => app.Dispose();

        CrashLog.Write(args.Contains("--startup") ? "started (startup)" : "started");
        Application.Run(app);
        CrashLog.Write("exited normally");
    }

    private static bool OtherInstanceRunning()
    {
        using var self = System.Diagnostics.Process.GetCurrentProcess();
        foreach (var p in System.Diagnostics.Process.GetProcessesByName(self.ProcessName))
        {
            using (p)
            {
                try
                {
                    if (p.Id != self.Id && !p.HasExited) return true;
                }
                catch (InvalidOperationException)
                {
                    // Process vanished while checking.
                }
            }
        }
        return false;
    }
}
