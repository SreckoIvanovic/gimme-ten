namespace GimmeTen;

/// <summary>
/// Where things go in the scenes that aren't a blind. The picture and the words are in a column on the left, and the rest of the
/// screen belongs to the scene. On upright screens the column is above it or below it.
/// </summary>
/// <param name="Scale">Pixels for one unit of the drawing.</param>
/// <param name="Free">What is left for the scene.</param>
/// <param name="Places">Null on the other screens, where there is nothing but the scene.</param>
public sealed record SceneLayout(int Width, int Height, double Scale, Box Free, Places? Places)
{
    // Drawn for a screen of 1600 x 900, and for one of 900 x 1600.
    private const double Long = 1600, Short = 900, Margin = 64, Top = 48, Gap = 28, Rail = 78;

    public bool Upright => Height > Width;

    /// <param name="text">How much larger than usual the letters are, 1 to 2.25. They take their room from the picture.</param>
    /// <param name="wordsBelow">For upright screens: the column is at the bottom.</param>
    public static SceneLayout For(int width, int height, double text = 1, bool wordsBelow = false)
    {
        bool upright = height > width;
        double scale = Fit(width, height), wide = width / scale, high = height / scale, more = text - 1, rail = high - Rail;
        // Wider and higher screens keep everything together in the middle.
        double x = Margin + (wide - (upright ? Short : Long)) / 2;
        double column = upright ? Short - 2 * Margin : 560 + 90 * more;
        double picture = upright ? column - 190 * more : 560 - 120 * more, below = picture * 9 / 16 + Gap;
        double words = upright ? 350 + 125 * more : 0;
        double y = !upright ? Top + (high - Short) / 2 : wordsBelow ? rail - words - below : Top;
        if (!upright) words = rail - y - below;

        return new(width, height, scale,
            !upright ? Pixels(x + column + Margin, 0, wide, high) : wordsBelow ? Pixels(0, 0, wide, y - Gap) : Pixels(0, y + below + words, wide, rail),
            new(scale, Pixels(x, y, x + picture, y + picture * 9 / 16), Pixels(x, y + below, x + column, y + below + words), Pixels(x, y, x + column, y + below + words),
                Pixels(x, rail, x + column, high)));

        Box Pixels(double left, double top, double right, double bottom)
        {
            var (l, t) = (Math.Round(left * scale), Math.Round(top * scale));
            return new(l, t, Math.Round(right * scale) - l, Math.Round(bottom * scale) - t);
        }
    }

    /// <summary>For the other screens.</summary>
    public static SceneLayout Alone(int width, int height) => new(width, height, Fit(width, height), new(0, 0, width, height), null);

    private static double Fit(int width, int height) => height > width ? Math.Min(width / Short, height / Long) : Math.Min(width / Long, height / Short);
}
