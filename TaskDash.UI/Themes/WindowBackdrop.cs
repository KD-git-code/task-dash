using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace TaskDash.UI.Themes;

/// <summary>
/// Windows 11 Mica (optional). Content colours still come from ThemeManager.
/// Properly extends the DWM frame into the client area so the initial render frame
/// never comes up blank on Windows 11 24H2/26H2.
/// </summary>
public static class WindowBackdrop
{
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_MICA_EFFECT = 1029; // older
    private const int DWMSBT_MAINWINDOW = 2;    // Mica
    private const int DWMSBT_NONE = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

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

            var source = HwndSource.FromHwnd(hwnd);
            if (enableMica && Environment.OSVersion.Version.Build >= 22000)
            {
                // Extend DWM glass frame across the full client area so Mica composes on the very first frame
                var margins = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
                DwmExtendFrameIntoClientArea(hwnd, ref margins);

                int mica = DWMSBT_MAINWINDOW;
                var hr = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref mica, sizeof(int));
                if (hr != 0)
                {
                    int legacy = 1;
                    DwmSetWindowAttribute(hwnd, DWMWA_MICA_EFFECT, ref legacy, sizeof(int));
                }

                if (source?.CompositionTarget != null)
                    source.CompositionTarget.BackgroundColor = Colors.Transparent;
                window.Background = Brushes.Transparent;
            }
            else
            {
                var margins = new MARGINS { Left = 0, Right = 0, Top = 0, Bottom = 0 };
                DwmExtendFrameIntoClientArea(hwnd, ref margins);

                int none = DWMSBT_NONE;
                DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref none, sizeof(int));
                if (System.Windows.Application.Current?.Resources["Theme.Background"] is SolidColorBrush b)
                {
                    window.Background = b;
                    if (source?.CompositionTarget != null)
                        source.CompositionTarget.BackgroundColor = b.Color;
                }
            }
        }
        catch
        {
            if (System.Windows.Application.Current?.Resources["Theme.Background"] is SolidColorBrush b)
                window.Background = b;
        }
    }
}
