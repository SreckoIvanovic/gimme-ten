using GimmeTen.Camera;
using GimmeTen.Services;
using GimmeTen.UI;
using Microsoft.Win32;

namespace GimmeTen.Tests;

public class BusyDetectorTests
{
    private const int Discord = 10, Teams = 11, Gone = 12;
    private static readonly int Self = Environment.ProcessId;

    private static string? NameOf(int process) => process switch { Discord => "Discord", Teams => "Microsoft Teams", Gone => null, _ => "Gimme Ten" };

    private static Task<string?> Look(int[]? microphone = null, int[]? camera = null, int? fullscreen = null, params string[] ignored) =>
        Look(() => microphone ?? [], () => camera ?? [], () => fullscreen, ignored);

    private static async Task<string?> Look(Func<IReadOnlyCollection<int>> microphone, Func<IReadOnlyCollection<int>> camera, Func<int?> fullscreen, params string[] ignored)
    {
        var busy = new BusyDetector(microphone, camera, fullscreen, () => false, NameOf, ignored.Contains);
        await busy.Look();
        return busy.Reason?.ToString();
    }

    [Fact]
    public async Task Nobody_uses_anything() => Assert.Null(await Look());

    [Fact]
    public async Task Someone_does()
    {
        Assert.Equal("Discord is using the microphone", await Look(microphone: [Discord]));
        Assert.Equal("Microsoft Teams is using the camera", await Look(camera: [Teams]));
        Assert.Equal("Discord is using the microphone", await Look(microphone: [Discord], camera: [Teams], fullscreen: Teams));
        Assert.Equal("Microsoft Teams fills the screen", await Look(fullscreen: Teams));
        Assert.Equal("something fills the screen", await Look(fullscreen: 0)); // Windows says so, but not what
        Assert.Null(await Look(fullscreen: Gone));
    }

    [Fact]
    public async Task Some_things_are_no_reason_to_wait()
    {
        const string Always = "Discord is using the microphone";

        Assert.Null(await Look(microphone: [Discord], ignored: Always));
        Assert.Equal("Microsoft Teams is using the microphone", await Look(microphone: [Discord, Teams], ignored: Always));
        Assert.Equal("Discord is using the camera", await Look(microphone: [Discord], camera: [Discord], ignored: Always));
        Assert.Equal("Discord fills the screen", await Look(microphone: [Discord], fullscreen: Discord, ignored: Always));
        Assert.Equal("something fills the screen", await Look(fullscreen: 0, ignored: "Discord fills the screen"));
    }

    [Fact]
    public async Task This_app_does_not_count()
    {
        Assert.Null(await Look(microphone: [Self], camera: [Self]));
        Assert.Equal("Discord is using the camera", await Look(camera: [Self, Discord]));
    }

    [Fact]
    public async Task Programs_that_are_gone_do_not_hold_back_breaks()
    {
        Assert.Null(await Look(microphone: [Gone], camera: [Gone]));
        Assert.Equal("Discord is using the microphone", await Look(microphone: [Gone, Discord]));
    }

    [Fact]
    public async Task One_question_without_an_answer_does_not_hide_the_others()
    {
        Func<IReadOnlyCollection<int>> broken = () => throw new DllNotFoundException("mfsensorgroup.dll");

        Assert.Equal("Discord is using the camera", await Look(broken, () => [Discord], () => null));
        Assert.Equal("something fills the screen", await Look(broken, broken, () => 0));
        Assert.Null(await Look(broken, broken, () => throw new InvalidOperationException()));
    }

    [Fact]
    public async Task A_slow_answer_is_waited_for_only_once()
    {
        using var answer = new ManualResetEventSlim();
        int asked = 0;
        var busy = new BusyDetector(() => { asked++; answer.Wait(); return [Discord]; }, () => [], () => null, () => false, NameOf, _ => false);

        var first = busy.Look();
        Assert.True(busy.Look().IsCompleted);
        Assert.Null(busy.Reason);
        answer.Set();
        await first;

        Assert.Equal((1, "Discord is using the microphone"), (asked, busy.Reason?.ToString()));
    }

