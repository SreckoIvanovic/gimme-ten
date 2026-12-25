using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using GimmeTen.UI;

namespace GimmeTen.Tests;

public class WeeksTests : TempFolder
{
    private static readonly DateOnly Thursday = new(2026, 12, 24);

    private StatsStore Stats(params (DateOnly Day, int Squats)[] breaks)
    {
        var stats = new StatsStore(Path.Combine(Folder, "stats.json"));
        foreach (var (day, squats) in breaks) stats.Record(BreakOutcome.Completed, squats, day.ToDateTime(new TimeOnly(15, 0)));
        return stats;
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, 24, "30 Nov - 6 Dec", "7 - 13 Dec")]
    [InlineData(DayOfWeek.Sunday, 25, "29 Nov - 5 Dec", "6 - 12 Dec")]
    [InlineData(DayOfWeek.Saturday, 26, "28 Nov - 4 Dec", "5 - 11 Dec")]
    public void A_week_begins_with_the_day_it_begins_with_where_you_live(DayOfWeek start, int today, string first, string second)
    {
        var weeks = new Weeks(Stats((Thursday, 10), (Thursday.AddDays(-7), 20), (Thursday.AddDays(-today), 5), (Thursday.AddDays(-today - 1), 100)), Thursday, start);

        Assert.Equal(today, weeks.Today);
        Assert.Equal([first, second, "Last week", "This week"], Enumerable.Range(0, 4).Select(weeks.Name));
        Assert.Equal([5L, 0, 20, 10], Enumerable.Range(0, 4).Select(weeks.Squats)); // and what is older doesn't count
        Assert.Equal("Thu 24 Dec: 1 break, 10 squats", weeks.About(today));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(80, 10)]
    [InlineData(81, 20)]
    [InlineData(160, 20)]
    [InlineData(400, 50)]
    [InlineData(401, 100)]
    [InlineData(int.MaxValue, 500_000_000)]
    public void The_best_day_always_fits(int squats, long perLight)
    {
        var weeks = new Weeks(Stats((Thursday, squats)), Thursday, DayOfWeek.Monday);

        Assert.Equal(perLight, weeks.PerLight);
        Assert.InRange(weeks.Lights(weeks.Today), 0, Weeks.Rows);
    }

    [Fact]
    public void Days_say_what_happened()
    {
        var stats = Stats((Thursday, 10), (Thursday, 10));
        var noon = Thursday.ToDateTime(new TimeOnly(12, 0));
        stats.Record(BreakOutcome.Skipped, 0, noon);
        stats.Record(BreakOutcome.Interrupted, 1, noon.AddDays(-1));
        stats.Record(BreakOutcome.Skipped, 4, noon.AddDays(-2));
        var weeks = new Weeks(stats, Thursday, DayOfWeek.Monday);

        Assert.Equal(["Mon 21 Dec: no breaks", "Tue 22 Dec: 4 squats, 1 skipped", "Wed 23 Dec: 1 squat", "Thu 24 Dec: 2 breaks, 20 squats, 1 skipped"],
            Enumerable.Range(21, 4).Select(weeks.About));
        Assert.False(weeks.IsAhead(24));
        Assert.True(weeks.IsAhead(25));
    }

    [Fact]
    public void Nonsense_in_the_file_does_no_harm()
    {
        Write("stats.json", """{ "2026-12-24": { "Squats": -50 }, "2026-12-23": null, "whenever": { "Squats": 7 } }""");

        var weeks = new Weeks(new StatsStore(Path.Combine(Folder, "stats.json")), Thursday, DayOfWeek.Monday);

        Assert.True(weeks.IsEmpty);
        Assert.Equal(0, weeks.Lights(weeks.Today));
        Assert.Equal(0, weeks.Squats(3));
    }

    /// <summary>The settings as they are on this day, laid out.</summary>
    /// <param name="region">Where the computer is. That says with which day a week begins.</param>
    private (SettingsWindow Window, FrameworkElement Inside) Open(StatsStore stats, double scale = 1, string region = "bs-Latn-BA")
    {
        SettingsWindow.AskNow = () => Thursday.ToDateTime(new TimeOnly(15, 0));
        var here = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(region);
        SettingsWindow window;
        try { window = new SettingsWindow(new SettingsStore(Path.Combine(Folder, "settings.json")), stats); }
        finally { CultureInfo.CurrentCulture = here; }
        var inside = Ui.Inside(window);
        var size = Ui.Measure(inside, new Size(1536, 816), scale);
        Ui.Fit(inside, (int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale), scale);
        return (window, inside);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2)]
    public Task A_light_for_every_ten_squats(double scale) => Ui.Run(() =>
    {
        var (window, inside) = Open(Stats([.. Enumerable.Range(0, 9).Select(i => (Thursday.AddDays(-i), 10 * i)), (Thursday.AddDays(-9), 5)]), scale);
        var pixels = Ui.Draw(inside, $"weeks-{scale * 100}", scale);
        int width = (int)Math.Round(inside.ActualWidth * scale);
        var origin = window.Recent.TransformToAncestor(inside).Transform(new Point());
        Rgb At(int day, int row)
        {
            var slot = window.Recent.Place(day, row);
            int x = (int)Math.Round((origin.X + slot.X + slot.Width / 2) * scale), y = (int)((origin.Y + slot.Y + slot.Height / 2) * scale), i = 4 * (y * width + x);
            return new(pixels[i + 2], pixels[i + 1], pixels[i]);
        }

        var (light, empty) = (Look.Of(Look.Colour("Light")), Look.Of(Look.Colour("Empty")));
        int today = window.Recent.Weeks!.Today;
        for (int day = 0; day <= today; day++)
            for (int row = 0; row < Weeks.Rows; row++)
            {
                if ((day, row) == (today - 9, 0)) continue;
                Assert.Equal(today - day <= 8 && row < today - day ? light : empty, At(day, row));
            }
        var half = At(today - 9, 0);
        Assert.InRange(half.R, empty.R + 60, light.R - 60);

        // No slot touches another one, and all of them are inside.
        var slots = Enumerable.Range(0, Weeks.Days).SelectMany(d => Enumerable.Range(0, Weeks.Rows).Select(r => window.Recent.Place(d, r))).ToArray();
        for (int i = 0; i < slots.Length; i++)
        {
            Assert.True(new Rect(window.Recent.RenderSize).Contains(slots[i]));
            for (int j = 0; j < i; j++) Assert.True(Rect.Intersect(slots[i], slots[j]) is { IsEmpty: true });
        }
    });

    [Fact]
    public Task The_day_that_is_pointed_at_says_what_happened() => Ui.Run(() =>
    {
        var stats = Stats([.. Enumerable.Repeat((Thursday, 10), 12), (Thursday.AddDays(-9), 10)]);
        for (int i = 0; i < 10; i++) stats.Record(BreakOutcome.Skipped, 0, Thursday.ToDateTime(new TimeOnly(9, 0)));
        var (window, inside) = Open(stats);
        var recent = window.Recent;
        Assert.Equal("Each light is 20 squats", window.WeeksText.Text);

        var there = recent.Place(recent.Weeks!.Today, 3);
        recent.PointAt(recent.DayAt(there.X + there.Width / 2));
        Assert.Equal("Thu 24 Dec: 12 breaks, 120 squats, 10 skipped", window.WeeksText.Text);
        Ui.Fit(inside, (int)inside.ActualWidth, (int)inside.ActualHeight, 1);
        Ui.Draw(inside, "weeks-pointed", 1);
        // Even the longest one has room next to the weeks.
        double end = window.WeeksText.TransformToAncestor(inside).Transform(new Point(window.WeeksText.ActualWidth, 0)).X;
        window.WeeksText.Measure(new Size(double.PositiveInfinity, 100));
        Assert.True(window.WeeksText.DesiredSize.Width <= recent.TransformToAncestor(inside).Transform(new Point()).X - 24 - 6, $"{window.WeeksText.DesiredSize.Width}, {end}");

        recent.PointAt(recent.Weeks.Today + 1); // tomorrow
        Assert.Equal("Each light is 20 squats", window.WeeksText.Text);

        for (int day = 0; day < Weeks.Days; day++) // every pixel belongs to a day, and those between two weeks to the closest one
        {
            var slot = recent.Place(day, 0);
            Assert.Equal(day, recent.DayAt(slot.X + 1));
            Assert.Equal(day, recent.DayAt(slot.Right - 1));
        }
        Assert.Equal((0, Weeks.Days - 1), (recent.DayAt(0), recent.DayAt(recent.ActualWidth)));
    });

    [Theory]
    [InlineData("bs-Latn-BA", "30 Nov - 6 Dec", "7 - 13 Dec")]
    [InlineData("en-US", "29 Nov - 5 Dec", "6 - 12 Dec")]
    [InlineData("ar-EG", "28 Nov - 4 Dec", "5 - 11 Dec")]
    public Task The_sums_are_below_their_weeks_and_can_be_heard(string region, string first, string second) => Ui.Run(() =>
    {
        var (window, _) = Open(Stats((Thursday, 10), (Thursday.AddDays(-7), 30), (Thursday.AddDays(-20), 40)), region: region);

        var sums = window.WeekSums.Children.Cast<TextBlock>().ToArray();
        Assert.Equal([$"{first}  40", $"{second}  0", "Last week  30", "This week  10"], sums.Select(t => string.Concat(t.Inlines.OfType<Run>().Select(r => r.Text))));
        Assert.Equal($"Squats per day. This week: 10. Last week: 30. {second}: 0. {first}: 40", AutomationProperties.GetName(window.Recent));
        foreach (var (sum, week) in sums.Select((s, i) => (s, i)))
        {
            double left = sum.TransformToVisual(window.Recent).Transform(new Point()).X;
            Assert.Equal(window.Recent.Place(7 * week, 0).X, left, tolerance: 1);
            sum.Measure(new Size(double.PositiveInfinity, 100));
            Assert.InRange(sum.DesiredSize.Width, 20, window.Recent.ActualWidth / Weeks.Count - 4);
        }
    });

    [Fact]
    public Task Without_a_single_squat_there_is_nothing_to_show() => Ui.Run(() =>
    {
        var (window, _) = Open(Stats());

        Assert.Equal("No breaks yet today", window.TodayText.Text);
        Assert.Equal((Visibility.Collapsed, Visibility.Collapsed), (window.Overview.Visibility, window.WeeksText.Visibility));
    });
}
