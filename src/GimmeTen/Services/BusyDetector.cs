using System.Diagnostics;

namespace GimmeTen.Services;

/// <summary>Why a break has to wait, for example "Discord is using the microphone".</summary>
/// <param name="Program">The name people know it by, or null when nobody can tell which one it is.</param>
public sealed record Busy(string? Program, string What)
{
    public override string ToString() => $"{Program ?? "something"} {What}";
}

/// <summary>
/// Calls, films, games and presentations: no time for squats. Only asks Windows who uses the microphone and the camera,
/// never opens them.
/// </summary>
/// <param name="fullscreen">The program that fills the screen, 0 when nobody can tell which one it is, or null when there is none.</param>
/// <param name="video">Whether one is playing somewhere.</param>
/// <param name="ignored">What no break should ever wait for, in the words of <see cref="Busy"/>.</param>
internal sealed class BusyDetector(
    Func<IReadOnlyCollection<int>> microphone, Func<IReadOnlyCollection<int>> camera, Func<int?> fullscreen, Func<bool> video,
    Func<int, string?> nameOf, Func<string, bool> ignored, TimeProvider? time = null)
{
    private static readonly TimeSpan Stale = TimeSpan.FromMinutes(1);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly HashSet<string> _problems = [];
    private volatile Busy? _reason;
    private volatile bool _watching;
    private long _asked;
    private int _looking;

    public BusyDetector(Func<string, bool> ignored)
        : this(AudioSessions.Recording, new CameraWatch().Users, Programs.FillsTheScreen, Programs.PlayVideo, Programs.NameOf, ignored) { }

    /// <summary>What was going on at the last look, or null.</summary>
    public Busy? Reason => IsNew ? _reason : null;

    /// <summary>
    /// A video is playing, for example a lecture in a browser. Nothing has to wait for it, but whoever watches doesn't touch anything for
    /// a long time and still sits there.
    /// </summary>
    public bool Watching => IsNew && _watching;

    /// <summary>An answer that is old already means nothing any more: if Windows doesn't answer again, breaks must not wait forever.</summary>
    private bool IsNew => _time.GetElapsedTime(Volatile.Read(ref _asked)) < Stale;

    /// <summary>Looks again, in the background: Windows can take its time, for example while a headset connects.</summary>
    public Task Look()
    {
        if (Interlocked.Exchange(ref _looking, 1) == 1)
        {
            if (_time.GetElapsedTime(Volatile.Read(ref _asked)) >= Stale) Note("Windows doesn't answer");
            return Task.CompletedTask;
        }
        Volatile.Write(ref _asked, _time.GetTimestamp());
        return Task.Run(() =>
        {
            try { (_reason, _watching) = (Find(), Ask(video)); }
            finally { Volatile.Write(ref _looking, 0); }
        });
    }

    private Busy? Find() =>
        Ask(() => First(microphone(), "is using the microphone"))
        ?? Ask(() => First(camera(), "is using the camera"))
        ?? Ask(() => fullscreen() switch { null => null, 0 => new Busy(null, "fills the screen"), { } process => First([process], "fills the screen") });

    /// <summary>The first program other than this one. A program that is gone does nothing any more, whatever the list says.</summary>
    private Busy? First(IReadOnlyCollection<int> processes, string what) =>
        processes.Where(p => p != Environment.ProcessId).Select(nameOf).Where(name => name != null)
            .Select(name => new Busy(name, what)).FirstOrDefault(busy => !ignored(busy.ToString()));

    /// <summary>When one question can't be answered, the others still count.</summary>
    private T? Ask<T>(Func<T?> question)
    {
        try { return question(); }
        catch (Exception ex)
        {
            Note(ex.Message);
            return default;
        }
    }

    /// <summary>Once, not every few seconds.</summary>
    private void Note(string problem)
    {
        lock (_problems) if (!_problems.Add(problem)) return;
        Log.Write("Busy: " + problem);
    }
}

/// <summary>Which program is which.</summary>
internal static class Programs
{
    private const int LongestName = 40;
    private const string WebView = "msedgewebview2"; // draws parts of other programs, Microsoft Teams for example

    // Parts of Windows that fill the screen and belong to no app.
    private static readonly string[] Shell =
        ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "ForegroundStaging", "MultitaskingViewFrame"];

    /// <summary>The name people know a program by, or null when it is not running any more.</summary>
    public static string? NameOf(int process)
    {
        process = Owner(process);
        try
        {
            if (NativeMethods.PathOf(process) is { } path && FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() is { Length: > 0 and <= LongestName } name) return name;
        }
        catch (FileNotFoundException) { }

        try
        {
            using var program = Process.GetProcessById(process);
            return program.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return null; }
    }

    /// <summary>The program that something is a part of: the one that started it.</summary>
    private static int Owner(int process)
    {
        try
        {
            for (int up = 0; up < 5; up++)
            {
                using var part = Process.GetProcessById(process);
                if (!part.ProcessName.Equals(WebView, StringComparison.OrdinalIgnoreCase)) break;
                using var above = Process.GetProcessById(NativeMethods.ParentOf(process));
                if (above.Id == 0 || above.StartTime > part.StartTime) break; // it has ended, and its number belongs to somebody else now
                process = above.Id;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { } // nobody can tell
        return process;
    }

    /// <summary>Whether something doesn't let the screen turn off while there is sound. Video players and browsers do that, music alone doesn't.</summary>
    public static bool PlayVideo() => NativeMethods.ScreenIsKeptOn && AudioSessions.Playing().Any(p => p != Environment.ProcessId);

    /// <returns>Its process, 0 when nobody can tell which one it is, or null when nothing fills the screen.</returns>
    public static int? FillsTheScreen()
    {
        bool game = NativeMethods.NotificationState is 3 or 4; // or a presentation
        var window = NativeMethods.GetForegroundWindow();
        string kind = window == IntPtr.Zero ? "" : NativeMethods.ClassName(window);
        if (kind.Length == 0 || Shell.Contains(kind)) return game ? 0 : null;
        // Apps from the Store are in a window of Windows. Only what is inside of it belongs to them.
        var inside = kind == "ApplicationFrameWindow" ? NativeMethods.FindWindowEx(window, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null) : IntPtr.Zero;
        NativeMethods.GetWindowThreadProcessId(inside == IntPtr.Zero ? window : inside, out uint process);
        if (process == Environment.ProcessId) return game ? 0 : null;
        return game || NativeMethods.IsFullscreen(window) ? (int)process : null;
    }
}
