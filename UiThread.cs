namespace AppKeys;

internal static class UiThread
{
    /// <summary>
    /// The way back to the UI thread; call on the UI thread. While the app is still starting, Current can be a plain
    /// SynchronizationContext, whose Post runs on a background thread, so only the WinForms one is accepted.
    /// </summary>
    public static SynchronizationContext Context() =>
        SynchronizationContext.Current as WindowsFormsSynchronizationContext ?? new WindowsFormsSynchronizationContext();
}