    [Fact]
    public async Task An_answer_that_never_comes_does_not_hold_back_breaks_forever()
    {
        using var answer = new ManualResetEventSlim();
        var time = new Clock();
        bool stuck = false;
        var busy = new BusyDetector(() => { if (stuck) answer.Wait(); return [Discord]; }, () => [], () => null, () => true, NameOf, _ => false, time);
        await busy.Look();
        stuck = true;
        var last = busy.Look();

        time.Now += TimeSpan.FromSeconds(50);
        Assert.NotNull(busy.Reason);
        Assert.True(busy.Watching);
        time.Now += TimeSpan.FromSeconds(20);
        Assert.Null(busy.Reason);
        Assert.False(busy.Watching);

        answer.Set();
        await last;
    }

    [Fact]
    public async Task A_video_is_no_reason_to_wait()
    {
        var busy = new BusyDetector(() => [], () => [], () => null, () => true, NameOf, _ => false);
        Assert.False(busy.Watching);

        await busy.Look();

        Assert.True(busy.Watching);
        Assert.Null(busy.Reason);
    }

    [Fact]
    public async Task When_nobody_can_tell_whether_a_video_is_playing_the_rest_still_counts()
    {
        var busy = new BusyDetector(() => [Discord], () => [], () => null, () => throw new InvalidOperationException("no speakers"), NameOf, _ => false);

        await busy.Look();

        Assert.False(busy.Watching);
        Assert.NotNull(busy.Reason);
    }

    [Fact]
    public Task Asking_the_real_Windows_never_throws() => new BusyDetector(_ => false).Look();
}

/// <summary>Time that passes only when a test says so.</summary>
internal sealed class Clock : TimeProvider
{
    public TimeSpan Now { get; set; } = TimeSpan.FromHours(1);
    public override long GetTimestamp() => Now.Ticks;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
}

public class AudioSessionsTests
{
    [Fact]
    public void One_that_does_not_answer_does_not_hide_the_others()
    {
        void Ask(int device, HashSet<int> users)
        {
            if (device == 1) throw new InvalidOperationException("just unplugged");
            users.Add(100 + device);
        }

        Assert.Equal([100, 102], AudioSessions.Each(3, Ask).Order());
        Assert.Throws<InvalidOperationException>(() => AudioSessions.Each(2, (d, users) => { if (d == 1) Ask(d, users); })); // for the log
        Assert.Empty(AudioSessions.Each(0, Ask));
    }
}

public class CameraWatchTests
{
    private const int Discord = 10;

    private sealed class Monitor(Action<int[]> report) : CameraWatch.IMonitor
    {
        public bool Works { get; set; } = true;
        public int Started { get; private set; }
        public void Report(params int[] users) => report(users);
        public void Start() { if (!Works) throw new InvalidOperationException("Windows has restarted it"); Started++; }
        public void Stop() { }
    }

    private readonly Clock _time = new();
    private readonly List<Monitor> _monitors = [];
    private bool _exists = true;
    private readonly CameraWatch _watch;

    public CameraWatchTests() => _watch = new CameraWatch(report =>
    {
        if (!_exists) throw new DllNotFoundException("mfsensorgroup.dll");
        _monitors.Add(new Monitor(report));
        return _monitors[^1];
    }, _time);

    [Fact]
    public void Says_who_uses_it()
    {
        Assert.Empty(_watch.Users());
        _monitors[0].Report(Discord);
        Assert.Equal([Discord], _watch.Users());
        _monitors[0].Report();
        Assert.Empty(_watch.Users());
        Assert.Equal((1, 1), (_monitors.Count, _monitors[0].Started));
    }

    [Fact]
    public void Asks_again_after_a_minute_because_a_report_may_get_lost()
    {
        _watch.Users();
        _monitors[0].Report(Discord);
        _time.Now += TimeSpan.FromSeconds(59);
        _watch.Users();
        Assert.Equal(1, _monitors[0].Started);

        _time.Now += TimeSpan.FromSeconds(1);

        Assert.Equal([Discord], _watch.Users()); // until the new report is there
        Assert.Equal(2, _monitors[0].Started);
    }

    [Fact]
    public void A_monitor_that_stops_working_does_not_hold_back_breaks()
    {
        _watch.Users();
        _monitors[0].Report(Discord);
        _monitors[0].Works = false;
        _time.Now += TimeSpan.FromMinutes(1);
        Assert.Throws<InvalidOperationException>(() => _watch.Users());

        Assert.Empty(_watch.Users());

        _monitors[1].Report(Discord);
        Assert.Equal([Discord], _watch.Users());
    }

