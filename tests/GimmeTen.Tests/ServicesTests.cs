using GimmeTen.Camera;
using GimmeTen.Services;
using GimmeTen.UI;

namespace GimmeTen.Tests;

public class BusyDetectorTests
{
    private const long Boot = 1000;
    private const string Self = @"C:#Apps#GimmeTen.exe";

    private static string? Using(params DeviceUse[] uses) => BusyDetector.Using(uses, Self, Boot, name => name != "Crashed");

    [Fact]
    public void Nobody_uses_it() => Assert.Null(Using(new DeviceUse(@"C:#Apps#Discord.exe", false, 2000, 3000), new DeviceUse("MSTeams_8wekyb3d8bbwe", true, 0, 0)));

    [Theory]
    [InlineData(@"C:#Users#x#AppData#Local#Discord#app-1.0.9240#Discord.exe", false, "Discord")]
    [InlineData(@"C:#Program Files#Google#Chrome#Application#chrome.exe", false, "Chrome")]
    [InlineData("MSTeams_8wekyb3d8bbwe", true, "MSTeams")]
    [InlineData("Microsoft.WindowsCamera_8wekyb3d8bbwe", true, "WindowsCamera")]
    public void Someone_does(string app, bool packaged, string name) => Assert.Equal(name, Using(new DeviceUse(app, packaged, 2000, 0)));

    [Fact]
    public void This_app_does_not_count() => Assert.Null(Using(new DeviceUse(Self.ToUpperInvariant(), false, 2000, 0)));

    [Fact]
    public void Leftovers_of_crashed_apps_do_not_hold_back_breaks_forever()
    {
        Assert.Null(Using(new DeviceUse(@"C:#Apps#Crashed.exe", false, 2000, 0)));
        Assert.Null(Using(new DeviceUse("MSTeams_8wekyb3d8bbwe", true, Boot - 1, 0)));
    }

    [Fact]
    public void Asking_the_real_Windows_never_throws() => new BusyDetector().Reason();
}

public class AutoStartTests
{
    private const string Program = @"C:\Apps\GimmeTen.exe";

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
    [InlineData(10, 30, "Ten squats in 30 seconds")]
    [InlineData(1, 1, "One squat in 1 second")]
    [InlineData(33, 2, "33 squats in 2 seconds")]
    public void The_card(int squats, int seconds, string text) => Assert.Equal(text, Texts.Card(squats, seconds));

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
            .Concat(Enum.GetValues<CameraProblem>().Select(p => Texts.Why(p)))
            .Concat([Texts.Done(1), Texts.Done(3), Texts.TryDone, Texts.OnYourHonor(10), Texts.Today(new DayStats()), Texts.Today(new DayStats { Breaks = 2, Squats = 20 })]);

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
