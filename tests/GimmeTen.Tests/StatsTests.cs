namespace GimmeTen.Tests;

public sealed class StatsTests : TempFolder
{
    private static readonly DateTime Evening = new(2026, 12, 24, 21, 0, 0);
    private static readonly DateOnly Today = new(2026, 12, 24);
    private string FilePath => Path.Combine(Folder, "stats.json");

    [Fact]
    public void Adds_up_a_day_and_survives_a_restart()
    {
        var stats = new StatsStore(FilePath);
        stats.Record(BreakOutcome.Completed, 10, Evening);
        stats.Record(BreakOutcome.OnHonor, 10, Evening);
        stats.Record(BreakOutcome.Skipped, 4, Evening);

        var day = new StatsStore(FilePath).Sum(Today, 1);

        Assert.Equal((2, 24, 1, 1), (day.Breaks, day.Squats, day.OnHonor, day.Skipped));
    }

    [Theory]
    [InlineData(BreakOutcome.Interrupted)]
    [InlineData(BreakOutcome.TimedOut)]
    public void A_break_that_was_cut_short_is_none_but_its_squats_were_done(BreakOutcome outcome)
    {
        var stats = new StatsStore(FilePath);
        stats.Record(outcome, 0, Evening);
        Assert.False(File.Exists(FilePath));

        stats.Record(outcome, 7, Evening);

        var day = stats.Sum(Today, 1);
        Assert.Equal((0, 7, 0, 0), (day.Breaks, day.Squats, day.OnHonor, day.Skipped));
    }

    [Fact]
    public void A_break_over_midnight_belongs_to_the_new_day()
    {
        var stats = new StatsStore(FilePath);

        stats.Record(BreakOutcome.Completed, 10, new DateTime(2026, 12, 25, 0, 1, 0));

        Assert.Equal(0, stats.Sum(Today, 1).Breaks);
        Assert.Equal(1, stats.Sum(Today.AddDays(1), 1).Breaks);
    }

    [Fact]
    public void Days_without_the_computer_are_simply_empty()
    {
        var stats = new StatsStore(FilePath);
        stats.Record(BreakOutcome.Completed, 10, Evening.AddDays(-7));
        stats.Record(BreakOutcome.Completed, 10, Evening.AddDays(-6));
        stats.Record(BreakOutcome.Completed, 10, Evening);

        Assert.Equal(20, stats.Sum(Today, 7).Squats);
    }

    [Fact]
    public void Flying_west_repeats_a_day_and_loses_nothing()
    {
        var stats = new StatsStore(FilePath);
        stats.Record(BreakOutcome.Completed, 10, new DateTime(2026, 12, 25, 0, 30, 0));
        stats.Record(BreakOutcome.Completed, 10, new DateTime(2026, 12, 24, 19, 0, 0)); // the clock went back

        Assert.Equal(2, stats.Sum(Today.AddDays(1), 2).Breaks);
    }

    [Fact]
    public void A_locked_file_loses_nothing()
    {
        var stats = new StatsStore(FilePath);
        stats.Record(BreakOutcome.Completed, 10, Evening);

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            stats.Record(BreakOutcome.Completed, 10, Evening);
        }
        Assert.Equal(20, stats.Sum(Today, 1).Squats);

        stats.Record(BreakOutcome.Completed, 10, Evening);
        Assert.Equal(30, new StatsStore(FilePath).Sum(Today, 1).Squats);
    }

    [Fact]
    public void A_broken_file_is_kept_as_a_copy()
    {
        Write("stats.json", "{ broken");

        new StatsStore(FilePath).Record(BreakOutcome.Completed, 10, Evening);

        Assert.Equal("{ broken", File.ReadAllText(JsonFile.InvalidCopyPath(FilePath)));
        Assert.Equal(10, new StatsStore(FilePath).Sum(Today, 1).Squats);
    }
}
