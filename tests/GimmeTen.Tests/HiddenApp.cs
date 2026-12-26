using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

namespace GimmeTen.Tests;

/// <summary>
/// The app itself, started the way people start it, but on a desktop of its own. Windows can have several of them and shows only
/// one, so a break can cover a screen and take the keyboard there, and whoever runs the tests doesn't notice anything. The camera
/// is never opened.
/// </summary>
internal sealed class HiddenApp : IDisposable
{
    private readonly string _name = "GimmeTen" + Guid.NewGuid().ToString("N")[..12];
    private readonly IntPtr _desktop;
    private readonly Process _app;
    private readonly string _folder, _command;

    /// <param name="folder">For its settings, its statistics and its log.</param>
    /// <param name="switches">See <see cref="AppOptions"/>.</param>
    public HiddenApp(string folder, params string[] switches)
    {
        var options = AppOptions.Parse(switches);
        if (options.NoCamera == null || options.Unknown.Count > 0) throw new ArgumentException("this could open the camera");

        Directory.CreateDirectory(_folder = folder);
        _command = $"\"{Path.Combine(AppContext.BaseDirectory, "GimmeTen.exe")}\" {string.Join(' ', switches)} --mute --data \"{folder}\"";
        _desktop = CreateDesktop(_name, IntPtr.Zero, IntPtr.Zero, 0, GenericAll, IntPtr.Zero);
        if (_desktop == IntPtr.Zero) throw new Win32Exception();
        try { _app = Start(_command); }
        catch { CloseDesktop(_desktop); throw; }
    }

    private Process Start(string command)
    {
        var start = new STARTUPINFO { Size = Marshal.SizeOf<STARTUPINFO>(), Desktop = @"WinSta0\" + _name };
        if (!CreateProcess(null, new StringBuilder(command), IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, null, ref start, out var started)) throw new Win32Exception();
        var process = Process.GetProcessById(started.ProcessId);
        _ = process.SafeHandle; // without this there is no exit code later
        CloseHandle(started.Process);
        CloseHandle(started.Thread);
        return process;
    }

    /// <summary>Starts it a second time, which opens the settings of the first one, and presses a button in there.</summary>
    public async Task PressInSettings(string button)
    {
        using (var second = Start(_command.Replace("--again ", ""))) await second.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
        await There(() =>
        {
            for (var clock = Stopwatch.StartNew(); clock.Elapsed.TotalSeconds < 20; Thread.Sleep(100))
            {
                var window = FindWindow(null, "Gimme Ten settings");
                if (window == IntPtr.Zero || !IsWindowVisible(window)) continue;
                try
                {
                    if (AutomationElement.FromHandle(window).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, button)) is not { } found) continue;
                    ((InvokePattern)found.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
                    return;
                }
                catch (Exception ex) when (ex is COMException or ElementNotAvailableException or TimeoutException) { } // the window is still busy with opening
            }
            throw new TimeoutException($"There is no \"{button}\" in the settings.");
        });
    }

    /// <summary>What Windows tells every program when somebody signs out or shuts the computer down.</summary>
    public Task SignOut() => There(() =>
    {
        const int QueryEndSession = 0x11;
        var windows = new List<IntPtr>();
        EnumDesktopWindows(_desktop, (window, _) => { windows.Add(window); return true; }, IntPtr.Zero);
        foreach (var window in windows)
        {
            _ = GetWindowThreadProcessId(window, out int process);
            if (process == _app.Id) PostMessage(window, QueryEndSession, IntPtr.Zero, IntPtr.Zero);
        }
    });

    /// <summary>On a thread that belongs to its desktop. The windows of one desktop don't exist for another.</summary>
    private Task There(Action action)
    {
        var done = new TaskCompletionSource();
        var thread = new Thread(() =>
        {
            try
            {
                if (!SetThreadDesktop(_desktop)) throw new Win32Exception();
                action();
                done.SetResult();
            }
            catch (Exception ex) { done.SetException(ex); }
        }) { IsBackground = true };
        thread.Start();
        return done.Task;
    }