    [Fact]
    public void Where_there_is_none_it_tries_again_later()
    {
        _exists = false;
        Assert.Throws<DllNotFoundException>(() => _watch.Users());
        _exists = true; // Windows had only just started

        _time.Now += TimeSpan.FromMinutes(9);
        Assert.Empty(_watch.Users());
        Assert.Empty(_monitors);

        _time.Now += TimeSpan.FromMinutes(1);
        _watch.Users();
        Assert.Single(_monitors);
    }
}

public class ProgramsTests
{
    [Fact]
    public void Knows_who_started_a_program_and_what_people_call_it()
    {
        // Waits for a key that never comes.
        var start = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c pause") { CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true };
        using var program = System.Diagnostics.Process.Start(start)!;
        try
        {
            Assert.Equal(Environment.ProcessId, NativeMethods.ParentOf(program.Id));
            Assert.Equal("Windows Command Processor", Programs.NameOf(program.Id));
        }
        finally { program.Kill(); }
        program.WaitForExit();
        Assert.Equal(0, NativeMethods.ParentOf(0));
    }

    [Fact]
    public void A_program_that_has_ended_has_no_name()
    {
        int id;
        using (var program = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c exit") { CreateNoWindow = true })!)
        {
            id = program.Id;
            program.WaitForExit();
        }

        Assert.Null(Programs.NameOf(id));
    }
}

public sealed class AutoStartTests : IDisposable
{
    private const string Program = @"C:\Apps\GimmeTen.exe";

    // Stands in for HKEY_CURRENT_USER, so that nothing here changes what starts with this computer.
    private readonly string _path = @"Software\GimmeTen-test-" + Guid.NewGuid();
    private readonly RegistryKey _user;

    public AutoStartTests() => _user = Registry.CurrentUser.CreateSubKey(_path);

    public void Dispose()
    {
        _user.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_path);
    }

    [Fact]
    public void Switching_off_leaves_nothing_behind()
    {
        AutoStart.Write(_user, Program, on: true);
        Assert.True(AutoStart.Read(_user, Program));

        AutoStart.Write(_user, Program, on: false);

        Assert.False(AutoStart.Read(_user, Program));
        using var run = _user.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")!;
        Assert.Empty(run.GetValueNames());
    }

