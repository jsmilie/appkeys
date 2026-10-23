using System.Reflection;

namespace AppKeys;

/// <summary>The AppKeys icon embedded from assets\AppKeys.ico, loaded at the size the caller needs so it stays sharp at any DPI.</summary>
internal static class AppIcon
{
    public static Icon Small() => Load(SystemInformation.SmallIconSize);

    public static Icon Large() => Load(SystemInformation.IconSize);

    private static Icon Load(Size size)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AppKeys.ico")
            ?? throw new InvalidOperationException("AppKeys.ico is not embedded.");
        return new Icon(stream, size);
    }
}