    /// <summary>Where its windows with this title are, as far as they can be seen, in real pixels.</summary>
    public IReadOnlyList<System.Windows.Int32Rect> Windows(string title)
    {
        var found = new List<System.Windows.Int32Rect>();
        EnumDesktopWindows(_desktop, (window, _) =>
        {
            var text = new StringBuilder(100);
            _ = GetWindowText(window, text, text.Capacity);
            _ = GetWindowThreadProcessId(window, out int process);
            if (process == _app.Id && IsWindowVisible(window) && text.ToString() == title && GetWindowRect(window, out var r))
                found.Add(new(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top));
            return true;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>What it has written into its log until now.</summary>
    public IReadOnlyList<(DateTime At, string Text)> Log
    {
        get
        {
            string path = Path.Combine(_folder, "log.txt");
            if (!File.Exists(path)) return [];
            using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            const string Time = "yyyy-MM-dd HH:mm:ss.fff";
            return [.. reader.ReadToEnd().Split(Environment.NewLine)
                .Where(line => DateTime.TryParseExact(line.PadRight(Time.Length)[..Time.Length], Time, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                .Select(line => (DateTime.ParseExact(line[..Time.Length], Time, CultureInfo.InvariantCulture), line[Time.Length..].Trim()))];
        }
    }

    /// <summary>When it wrote this, or wrote it for the second time. Fails with the whole log if it doesn't in time.</summary>
    public async Task<DateTime> Wrote(string text, int seconds = 60, int times = 1)
    {
        for (var clock = Stopwatch.StartNew(); ; await Task.Delay(100))
        {
            // The last words come a moment later. The next copy may take longer, when the computer is busy.
            bool over = clock.Elapsed.TotalSeconds > (_app.HasExited && times == 1 ? 5 : seconds);
            if (Log.Where(l => l.Text.StartsWith(text)).Skip(times - 1).FirstOrDefault() is { Text: not null } line) return line.At;
            if (over) throw new InvalidOperationException($"\"{text}\" is not in the log{(times > 1 ? $" {times} times" : "")}:\n" + string.Join('\n', Log.Select(l => $"{l.At:HH:mm:ss.fff} {l.Text}")));
        }
    }

    public ProcessPriorityClass Priority { get { _app.Refresh(); return _app.PriorityClass; } }

    /// <summary>Waits until it ends by itself.</summary>
    /// <returns>Its exit code.</returns>
    public async Task<int> Ended(int seconds = 60)
    {
        await _app.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(seconds));
        return _app.ExitCode;
    }

    public void Dispose()
    {
        if (!_app.HasExited) _app.Kill();
        _app.WaitForExit();
        _app.Dispose();
        // It may have started itself again.
        foreach (var (_, text) in Log.Where(l => l.Text.StartsWith("Started (pid ")))
        {
            try
            {
                using var other = Process.GetProcessById(int.Parse(text["Started (pid ".Length..text.IndexOf(')')]));
                if (other.MainModule?.FileName != Path.Combine(AppContext.BaseDirectory, "GimmeTen.exe")) continue; // the number belongs to somebody else now
                other.Kill();
                other.WaitForExit();
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception) { } // it's gone
        }
        CloseDesktop(_desktop);
    }

    private const uint GenericAll = 0x10000000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public int Size;
        public string? Reserved, Desktop, Title;
        public int X, Y, Width, Height, CharsX, CharsY, Fill, Flags;
        public short Show, Reserved2;
        public IntPtr Reserved3, Input, Output, Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION { public IntPtr Process, Thread; public int ProcessId, ThreadId; }

    private struct RECT { public int Left, Top, Right, Bottom; }
    private delegate bool WindowFound(IntPtr window, IntPtr nothing);

    [DllImport("user32.dll")] private static extern bool EnumDesktopWindows(IntPtr desktop, WindowFound found, IntPtr nothing);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out RECT place);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? kind, string? title);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcess(string? program, StringBuilder command, IntPtr processSecurity, IntPtr threadSecurity, bool inherit, uint flags,
        IntPtr environment, string? folder, ref STARTUPINFO start, out PROCESS_INFORMATION process);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
}