    [Fact]
    public void Switching_on_here_counts_more_than_an_old_no_in_Task_Manager()
    {
        AutoStart.Write(_user, Program, on: true);
        using (var list = _user.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"))
            list.SetValue("GimmeTen", new byte[] { 3, 0, 0, 0 });
        Assert.False(AutoStart.Read(_user, Program));

        AutoStart.Write(_user, Program, on: true);

        Assert.True(AutoStart.Read(_user, Program));
    }

    [Theory]
    [InlineData("\"C:\\Apps\\GimmeTen.exe\"", null, true)]
    [InlineData("\"c:\\apps\\gimmeten.exe\"", new byte[] { 2, 0, 0, 0 }, true)]
    [InlineData("\"C:\\Apps\\GimmeTen.exe\"", new byte[] { 3, 0, 0, 0 }, false)] // switched off in Task Manager
    [InlineData("\"C:\\Old\\GimmeTen.exe\"", null, false)]
    [InlineData(null, null, false)]
    public void Reads_what_Windows_will_do(string? command, byte[]? approved, bool on) => Assert.Equal(on, AutoStart.IsOn(command, approved, Program));
}

public class TextsTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 21, 0, 0);

    [Theory]
    [InlineData(10, 30, "Time for ten squats", "The blind comes down in 30 seconds")]
    [InlineData(1, 1, "Time for one squat", "The blind comes down in 1 second")]
    [InlineData(33, 2, "Time for 33 squats", "The blind comes down in 2 seconds")]
    public void The_card(int squats, int seconds, string what, string when) => Assert.Equal((what, when), (Texts.Card(squats), Texts.CardTime(Scenes.Blind, seconds)));

    [Theory]
    [InlineData("Last one", "", "Last one")]
    [InlineData("Ready. Squat!", "10 to go", "Ready. Squat! 10 to go")]
    [InlineData("Stand up and step back", "The camera has to see your head.", "Stand up and step back. The camera has to see your head.")]
    public void What_a_screen_reader_says(string hint, string reason, string aloud) => Assert.Equal(aloud, Texts.Aloud(hint, reason));

    [Fact]
    public void The_menu()
    {
        string Status(SchedulerState state, double minutes = 0, string? reason = null, DateTime until = default) => Texts.Status(state, TimeSpan.FromMinutes(minutes), reason, until, Now);

        Assert.Equal("Next break in 23 min", Status(SchedulerState.Counting, 23.2));
        Assert.Equal("Next break in 1 min", Status(SchedulerState.Counting, 1));
        Assert.Equal("Next break in less than a minute", Status(SchedulerState.Card, 0.4));
        Assert.Equal("The break is waiting: Discord is using the microphone", Status(SchedulerState.Waiting, reason: "Discord is using the microphone"));
        Assert.Equal("The break is waiting for you", Status(SchedulerState.Waiting, 0.5));
        Assert.Equal("Next break in a minute", Status(SchedulerState.Waiting, 1.5)); // a call has just ended
        Assert.Equal("Paused until 22:00", Status(SchedulerState.Paused, until: Now.AddHours(1)));
        Assert.Equal("Paused until tomorrow, 05:00", Status(SchedulerState.Paused, until: Now.AddHours(8)));
    }

    [Fact]
    public void Every_hint_and_problem_has_words_in_plain_punctuation()
    {
        var all = Enum.GetValues<BreakHint>().Where(h => h != BreakHint.None).Select(Texts.Hint)
            .Concat(Scenes.All.SelectMany(s => Enum.GetValues<CameraProblem>().Select(p => Texts.Why(p, s)).Append(Texts.CardTime(s, 5))))
            .Concat(Enum.GetValues<BreakHint>().Select(Texts.Reason).Where(t => t.Length > 0))
            .Concat([Texts.Done(1), Texts.Done(3), Texts.TryDone, Texts.OnYourHonor(10), Texts.ToGo(6), Texts.WithoutCamera, Texts.CameraSettings, Texts.Today(new DayStats()), Texts.Today(new DayStats { Breaks = 2, Squats = 20 })]);

        Assert.All(all, t =>
        {
            Assert.NotEmpty(t);
            Assert.All(t, c => Assert.InRange(c, ' ', '~'));
        });
    }
}

public class AppControllerTests
{
    [Theory]
    [InlineData(21, 25)]
    [InlineData(5, 25)]
    [InlineData(1, 24)] // past midnight, still the same evening
    public void Tomorrow_starts_at_five(int hour, int day) =>
        Assert.Equal(new DateTime(2026, 12, day, 5, 0, 0), AppController.Tomorrow(new DateTime(2026, 12, 24, hour, 30, 0)));
}

public class ScreensTests
{
    private static readonly System.Windows.Int32Rect Main = new(0, 0, 1920, 1080);

    [Theory]
    [InlineData(0, -1080, 1920, 1080, false)]   // right above it
    [InlineData(-300, -1440, 2560, 1440, false)] // larger, and a bit to the left
    [InlineData(1900, -900, 1600, 900, false)]  // only a corner of it
    [InlineData(1920, 0, 1920, 1080, true)]     // on the right
    [InlineData(1920, -500, 1080, 1920, true)]  // on the right, upright
    [InlineData(0, 1080, 1920, 1080, true)]     // below
    [InlineData(-1920, -1080, 1920, 1080, true)] // above, but touching only at a corner
    public void A_blind_never_slides_across_another_screen(int x, int y, int width, int height, bool free)
    {
        var other = new System.Windows.Int32Rect(x, y, width, height);

        Assert.Equal(free, Screens.IsFreeAbove(Main, [Main, other]));
        Assert.True(Screens.IsFreeAbove(Main, [Main]));
    }

    [Theory]
    [InlineData(1920)]
    [InlineData(1367)]
    public void Two_halves_are_a_whole(int width)
    {
        var halves = Screens.Halves(new(100, 50, width, 768));

        Assert.Equal((100, 50, 768), (halves[0].X, halves[0].Y, halves[0].Height));
        Assert.Equal((100 + halves[0].Width, 50, 768), (halves[1].X, halves[1].Y, halves[1].Height));
        Assert.Equal(width, halves[0].Width + halves[1].Width);
    }
}
