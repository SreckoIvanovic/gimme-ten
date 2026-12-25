namespace GimmeTen.Tests;

public class HoldToSkipTests
{
    private const double Frame = 1.0 / 60;

    private static double? Hold(HoldToSkip hold, double seconds)
    {
        for (double t = 0; t < seconds; t += Frame) if (hold.Update(true, Frame)) return t;
        return null;
    }

    [Fact]
    public void Three_seconds_and_not_less()
    {
        Assert.Null(Hold(new HoldToSkip(), 2.8));
        Assert.Equal(3, Hold(new HoldToSkip(), 4)!.Value, tolerance: 0.05);
    }

    [Fact]
    public void Letting_go_drains_it()
    {
        var hold = new HoldToSkip();
        Hold(hold, 2.9);
        for (double t = 0; t < 1; t += Frame) hold.Update(false, Frame);

        Assert.Equal(0, hold.Progress);
        Assert.Null(Hold(hold, 2.8));
    }

    [Fact]
    public void A_frame_that_took_very_long_is_not_enough()
    {
        var hold = new HoldToSkip();

        Assert.False(hold.Update(true, 20));
        Assert.InRange(hold.Progress, 0.1, 0.5);
    }

    [Fact]
    public void Says_so_only_once()
    {
        var hold = new HoldToSkip();
        Hold(hold, 4);

        Assert.False(hold.Update(true, 1));
        Assert.Equal(1, hold.Progress);
    }
}

public class WatchdogTests
{
    private readonly List<string> _killed = [];
    private readonly Watchdog _dog;

    public WatchdogTests() => _dog = new Watchdog(10, 330, _killed.Add);

    private void Run(double seconds, bool beating)
    {
        for (double t = 0; t < seconds; t += 0.5)
        {
            if (beating) _dog.Beat();
            _dog.Advance(0.5);
        }
    }

    [Fact]
    public void Kills_an_app_that_hangs_for_ten_seconds()
    {
        _dog.Arm();
        Run(60, beating: true);
        Run(9, beating: false);
        Assert.Empty(_killed);

        Run(5, beating: false);
        Assert.Single(_killed);
    }

    [Fact]
    public void Kills_a_break_that_never_ends()
    {
        _dog.Arm();
        Run(329, beating: true);
        Assert.Empty(_killed);

        Run(5, beating: true);
        Assert.Single(_killed);
    }

    [Fact]
    public void Leaves_the_app_alone_without_a_cover()
    {
        Run(1000, beating: false);
        _dog.Arm();
        Run(5, beating: true);
        _dog.Disarm();
        Run(1000, beating: false);

        Assert.Empty(_killed);
    }

    [Fact]
    public void A_computer_that_slept_is_not_a_hang()
    {
        _dog.Arm();
        Run(5, beating: true);
        _dog.Advance(3600); // one long step: the watchdog slept as well

        Run(5, beating: false);

        Assert.Empty(_killed);
    }

    [Fact]
    public async Task Its_own_thread_notices()
    {
        var killed = new TaskCompletionSource<string>();
        new Watchdog(1, 100, killed.SetResult).Arm();

        Assert.Contains("hangs", await killed.Task.WaitAsync(TimeSpan.FromSeconds(20)));
    }
}
