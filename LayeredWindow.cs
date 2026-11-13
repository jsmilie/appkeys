using System.Runtime.InteropServices;

namespace AppKeys;

/// <summary>Pushes a premultiplied ARGB bitmap to a layered window, so the window has per-pixel alpha and transparent pixels let clicks through.</summary>
internal static class LayeredWindow
{
    private const int UlwAlpha = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction { public byte Op, Flags, SourceAlpha, AlphaFormat; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref Point dst, ref Size size, IntPtr hdcSrc, ref Point src, int key, ref BlendFunction blend, int flags);

    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);

    public static void Update(IntPtr hwnd, Bitmap bitmap, Point location)
    {
        var screen = GetDC(IntPtr.Zero);
        var mem = CreateCompatibleDC(screen);
        var hbmp = bitmap.GetHbitmap(Color.FromArgb(0));
        var old = SelectObject(mem, hbmp);
        try
        {
            var size = bitmap.Size;
            var src = Point.Empty;
            var blend = new BlendFunction { Op = 0, SourceAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(hwnd, screen, ref location, ref size, mem, ref src, 0, ref blend, UlwAlpha);
        }
        finally
        {
            SelectObject(mem, old);
            DeleteObject(hbmp);
            DeleteDC(mem);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }
}
