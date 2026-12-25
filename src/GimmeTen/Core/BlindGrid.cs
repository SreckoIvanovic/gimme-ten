namespace GimmeTen;

/// <summary>Neighbouring slots of a blind.</summary>
public readonly record struct Cells(int Row, int Column, int Rows, int Columns);

/// <summary>
/// The slats of a blind and the slots between them that let light through. Everything is in the real pixels of the screen,
/// and in whole ones, so that the edges are sharp at every size.
/// </summary>
/// <param name="Pitch">From one slat to the next.</param>
/// <param name="Gap">From one slot to the next.</param>
/// <param name="Floor">Where the last slat stands on the rail. There are no slats below it.</param>
public sealed record BlindGrid(int Width, int Height, int Pitch, int Gap, int Floor)
{
    /// <summary>What the slots look like. They are in the same places in every weave.</summary>
    public Weave Weave { get; init; }

    /// <summary>Counted from the rail up, so the first one is usually cut off by the edge of the screen.</summary>
    public int Rows => (Floor + Pitch - 1) / Pitch;
    public int Columns => (Width + Gap - 1) / Gap;
    public int Top => Floor - Rows * Pitch;
    public int Left => (Width - Columns * Gap) / 2;
}
