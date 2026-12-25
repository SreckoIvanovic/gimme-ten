namespace GimmeTen;

/// <summary>What was done in the last four weeks, for the small blind in the settings: a column for every day, a light for every ten squats.</summary>
public sealed class Weeks
{
    public const int Count = 4, Days = 7 * Count;
    /// <summary>How many lights fit on top of each other.</summary>
    public const int Rows = 8;

    private readonly DateOnly _first;
    private readonly IReadOnlyList<DayStats> _days;

    /// <param name="start">The day a week begins with where this person lives.</param>
    public Weeks(StatsStore stats, DateOnly today, DayOfWeek start)
    {
        Today = Days - 7 + (today.DayOfWeek - start + 7) % 7;
        _first = today.AddDays(-Today);
        _days = stats.Days(_first, Days);
        PerLight = Steps().First(step => _days.Max(d => d.Squats) <= step * Rows);
    }

    /// <summary>Which column is today. Those after it are still to come.</summary>
    public int Today { get; }

    public DayStats this[int day] => _days[day];

    public bool IsEmpty => _days.All(d => d is { Breaks: 0, Squats: <= 0, Skipped: 0 });

    /// <summary>Ten, or as many as it takes for the best day to fit.</summary>
    public long PerLight { get; }

    /// <summary>10, 20, 50, 100, 200 and so on.</summary>
    private static IEnumerable<long> Steps()
    {
        for (long ten = 10; ; ten *= 10)
        {
            yield return ten;
            yield return 2 * ten;
            yield return 5 * ten;
        }
    }

    /// <summary>A half means that the last one is half as bright.</summary>
    public double Lights(int day) => Math.Max(0, _days[day].Squats) / (double)PerLight;

    /// <summary>Still to come. After a flight to the west a day can come twice, so there may already be something in it.</summary>
    public bool IsAhead(int day) => day > Today && Lights(day) == 0;

    /// <param name="week">0 is the first of the four, and the last one is this week.</param>
    public long Squats(int week) => _days.Skip(7 * week).Take(7).Sum(d => (long)Math.Max(0, d.Squats));

    public string Name(int week) => Texts.Week(Count - 1 - week, _first.AddDays(7 * week));

    public string About(int day) => Texts.Day(_first.AddDays(day), _days[day]);
}
