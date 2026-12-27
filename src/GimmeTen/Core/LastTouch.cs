namespace GimmeTen;

/// <summary>
/// When somebody touched the mouse or the keyboard for the last time. To get the keyboard for a break, this app moves the mouse by
/// nothing, and Windows takes that for a person.
/// </summary>
public sealed class LastTouch
{
    // Windows writes the time down with a clock that only moves every 16 ms, and maybe a little late.
    private static readonly TimeSpan Before = TimeSpan.FromMilliseconds(20), After = TimeSpan.FromMilliseconds(100);
    private TimeSpan? _ours;
    private TimeSpan _person;

    /// <param name="input">When the last input came, whoever made it.</param>
    public TimeSpan Of(TimeSpan input) => _ours is { } ours && input >= ours - Before && input <= ours + After ? _person : input;

    /// <summary>This app is about to move the mouse by nothing.</summary>
    /// <param name="input">When the last input before that came.</param>
    public void IsOurs(TimeSpan input, TimeSpan now) => (_person, _ours) = (Of(input), now);
}
