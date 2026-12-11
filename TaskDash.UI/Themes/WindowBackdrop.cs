using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace TaskDash.UI.Themes;

/// <summary>
/// Windows 11 Mica (optional). Content colours still come from ThemeManager.
/// Falls back silently on unsupported OS / failure.
/// </summary>
public static class WindowBackdrop
{
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_MICA_EFFECT = 1029; // older
    private const int DWMSBT_MAINWINDOW = 2;    // Mica
    private const int DWMSBT_NONE = 1;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public static void Apply(Window window, bool enableMica, bool dark)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero)
            {
                window.SourceInitialized += (_, _) => Apply(window, enableMica, dark);
                return;
            }

            int darkMode = dark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

            if (enableMica)
            {
                int mica = DWMSBT_MAINWINDOW;
                var hr = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref mica, sizeof(int));
                if (hr != 0)
                {
                    int legacy = 1;
                    DwmSetWindowAttribute(hwnd, DWMWA_MICA_EFFECT, ref legacy, sizeof(int));
                }
                // Let DWM paint backdrop; keep window bg transparent-ish
                window.Background = Brushes.Transparent;
            }
            else
            {
                int none = DWMSBT_NONE;
                DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref none, sizeof(int));
                if (System.Windows.Application.Current?.Resources["Theme.Background"] is SolidColorBrush b)
                    window.Background = b;
            }
        }
        catch
        {
            // Solid theme background fallback
            if (System.Windows.Application.Current?.Resources["Theme.Background"] is SolidColorBrush b)
                window.Background = b;
        }
    }
}
