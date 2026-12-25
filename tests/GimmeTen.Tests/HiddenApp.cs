using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GimmeTen.Tests;

/// <summary>
/// The app itself, started the way people start it, but on a desktop of its own. Windows can have several of them and shows only
/// one, so a break can cover a screen and take the keyboard there, and whoever runs the tests doesn't notice anything. The camera
/// is never opened.
/// </summary>
internal sealed class HiddenApp : IDisposable
{
    private readonly IntPtr _desktop;
    private readonly Process _app;
    private readonly string _folder;

    /// <param name="folder">For its settings, its statistics and its log.</param>
    /// <param name="switches">See <see cref="AppOptions"/>.</param>
    public HiddenApp(string folder, params string[] switches)
    {
        var options = AppOptions.Parse(switches);
        if (options.NoCamera == null || options.Unknown.Count > 0) throw new ArgumentException("this could open the camera");

        Directory.CreateDirectory(_folder = folder);
        string name = "GimmeTen" + Guid.NewGuid().ToString("N")[..12], program = Path.Combine(AppContext.BaseDirectory, "GimmeTen.exe");
        _desktop = CreateDesktop(name, IntPtr.Zero, IntPtr.Zero, 0, GenericAll, IntPtr.Zero);
        if (_desktop == IntPtr.Zero) throw new Win32Exception();
        var start = new STARTUPINFO { Size = Marshal.SizeOf<STARTUPINFO>(), Desktop = @"WinSta0\" + name };
        var command = new StringBuilder($"\"{program}\" {string.Join(' ', switches)} --mute --data \"{folder}\"");
        if (!CreateProcess(null, command, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, null, ref start, out var started))
        {
            var problem = new Win32Exception();
            CloseDesktop(_desktop);
            throw problem;
        }
        _app = Process.GetProcessById(started.ProcessId);
        _ = _app.SafeHandle; // without this there is no exit code later
        CloseHandle(started.Process);
        CloseHandle(started.Thread);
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

    /// <summary>When it wrote this. Fails with the whole log if it doesn't in time.</summary>
    public async Task<DateTime> Wrote(string text, int seconds = 60)
    {
        for (var clock = Stopwatch.StartNew(); ; await Task.Delay(100))
        {
            bool over = _app.HasExited || clock.Elapsed.TotalSeconds > seconds;
            if (Log.FirstOrDefault(l => l.Text.StartsWith(text)) is { Text: not null } line) return line.At;
            if (over) throw new InvalidOperationException($"\"{text}\" is not in the log:\n" + string.Join('\n', Log.Select(l => $"{l.At:HH:mm:ss.fff} {l.Text}")));
        }
    }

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

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcess(string? program, StringBuilder command, IntPtr processSecurity, IntPtr threadSecurity, bool inherit, uint flags,
        IntPtr environment, string? folder, ref STARTUPINFO start, out PROCESS_INFORMATION process);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
}
