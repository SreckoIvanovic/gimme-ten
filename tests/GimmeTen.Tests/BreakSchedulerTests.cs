namespace GimmeTen.Tests;

public class BreakSchedulerTests
{
    /// <summary>Someone at a computer, second by second, on an invented clock.</summary>
    private sealed class Desk(int minutes = 45, bool allowPostpone = true)
    {
        public readonly BreakScheduler Scheduler = new(TimeSpan.FromMinutes(minutes), allowPostpone);
        public readonly List<(double Minute, SchedulerAction Action)> Log = [];
        public TimeSpan Now = TimeSpan.FromHours(100); // the computer has been on for a while
        private readonly TimeSpan _start = TimeSpan.FromHours(100);
        private TimeSpan _touched = TimeSpan.FromHours(100);

        public double Minute => (Now - _start).TotalMinutes;
        public SchedulerAction Last => Log.Count == 0 ? SchedulerAction.None : Log[^1].Action;

        /// <summary>Works for a while; with <paramref name="until"/>, stops as soon as that happens.</summary>
        public Desk Work(double minutes, bool busy = false, SchedulerAction? until = null) => Go(minutes, true, false, busy, until);
        public Desk Away(double minutes, bool busy = false) => Go(minutes, false, false, busy);
        /// <summary>Nothing is touched while a video is playing.</summary>
        public Desk Watch(double minutes, bool locked = false) => Go(minutes, false, locked, false, watching: true);
        public Desk Lock(double minutes) => Go(minutes, false, true, false);
        public Desk Sleep(double minutes) { Now += TimeSpan.FromMinutes(minutes); return this; }

        private Desk Go(double minutes, bool touching, bool locked, bool busy, SchedulerAction? until = null, bool watching = false)
        {
            for (int i = 0; i < Math.Round(minutes * 60); i++)
            {
                Now += TimeSpan.FromSeconds(1);
                if (touching) _touched = Now;
                var action = Scheduler.Look(new Activity(Now, Now - _touched, locked, busy, watching));
                if (action != SchedulerAction.None) Log.Add((Math.Round(Minute, 2), action));
                if (action != SchedulerAction.None && action == until) break;
            }
            return this;
        }
    }

    private static void At(double minute, SchedulerAction action, (double Minute, SchedulerAction Action) entry)
    {
        Assert.Equal(action, entry.Action);
        Assert.Equal(minute, entry.Minute, tolerance: 0.05);
    }

    // ---- the usual day -------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(25)]
    [InlineData(45)]
    [InlineData(1)]
    public void The_card_comes_30_seconds_before_the_break(int minutes)
    {
        var desk = new Desk(minutes).Work(minutes + 5);

        Assert.Equal(2, desk.Log.Count);
        At(minutes - 0.5, SchedulerAction.ShowCard, desk.Log[0]);
        At(minutes, SchedulerAction.StartBreak, desk.Log[1]);
        Assert.Equal(SchedulerState.OnBreak, desk.Scheduler.State);
    }

    [Fact]
    public void After_a_break_it_starts_over()
    {
        var desk = new Desk().Work(45, until: SchedulerAction.StartBreak);
        desk.Scheduler.BreakEnded();
        desk.Log.Clear();

        desk.Work(44);
        Assert.Empty(desk.Log);
        desk.Work(2);

        Assert.Equal([SchedulerAction.ShowCard, SchedulerAction.StartBreak], desk.Log.Select(l => l.Action));
    }

    [Fact]
    public void Tells_how_long_it_is_until_the_break()
    {
        var desk = new Desk().Work(22);
        Assert.Equal(23, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);

        desk.Work(30, until: SchedulerAction.ShowCard).Work(10 / 60.0);
        Assert.Equal(20, desk.Scheduler.Left.TotalSeconds, tolerance: 1);
    }

