using System.Runtime.InteropServices;
using System.Text;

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

    public const int DWMWA_TRANSITIONS_FORCEDISABLED = 3, DWMWA_USE_IMMERSIVE_DARK_MODE = 20, DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_DONOTROUND = 1,
        DWMWA_CAPTION_COLOR = 35, DWMWA_TEXT_COLOR = 36, DWMWA_COLOR_DEFAULT = -1;
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);
    public static void SetDwm(IntPtr hWnd, int attribute, int value) => DwmSetWindowAttribute(hWnd, attribute, ref value, sizeof(int));

    [StructLayout(LayoutKind.Sequential)] private struct DWM_BLURBEHIND { public uint Flags; public int Enable; public IntPtr Region; public int OnMaximized; }
    [DllImport("dwmapi.dll")] private static extern int DwmEnableBlurBehindWindow(IntPtr hWnd, ref DWM_BLURBEHIND blur);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);

    /// <summary>
    /// Where the window draws nothing, what is behind it can be seen. Asked to blur an empty part of it, Windows blurs nothing
    /// but begins to look at how opaque every pixel is.
    /// </summary>
    public static void LetThrough(IntPtr hWnd)
    {
        const uint enable = 1, region = 2;
        var nothing = CreateRectRgn(0, 0, -1, -1);
        var blur = new DWM_BLURBEHIND { Flags = enable | region, Enable = 1, Region = nothing };
        DwmEnableBlurBehindWindow(hWnd, ref blur);
        DeleteObject(nothing);
    }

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
            Touch.IsOurs(LastInput, Uptime);
            SendInput(1, [new INPUT()], Marshal.SizeOf<INPUT>());
            SetForegroundWindow(hWnd);
        }
        return GetForegroundWindow() == hWnd;
    }

    // ---- what is going on ----------------------------------------------------------------------------------------

    [DllImport("kernel32.dll")] private static extern ulong GetTickCount64();
    /// <summary>Since the computer was started, including the time it slept.</summary>
    public static TimeSpan Uptime => TimeSpan.FromMilliseconds(GetTickCount64());

    [StructLayout(LayoutKind.Sequential)] private struct LASTINPUTINFO { public uint Size, Time; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
    /// <summary>On the clock of <see cref="Uptime"/>. Also the one that this app made itself.</summary>
    private static TimeSpan LastInput
    {
        get
        {
            var info = new LASTINPUTINFO { Size = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref info)) return Uptime;
            ulong now = GetTickCount64();
            return TimeSpan.FromMilliseconds(now - unchecked((uint)now - info.Time));
        }
    }
    private static readonly LastTouch Touch = new();
    /// <summary>Since somebody touched the mouse or the keyboard.</summary>
    public static TimeSpan Idle => Uptime - Touch.Of(LastInput);

    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
    /// <summary>What Windows itself uses to hold back notifications: 2 = something fills the screen, 3 = a game, 4 = a presentation.</summary>
    public static int NotificationState => SHQueryUserNotificationState(out int state) == 0 ? state : 0;

    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder name, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? kind, string? title);

    public static string ClassName(IntPtr hWnd)
    {
        var name = new System.Text.StringBuilder(128);
        GetClassName(hWnd, name, name.Capacity);
        return name.ToString();
    }

    /// <summary>The window covers its whole screen and has no title bar.</summary>
    public static bool IsFullscreen(IntPtr hWnd)
    {
        var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(MonitorFromWindow(hWnd, 2), ref info) || !GetWindowRect(hWnd, out var r)) return false;
        bool covers = r.Left <= info.Monitor.Left && r.Top <= info.Monitor.Top && r.Right >= info.Monitor.Right && r.Bottom >= info.Monitor.Bottom;
        return covers && (GetWindowLongPtr(hWnd, GWL_STYLE).ToInt64() & WS_CAPTION) != WS_CAPTION;
    }

    [StructLayout(LayoutKind.Sequential)] private struct PROCESS_BASIC_INFORMATION { public IntPtr ExitStatus, Environment, Affinity, Priority, Id, Parent; }
    [DllImport("ntdll.dll")] private static extern int NtQueryInformationProcess(IntPtr process, int what, ref PROCESS_BASIC_INFORMATION answer, int size, out int length);
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000; // Windows allows that even for programs that run as administrator
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, int id);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int length);

    /// <summary>Id of the process that started this one, or 0.</summary>
    public static int ParentOf(int process)
    {
        var handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, process);
        if (handle == IntPtr.Zero) return 0;
        var answer = new PROCESS_BASIC_INFORMATION();
        int problem = NtQueryInformationProcess(handle, 0, ref answer, Marshal.SizeOf<PROCESS_BASIC_INFORMATION>(), out _);
        CloseHandle(handle);
        return problem == 0 ? (int)answer.Parent : 0;
    }

    /// <summary>The file of a running program, or null.</summary>
    public static string? PathOf(int process)
    {
        var handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, process);
        if (handle == IntPtr.Zero) return null;
        var path = new StringBuilder(1024);
        int length = path.Capacity;
        bool known = QueryFullProcessImageName(handle, 0, path, ref length);
        CloseHandle(handle);
        return known ? path.ToString() : null;
    }

    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);

    // ---- packaging -----------------------------------------------------------------------------------------------

    private const int APPMODEL_ERROR_NO_PACKAGE = 15700;
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetCurrentPackageFullName(ref int length, System.Text.StringBuilder? name);
    /// <summary>True when running from an MSIX package (the Microsoft Store build).</summary>
    public static bool IsPackaged()
    {
        int length = 0;
        return GetCurrentPackageFullName(ref length, null) != APPMODEL_ERROR_NO_PACKAGE;
    }

    // ---- power ---------------------------------------------------------------------------------------------------

    private const uint ES_CONTINUOUS = 0x80000000, ES_DISPLAY_REQUIRED = 0x2;
    [DllImport("kernel32.dll")] private static extern uint SetThreadExecutionState(uint flags);
    /// <summary>Nobody touches the mouse while squatting, but the screen has to stay on.</summary>
    public static void KeepScreenOn(bool on) => SetThreadExecutionState(on ? ES_CONTINUOUS | ES_DISPLAY_REQUIRED : ES_CONTINUOUS);

    private const int SystemExecutionState = 16;
    [DllImport("powrprof.dll")] private static extern int CallNtPowerInformation(int what, IntPtr input, int inputSize, out uint answer, int size);
    /// <summary>Whether any program has asked for that.</summary>
    public static bool ScreenIsKeptOn =>
        CallNtPowerInformation(SystemExecutionState, IntPtr.Zero, 0, out uint state, sizeof(uint)) == 0 && (state & ES_DISPLAY_REQUIRED) != 0;

    [DllImport("psapi.dll")] private static extern bool EmptyWorkingSet(IntPtr process);
    /// <summary>A break draws on whole screens, which takes far more memory than waiting for the next one. Until then others can have it.</summary>
    public static void GiveMemoryBack()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        EmptyWorkingSet(new IntPtr(-1)); // this process
    }
}
