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

    private static Task<string?> Look(int[]? microphone = null, int[]? camera = null, bool fullscreen = false) =>
        Look(() => microphone ?? [], () => camera ?? [], () => fullscreen);

    private static async Task<string?> Look(Func<IReadOnlyCollection<int>> microphone, Func<IReadOnlyCollection<int>> camera, Func<bool> fullscreen)
    {
        var busy = new BusyDetector(microphone, camera, NameOf, fullscreen);
        await busy.Look();
        return busy.Reason;
    }

    [Fact]
    public async Task Nobody_uses_anything() => Assert.Null(await Look());

    [Fact]
    public async Task Someone_does()
    {
        Assert.Equal("Discord is using the microphone", await Look(microphone: [Discord]));
        Assert.Equal("Microsoft Teams is using the camera", await Look(camera: [Teams]));
        Assert.Equal("Discord is using the microphone", await Look(microphone: [Discord], camera: [Teams], fullscreen: true));
        Assert.Equal("something fills the screen", await Look(fullscreen: true));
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

        Assert.Equal("Discord is using the camera", await Look(broken, () => [Discord], () => false));
        Assert.Equal("something fills the screen", await Look(broken, broken, () => true));
        Assert.Null(await Look(broken, broken, () => throw new InvalidOperationException()));
    }

    [Fact]
    public async Task A_slow_answer_is_waited_for_only_once()
    {
        using var answer = new ManualResetEventSlim();
        int asked = 0;
        var busy = new BusyDetector(() => { asked++; answer.Wait(); return [Discord]; }, () => [], NameOf, () => false);

        var first = busy.Look();
        Assert.True(busy.Look().IsCompleted);
        Assert.Null(busy.Reason);
        answer.Set();
        await first;

        Assert.Equal((1, "Discord is using the microphone"), (asked, busy.Reason));
    }

    [Fact]
    public Task Asking_the_real_Windows_never_throws() => new BusyDetector().Look();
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
        Assert.Equal("The break is waiting for you", Status(SchedulerState.Waiting));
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
