namespace GimmeTen;

/// <summary>
/// Picks the camera frames that are looked at. Frames never come exactly on time, so one that is a little early still
/// counts. Without that, every second frame of a camera that sends just as many as wanted would be skipped.
/// </summary>
public sealed class Pace(double interval)
{
    private const double Early = 0.25; // share of the interval

    private double _next = double.NegativeInfinity;

    public bool IsDue(double now)
    {
        if (now < _next - Early * interval) return false;
        // From when it was due and not from now, so that being late does not add up. After a longer gap it starts over.
        _next = Math.Max(_next, now - interval / 2) + interval;
        return true;
    }
}
