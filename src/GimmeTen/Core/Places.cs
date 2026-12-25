namespace GimmeTen;

/// <summary>A part of a screen.</summary>
public readonly record struct Box(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double MiddleX => X + Width / 2;
    public double MiddleY => Y + Height / 2;
}

/// <summary>
/// Where the things are that every scene has: the picture of the person, the words, and the way out at the bottom. In pixels.
/// </summary>
/// <param name="Scale">Pixels for one unit of the drawing, which was made for a screen of 1600 x 900.</param>
/// <param name="Words">Below the picture.</param>
/// <param name="Alone">For the words when there is no picture.</param>
/// <param name="Rail">The row at the bottom.</param>
public sealed record Places(double Scale, Box Picture, Box Words, Box Alone, Box Rail)
{
    /// <summary>How large the letters are, in units: what to do, and the reason for it.</summary>
    public (double Hint, double Reason) Letters { get; init; } = (76, 42);
    public (double Hint, double Reason) AloneLetters { get; init; } = (100, 46);

    /// <summary>The last words are in the row at the bottom, because there is no other calm place. Otherwise they are where all the others were.</summary>
    public bool EndsOnRail { get; init; }

    /// <summary>How wide the row of slots next to "Hold Esc to skip" is, in units.</summary>
    public double SkipWidth { get; init; } = 300;
}
