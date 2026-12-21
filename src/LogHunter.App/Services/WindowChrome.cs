using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using LogHunter.Core;

namespace LogHunter.App.Services;

/// <summary>Applies the Windows 11 dark title bar and caption colour to a window.</summary>
public static class WindowChrome
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void UseDarkTitleBar(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            var enabled = 1;
            DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE (20H2+)
            DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE (older builds)

            var caption = 0x0026150D; // COLORREF 0x00BBGGRR for #0D1526
            DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int)); // DWMWA_CAPTION_COLOR
            var captionText = 0x00F0E8E2; // #E2E8F0
            DwmSetWindowAttribute(hwnd, 36, ref captionText, sizeof(int)); // DWMWA_TEXT_COLOR
            var border = 0x00442A1E; // #1E2A44
            DwmSetWindowAttribute(hwnd, 34, ref border, sizeof(int)); // DWMWA_BORDER_COLOR
        }
        catch (Exception ex)
        {
            Log.Warn("Could not apply the dark title bar: " + ex.Message);
        }
    }
}