    [Fact]
    public void Reading_without_touching_anything_still_counts()
    {
        var desk = new Desk();
        for (int i = 0; i < 9; i++) desk.Work(0.5).Away(4);

        Assert.Equal(4.5, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
    }

    [Fact]
    public void The_screen_is_not_covered_while_maybe_nobody_is_there()
    {
        var desk = new Desk().Work(44).Away(2);
        Assert.Empty(desk.Log);
        Assert.Equal(SchedulerState.Waiting, desk.Scheduler.State);

        desk.Work(1);

        At(46, SchedulerAction.ShowCard, desk.Log[0]);
        At(46.5, SchedulerAction.StartBreak, desk.Log[1]);
    }

    // ---- away from the computer ----------------------------------------------------------------------------------

    [Fact]
    public void Five_minutes_away_are_a_break()
    {
        var desk = new Desk().Work(40).Away(6).Work(44);

        Assert.Empty(desk.Log);
    }

    [Fact]
    public void It_knows_that_nobody_is_there()
    {
        var desk = new Desk().Work(20).Away(4.9);
        Assert.False(desk.Scheduler.IsAway);
        Assert.True(desk.Away(0.2).Scheduler.IsAway);
        Assert.False(desk.Work(0.1).Scheduler.IsAway);

        Assert.True(desk.Lock(5.1).Scheduler.IsAway);
        Assert.False(desk.Work(0.1).Scheduler.IsAway);

        // Somebody who starts a break is there.
        desk.Away(6).Scheduler.StartNow();
        Assert.False(desk.Away(0.1).Scheduler.IsAway);
    }

    [Fact]
    public void A_short_lock_stops_the_time_and_a_long_one_starts_it_over()
    {
        var desk = new Desk().Work(30).Lock(4);
        Assert.Equal(15, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);

        desk.Work(1).Lock(5.1);
        Assert.Equal(45, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
    }

    [Theory]
    [InlineData(3, 15)]
    [InlineData(8, 45)]
    [InlineData(600, 45)]
    public void Sleep_does_not_count_as_work(double asleep, double left)
    {
        var desk = new Desk().Work(30).Sleep(asleep).Work(1 / 60.0);

        Assert.Equal(left, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
        Assert.Empty(desk.Log);
    }

    [Fact]
    public void Locked_and_then_asleep_adds_up()
    {
        var desk = new Desk().Work(30).Lock(3).Sleep(3).Work(1 / 60.0);

        Assert.Equal(45, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
    }

    [Fact]
    public void The_card_goes_away_with_the_lock_and_comes_back_in_full()
    {
        var desk = new Desk().Work(50, until: SchedulerAction.ShowCard).Work(0.2).Lock(2);
        Assert.Equal(SchedulerAction.HideCard, desk.Last);

        desk.Log.Clear();
        desk.Work(1);

        Assert.Equal([SchedulerAction.ShowCard, SchedulerAction.StartBreak], desk.Log.Select(l => l.Action));
        Assert.Equal(0.5, desk.Log[1].Minute - desk.Log[0].Minute, tolerance: 0.05);
    }

    // ---- calls and full screen -----------------------------------------------------------------------------------

    [Fact]
    public void A_break_waits_for_the_call_and_comes_a_minute_after_it()
    {
        var desk = new Desk().Work(40).Work(30, busy: true);
        Assert.Empty(desk.Log);
        Assert.Equal(SchedulerState.Waiting, desk.Scheduler.State);

        desk.Work(5, until: SchedulerAction.StartBreak);

        At(71, SchedulerAction.ShowCard, desk.Log[0]);
        At(71.5, SchedulerAction.StartBreak, desk.Log[1]);
    }

    [Fact]
    public void Right_after_the_call_it_is_known_when_the_break_comes()
    {
        var desk = new Desk().Work(50, busy: true);
        Assert.Equal(BreakScheduler.CardTime, desk.Scheduler.Left); // nobody knows how long that will take

        desk.Work(0.25);

        Assert.Equal(SchedulerState.Waiting, desk.Scheduler.State);
        double expected = desk.Minute + desk.Scheduler.Left.TotalMinutes;
        desk.Work(5, until: SchedulerAction.StartBreak);
        At(expected, SchedulerAction.StartBreak, desk.Log[^1]);

        desk = new Desk().Work(50, busy: true).Work(0.25).Lock(0.25);
        Assert.Equal(BreakScheduler.CardTime, desk.Scheduler.Left); // now it's about the person again
    }

    [Fact]
    public void A_film_is_sitting_too_but_the_break_waits_for_a_touch()
    {
        var desk = new Desk().Work(5).Away(110, busy: true).Away(3);
        Assert.Empty(desk.Log); // it may have come to its end in an empty room
        Assert.Equal(SchedulerState.Waiting, desk.Scheduler.State);

        desk.Work(1);

        At(118, SchedulerAction.ShowCard, desk.Log[0]);
        At(118.5, SchedulerAction.StartBreak, desk.Log[1]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.3)]
    public void Leaving_after_the_film_is_a_break(double minutesUntilTheDoor)
    {
        var desk = new Desk().Work(5).Away(110, busy: true).Work(minutesUntilTheDoor).Away(20);

        Assert.Empty(desk.Log);
        Assert.True(desk.Scheduler.IsAway);
        Assert.Equal(45, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
    }

    [Fact]
    public void Nobody_watches_a_film_all_night_without_touching_anything()
    {
        var desk = new Desk().Work(44).Away(8 * 60, busy: true);
        Assert.True(desk.Scheduler.IsAway);

        desk.Work(5);

        Assert.Empty(desk.Log);
        Assert.Equal(40, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
    }

    [Fact]
    public void The_screen_that_goes_dark_after_a_film_stays_dark()
    {
        var desk = new Desk().Work(44).Away(60, busy: true).Lock(4);
        Assert.Empty(desk.Log);

        desk.Lock(2).Work(5);

        Assert.Empty(desk.Log);
        Assert.Equal(40, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
    }

    // ---- a video in a window -------------------------------------------------------------------------------------

    [Fact]
    public void A_lecture_is_sitting_too_but_the_break_waits_for_a_touch()
    {
        var desk = new Desk().Work(5).Watch(60);
        Assert.Empty(desk.Log); // maybe it plays for nobody
        Assert.Equal(SchedulerState.Waiting, desk.Scheduler.State);

        desk.Work(1);

        At(65, SchedulerAction.ShowCard, desk.Log[0]);
        At(65.5, SchedulerAction.StartBreak, desk.Log[1]);
    }

    [Fact]
    public void Leaving_after_the_lecture_is_a_break()
    {
        var desk = new Desk().Work(5).Watch(20).Away(4.9);
        Assert.Equal(15.1, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);

        desk.Away(0.2);
        Assert.Equal(45, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
    }

    [Fact]
    public void Who_leaves_the_computer_locked_is_away_whatever_is_playing()
    {
        var desk = new Desk().Work(5).Watch(5.1, locked: true);

        Assert.Equal(45, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
    }

    [Fact]
    public void Nobody_watches_all_night_without_touching_anything()
    {
        var desk = new Desk().Work(5).Watch(9 * 60).Work(1);

        Assert.Empty(desk.Log);
        Assert.Equal(44, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
    }

    [Fact]
    public void A_call_that_starts_while_the_card_is_up_hides_it()
    {
        var desk = new Desk().Work(50, until: SchedulerAction.ShowCard).Work(0.2).Work(10, busy: true);

        Assert.Equal([SchedulerAction.ShowCard, SchedulerAction.HideCard], desk.Log.Select(l => l.Action));
    }

    [Fact]
    public void A_short_call_early_on_changes_nothing()
    {
        var desk = new Desk().Work(10).Work(5, busy: true).Work(31, until: SchedulerAction.StartBreak);

        At(45, SchedulerAction.StartBreak, desk.Log[^1]);
    }

    // ---- what the person can do ----------------------------------------------------------------------------------

    [Fact]
    public void One_postponement_of_five_minutes_per_break()
    {
        var desk = new Desk().Work(50, until: SchedulerAction.ShowCard);

        Assert.True(desk.Scheduler.CanPostpone);
        Assert.True(desk.Scheduler.Postpone());
        desk.Work(10, until: SchedulerAction.ShowCard);

        At(49, SchedulerAction.ShowCard, desk.Log[^1]);
        Assert.False(desk.Scheduler.CanPostpone);
        Assert.False(desk.Scheduler.Postpone());

        desk.Work(1, until: SchedulerAction.StartBreak);
        desk.Scheduler.BreakEnded();
        desk.Work(50, until: SchedulerAction.ShowCard);
        Assert.True(desk.Scheduler.CanPostpone);
    }

    [Fact]
    public void Postponing_can_be_turned_off()
    {
        var desk = new Desk(allowPostpone: false).Work(50, until: SchedulerAction.ShowCard);

        Assert.False(desk.Scheduler.CanPostpone);
        Assert.False(desk.Scheduler.Postpone());
    }

    [Fact]
    public void Start_now_works_at_any_time_but_only_once()
    {
        var desk = new Desk().Work(10);

        Assert.True(desk.Scheduler.StartNow());
        Assert.False(desk.Scheduler.StartNow());
        desk.Work(60);

        Assert.Empty(desk.Log);
    }

    [Fact]
    public void Paused_for_an_hour()
    {
        var desk = new Desk().Work(40);
        desk.Scheduler.Pause(TimeSpan.FromHours(1), desk.Now);
        Assert.Equal(SchedulerState.Paused, desk.Scheduler.State);

        desk.Work(59);
        Assert.Empty(desk.Log);
        Assert.Equal(1, desk.Scheduler.PauseLeft.TotalMinutes, tolerance: 0.05);

        desk.Work(60, until: SchedulerAction.StartBreak);
        At(40 + 60 + 45, SchedulerAction.StartBreak, desk.Log[^1]);
    }

    [Fact]
    public void A_pause_can_end_early_and_outlasts_a_break_started_by_hand()
    {
        var desk = new Desk().Work(40);
        desk.Scheduler.Pause(TimeSpan.FromHours(10), desk.Now);
        Assert.True(desk.Scheduler.StartNow());
        desk.Scheduler.BreakEnded();
        Assert.Equal(SchedulerState.Paused, desk.Scheduler.State);

        desk.Scheduler.Pause(TimeSpan.Zero, desk.Now);

        Assert.Equal(SchedulerState.Counting, desk.Scheduler.State);
        Assert.Equal(45, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
    }

    [Fact]
    public void A_pause_runs_out_while_the_computer_sleeps()
    {
        var desk = new Desk().Work(1);
        desk.Scheduler.Pause(TimeSpan.FromHours(9), desk.Now);

        desk.Sleep(10 * 60).Work(1);

        Assert.Equal(SchedulerState.Counting, desk.Scheduler.State);
        Assert.Equal(TimeSpan.Zero, desk.Scheduler.PauseLeft);
    }

    [Theory]
    [InlineData(60, 40)]
    [InlineData(25, 5)]
    public void A_new_interval_keeps_the_time_already_spent(int minutes, double left)
    {
        var desk = new Desk().Work(20);

        desk.Scheduler.SetInterval(TimeSpan.FromMinutes(minutes));

        Assert.Equal(left, desk.Scheduler.Left.TotalMinutes, tolerance: 0.05);
    }

    [Fact]
    public void A_shorter_interval_never_covers_the_screen_without_a_card()
    {
        var desk = new Desk().Work(40);

        desk.Scheduler.SetInterval(TimeSpan.FromMinutes(25));
        desk.Work(1);

        Assert.Equal([SchedulerAction.ShowCard, SchedulerAction.StartBreak], desk.Log.Select(l => l.Action));
    }
}
