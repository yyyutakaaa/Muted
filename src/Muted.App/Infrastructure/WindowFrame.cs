using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace Muted.App.Infrastructure;

/// <summary>Gives the edge that Windows draws around a window the colours of the page in it.</summary>
internal static class WindowFrame
{
    private const int DarkMode = 20;
    private const int CaptionColor = 35;
    private const int TextColor = 36;
    private const int Corners = 33;
    private const int RoundCorners = 2;

    /// <summary>Call it when the window has a handle, and again when the theme changes.</summary>
    public static void Tint(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero ||
            window.TryFindResource("PageBrush") is not SolidColorBrush page ||
            window.TryFindResource("TextBrush") is not SolidColorBrush text)
        {
            return;
        }

        // Windows 10 knows the first one only, and then draws its own dark or light bar.
        Set(handle, DarkMode, IsDark(page.Color) ? 1 : 0);
        Set(handle, CaptionColor, ColorRef(page.Color));
        Set(handle, TextColor, ColorRef(text.Color));

        // A window that draws its own title bar has to ask for them. Windows 10 leaves it square.
        Set(handle, Corners, RoundCorners);
    }

    private static bool IsDark(Color color) => (0.2126 * color.R) + (0.7152 * color.G) + (0.0722 * color.B) < 128;

    /// <summary>Windows writes a colour as blue, green, red.</summary>
    internal static int ColorRef(Color color) => color.R | (color.G << 8) | (color.B << 16);

    private static void Set(IntPtr handle, int attribute, int value) =>
        _ = DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int));

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
