using System.Reflection;

namespace AppKeys;

/// <summary>Build version plus whether this copy runs from an install or from a dev build.</summary>
internal static class AppVersion
{
    public static string Text { get; } = Build();

    private static string Build()
    {
        var info = typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var programFiles = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }
            .Select(Environment.GetFolderPath);
        bool installed = programFiles.Any(p => AppContext.BaseDirectory.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        return $"{info} ({(installed ? "installed" : "dev")})";
    }
}
