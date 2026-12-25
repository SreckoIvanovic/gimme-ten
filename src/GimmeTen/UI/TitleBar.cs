using System.Windows;
using System.Windows.Interop;
using GimmeTen.Services;

namespace GimmeTen.UI;

/// <summary>The title bar of a window, as another part of the blind. Windows 10 can only make it dark or bright.</summary>
internal static class TitleBar
{
    /// <summary>From now until it is closed.</summary>
    public static void Follow(Window window)
    {
        window.SourceInitialized += (_, _) => Paint();
        window.Closed += (_, _) => Look.Updated -= Paint;
        Look.Updated += Paint;

        void Paint()
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            bool usual = Look.Contrast != null; // then Windows knows best
            NativeMethods.SetDwm(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, usual || Look.Theme.IsBright ? 0 : 1);
            NativeMethods.SetDwm(hwnd, NativeMethods.DWMWA_CAPTION_COLOR, usual ? NativeMethods.DWMWA_COLOR_DEFAULT : Number(Look.Theme.Rail));
            NativeMethods.SetDwm(hwnd, NativeMethods.DWMWA_TEXT_COLOR, usual ? NativeMethods.DWMWA_COLOR_DEFAULT : Number(Look.Theme.Chalk));
        }
        static int Number(Rgb c) => c.R | c.G << 8 | c.B << 16;
    }
}
