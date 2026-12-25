namespace GimmeTen;

/// <summary>
/// Where things go on the cover of a screen, fitted to whole slats and slots. The number stands on the rail, the picture
/// hangs next to it at the same height, and the words are below the picture. On upright screens all three are on top of
/// each other.
/// </summary>
/// <param name="Scale">Pixels for one unit of the drawing.</param>
/// <param name="NumberMiddle">In slots from the left.</param>
/// <param name="NumberHigh">In slats.</param>
/// <param name="NumberWide">In slots, at most.</param>
public sealed record BlindLayout(BlindGrid Grid, double Scale, Cells Picture, double NumberMiddle, double NumberHigh, double NumberWide)
{
    // Drawn for a screen of 1600 x 900, and for one of 900 x 1600.
    private const double Long = 1600, Short = 900, Rail = 78, Pitch = 28, Gap = 32, Margin = 64;
    private const int WordsColumns = 23, MostSlats = 30;

    private bool Upright => Grid.Height > Grid.Width;

    /// <summary>The top left corner of the words and the room they have, in pixels.</summary>
    public (int X, int Y, int Width, int Height) Words
    {
        get
        {
            int top = Grid.Top + (Picture.Row + Picture.Rows) * Grid.Pitch + (int)(1.3 * Grid.Pitch); // one row of slots lights up around the picture
            int end = Upright ? Grid.Floor - (int)(NumberHigh * Grid.Pitch) : Grid.Floor;
            return (Grid.Left + Picture.Column * Grid.Gap, top, (Upright ? Picture.Columns : WordsColumns) * Grid.Gap, end - top);
        }
    }

    /// <summary>The same for everybody who doesn't know about slats.</summary>
    public Places Places
    {
        get
        {
            var (x, y, width, height) = Words;
            int top = Grid.Top + Picture.Row * Grid.Pitch;
            return new(Scale, new(x, top, Picture.Columns * Grid.Gap, Picture.Rows * Grid.Pitch), new(x, y, width, height), new(x, top, width, y + height - top),
                new(x, Grid.Floor, width, Grid.Height - Grid.Floor)) { Letters = (60, 38), AloneLetters = (100, 42), EndsOnRail = true, SkipWidth = 384 };
        }
    }

    /// <param name="text">How much larger than usual the letters are, 1 to 2.25. They take their room from the picture, on upright screens from the number.</param>
    public static BlindLayout For(int width, int height, double text = 1)
    {
        bool upright = height > width;
        double scale = upright ? Math.Min(width / Short, height / Long) : Math.Min(width / Long, height / Short);
        int pitch = Math.Max(5, (int)Math.Round(Pitch * scale)), gap = Math.Max(5, (int)Math.Round(Gap * scale));
        var grid = new BlindGrid(width, height, pitch, gap, height - (int)Math.Round(Rail * scale));

        // Wider screens keep everything together in the middle.
        double beside = (width - (upright ? Short : Long) * scale) / 2;
        int left = (int)Math.Round((beside + Margin * scale - grid.Left) / gap), whole = grid.Floor / pitch;
        int columns = upright ? grid.Columns - 2 * left : (int)Math.Round(WordsColumns - 5 * (text - 1)), rows = (int)Math.Round(columns * gap * 9.0 / 16 / pitch);
        if (upright)
        {
            int slatsForWords = (int)Math.Round(11 + 4 * (text - 1));
            return new(grid, scale, new Cells(grid.Rows - whole + 2, left, rows, columns), grid.Columns / 2.0, Math.Min(MostSlats, whole - 3 - rows - slatsForWords), columns);
        }

        int high = Math.Min(MostSlats, whole - 2);
        double from = left + WordsColumns + 2.5, to = grid.Columns - left;
        return new(grid, scale, new Cells(grid.Rows - high, left, rows, columns), (from + to) / 2, high, to - from);
    }

    /// <summary>For the other screens: only the number, in the middle.</summary>
    public BlindLayout Alone => this with { NumberMiddle = Grid.Columns / 2.0 };
}
