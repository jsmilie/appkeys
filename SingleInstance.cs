namespace AppKeys;

/// <summary>A second launch tells the running instance to show the editor instead of exiting silently.</summary>
internal static class SingleInstance
{
    private const string EventName = @"Local\AppKeys.ShowEditor";

    /// <summary>True when a running instance was signaled.</summary>
    public static bool SignalRunning()
    {
        try
        {
            using var signal = EventWaitHandle.OpenExisting(EventName);
            return signal.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            return false;
        }
    }

    /// <summary>Runs onSignal on the calling thread's UI context each time a later launch signals this instance.</summary>
    public static IDisposable Listen(Action onSignal)
    {
        var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
        var wait = ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => ui.Post(_ => onSignal(), null), null, Timeout.Infinite, executeOnlyOnce: false);
        return new Listener(signal, wait);
    }

    private sealed class Listener(EventWaitHandle signal, RegisteredWaitHandle wait) : IDisposable
    {
        public void Dispose()
        {
            wait.Unregister(null);
            signal.Dispose();
        }
    }
}
