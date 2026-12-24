using System.Runtime.InteropServices;

namespace GimmeTen.Services;

internal static class NativeMethods
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

    // ---- windows -------------------------------------------------------------------------------------------------

    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public const uint SWP_NOACTIVATE = 0x10;
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int width, int height, uint flags);

    public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    public const long WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x00000080, WS_CAPTION = 0x00C00000;
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);

    public static void AddExStyle(IntPtr hWnd, long style) =>
        SetWindowLongPtr(hWnd, GWL_EXSTYLE, new IntPtr(GetWindowLongPtr(hWnd, GWL_EXSTYLE).ToInt64() | style));

    public const int DWMWA_TRANSITIONS_FORCEDISABLED = 3, DWMWA_USE_IMMERSIVE_DARK_MODE = 20, DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_DONOTROUND = 1;
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);
    public static void SetDwm(IntPtr hWnd, int attribute, int value) => DwmSetWindowAttribute(hWnd, attribute, ref value, sizeof(int));

    // ---- foreground and keyboard ---------------------------------------------------------------------------------

    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);

    private const int VK_ESCAPE = 0x1B;
    /// <summary>Asked directly, so it works even if the cover did not get the keyboard.</summary>
    public static bool EscIsDown => GetAsyncKeyState(VK_ESCAPE) < 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT { public int Dx, Dy; public uint MouseData, Flags, Time; public IntPtr Extra; }
    // The mouse part is its own struct so that it starts at an address divisible by 8, like in C.
    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint Type; public MOUSEINPUT Mouse; }
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, INPUT[] inputs, int size);

    /// <summary>
    /// Windows lets only the app that got the last input come to the front. An empty mouse movement makes that us;
    /// it moves and clicks nothing. Test this while someone types: when nobody does, it works even without the trick.
    /// </summary>
    public static bool TakeForeground(IntPtr hWnd)
    {
        if (GetForegroundWindow() == hWnd) return true;
        if (!SetForegroundWindow(hWnd) || GetForegroundWindow() != hWnd)
        {
            SendInput(1, [new INPUT()], Marshal.SizeOf<INPUT>());
            SetForegroundWindow(hWnd);
        }
        return GetForegroundWindow() == hWnd;
    }

    // ---- power ---------------------------------------------------------------------------------------------------

    private const uint ES_CONTINUOUS = 0x80000000, ES_DISPLAY_REQUIRED = 0x2;
    [DllImport("kernel32.dll")] private static extern uint SetThreadExecutionState(uint flags);
    /// <summary>Nobody touches the mouse while squatting, but the screen has to stay on.</summary>
    public static void KeepScreenOn(bool on) => SetThreadExecutionState(on ? ES_CONTINUOUS | ES_DISPLAY_REQUIRED : ES_CONTINUOUS);
}
