using System.Globalization;

namespace GimmeTen;

public sealed class DayStats
{
    /// <summary>Breaks that were done, seen by the camera or on your honor.</summary>
    public int Breaks { get; set; }
    public int Squats { get; set; }
    /// <summary>How many of the breaks were on your honor.</summary>
    public int OnHonor { get; set; }
    public int Skipped { get; set; }

    internal void Add(DayStats other)
    {
        Breaks += other.Breaks;
        Squats += other.Squats;
        OnHonor += other.OnHonor;
        Skipped += other.Skipped;
    }
}

/// <summary>Breaks and squats per day, in a small JSON file on this computer.</summary>
public sealed class StatsStore(string path, Action<string>? log = null)
{
    // What could not be saved yet because something else had the file open.
    private readonly SortedDictionary<string, DayStats> _pending = [];

    /// <param name="end">When the break ended, in local time. A break over midnight belongs to the new day.</param>
    public void Record(BreakOutcome outcome, int squats, DateTime end)
    {
        var day = outcome switch
        {
            BreakOutcome.Completed => new DayStats { Breaks = 1, Squats = squats },
            BreakOutcome.OnHonor => new DayStats { Breaks = 1, Squats = squats, OnHonor = 1 },
            BreakOutcome.Skipped => new DayStats { Skipped = 1, Squats = squats },
            _ when squats > 0 => new DayStats { Squats = squats }, // cut short, for example because the computer was locked
            _ => null, // nobody was there
        };
        if (day == null) return;
        Add(_pending, Key(DateOnly.FromDateTime(end)), day);

        // Always on top of what the file holds. If it can't be read now, it must not be replaced either.
        if (JsonFile.Read<SortedDictionary<string, DayStats>>(path, out var days, log) == FileState.Unreadable) return;
        days ??= [];
        foreach (var (key, value) in _pending) Add(days, key, value);
        if (JsonFile.Write(path, days, log)) _pending.Clear();
    }

    /// <summary>The sum of the last days, today included.</summary>
    public DayStats Sum(DateOnly today, int days)
    {
        var sum = new DayStats();
        foreach (var day in Days(today.AddDays(1 - days), days)) sum.Add(day);
        return sum;
    }

    /// <summary>One day after the other. Those without a break are empty.</summary>
    public IReadOnlyList<DayStats> Days(DateOnly first, int count)
    {
        JsonFile.Read<SortedDictionary<string, DayStats>>(path, out var saved, log);
        var days = new DayStats[count];
        for (int i = 0; i < count; i++)
        {
            string key = Key(first.AddDays(i));
            days[i] = new DayStats();
            if (saved?.GetValueOrDefault(key) is { } s) days[i].Add(s);
            if (_pending.GetValueOrDefault(key) is { } p) days[i].Add(p);
        }
        return days;
    }

    private static void Add(SortedDictionary<string, DayStats> days, string key, DayStats value)
    {
        if (days.TryGetValue(key, out var day) && day != null) day.Add(value);
        else (days[key] = new DayStats()).Add(value);
    }

    private static string Key(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
