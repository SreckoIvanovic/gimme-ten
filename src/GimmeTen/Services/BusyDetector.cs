using System.Diagnostics;

namespace GimmeTen.Services;

/// <summary>
/// Calls, films, games and presentations: no time for squats. Only asks Windows who uses the microphone and the camera,
/// never opens them.
/// </summary>
internal sealed class BusyDetector(Func<IReadOnlyCollection<int>> microphone, Func<IReadOnlyCollection<int>> camera, Func<int, string?> nameOf, Func<bool> fullscreen)
{
    private const int LongestName = 40;
    // Parts of Windows that fill the screen and belong to no app.
    private static readonly string[] Shell =
        ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "ForegroundStaging", "MultitaskingViewFrame"];

    private readonly HashSet<string> _problems = [];
    private volatile string? _reason;
    private int _looking;

    public BusyDetector() : this(Microphone.Users, new CameraWatch().Users, NameOf, SomethingFillsTheScreen) { }

    /// <summary>What was going on at the last look, in words for the menu, or null.</summary>
    public string? Reason => _reason;

    /// <summary>Looks again, in the background: Windows can take its time, for example while a headset connects.</summary>
    public Task Look()
    {
        if (Interlocked.Exchange(ref _looking, 1) == 1) return Task.CompletedTask;
        return Task.Run(() =>
        {
            try { _reason = Find(); }
            finally { Volatile.Write(ref _looking, 0); }
        });
    }

    private string? Find() =>
        Ask(() => Someone(microphone()) is { } app ? $"{app} is using the microphone" : null)
        ?? Ask(() => Someone(camera()) is { } app ? $"{app} is using the camera" : null)
        ?? Ask(() => fullscreen() ? "something fills the screen" : null);

    /// <summary>The first program other than this one. A program that is gone uses nothing, whatever the list says.</summary>
    private string? Someone(IReadOnlyCollection<int> processes) =>
        processes.Where(p => p != Environment.ProcessId).Select(nameOf).FirstOrDefault(name => name != null);

    /// <summary>When one question can't be answered, the others still count.</summary>
    private string? Ask(Func<string?> question)
    {
        try { return question(); }
        catch (Exception ex)
        {
            if (_problems.Add(ex.Message)) Log.Write("Busy: " + ex.Message); // once, not every few seconds
            return null;
        }
    }

    /// <summary>The name people know a program by, or null when it is not running any more.</summary>
    private static string? NameOf(int process)
    {
        try
        {
            using var program = Process.GetProcessById(process);
            string name = program.ProcessName;
            try
            {
                if (program.MainModule?.FileVersionInfo.FileDescription?.Trim() is { Length: > 0 and <= LongestName } known) name = known;
            }
            catch (System.ComponentModel.Win32Exception) { } // runs as administrator: Windows gives only the short name
            return name;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return null; }
    }

    private static bool SomethingFillsTheScreen()
    {
        if (NativeMethods.NotificationState is 3 or 4) return true;
        var window = NativeMethods.GetForegroundWindow();
        if (window == IntPtr.Zero || Shell.Contains(NativeMethods.ClassName(window))) return false;
        NativeMethods.GetWindowThreadProcessId(window, out uint process);
        return process != Environment.ProcessId && NativeMethods.IsFullscreen(window);
    }
}
