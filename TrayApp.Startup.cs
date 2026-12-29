using Microsoft.Win32;

namespace AppKeys;

// Start with Windows: the HKCU Run key.
internal sealed partial class TrayApp
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupArg = "--startup";
    private const string RunValue = "AppKeys";

    private void ToggleStartup()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key is null) return;
        if (IsStartupEnabled())
            key.DeleteValue(RunValue, throwOnMissingValue: false);
        else
            key.SetValue(RunValue, $"\"{Environment.ProcessPath}\" {StartupArg}");
        _startupItem.Checked = IsStartupEnabled();
    }

    private static bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunValue) is not null;
    }
}
