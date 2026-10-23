using System.Drawing.Imaging;
using System.Security.Cryptography;
using System.Text;

namespace AppKeys;

/// <summary>Extracts exe icons to PNGs under %AppData%\AppKeys\icons, keyed by path and last-write time.</summary>
internal static class IconCache
{
    private static readonly string Folder = System.IO.Path.Combine(ConfigStore.Directory, "icons");

    /// <summary>Returns a PNG data URL, or null when the path is not an existing exe or extraction fails.</summary>
    public static string? GetDataUrl(string path)
    {
        try
        {
            if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return null;

            var key = $"{path.ToLowerInvariant()}|{File.GetLastWriteTimeUtc(path).Ticks}";
            var file = System.IO.Path.Combine(Folder, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..32] + ".png");
            if (!File.Exists(file))
            {
                using var icon = Icon.ExtractAssociatedIcon(path);
                if (icon is null) return null;
                Directory.CreateDirectory(Folder);
                using var bitmap = icon.ToBitmap();
                bitmap.Save(file, ImageFormat.Png);
            }
            return "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(file));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
