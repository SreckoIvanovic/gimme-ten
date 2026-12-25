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
    private const double Joint = 0.35; // of a slat: the part with the slots, where it hooks into the next one

    /// <summary>
    /// For contrast themes: the slats have no shade, and they are so far apart that a number is made of thick bars instead of
    /// small slots.
    /// </summary>
    public bool Bars { get; init; }

    public double SlotWidth => Bars ? Gap : Gap * 0.78;
    public double SlotHeight => Pitch * (Bars ? 0.72 : 0.215);

    /// <summary>Counted from the rail up, so the first one is usually cut off by the edge of the screen.</summary>
    public int Rows => (Floor + Pitch - 1) / Pitch;
    public int Columns => (Width + Gap - 1) / Gap;
    public int Top => Floor - Rows * Pitch;
    public int Left => (Width - Columns * Gap) / 2;

    /// <summary>
    /// One slot and the slat around it, <see cref="Gap"/> wide and <see cref="Pitch"/> high, as a picture with a hole. The
    /// whole blind is this again and again. Blue, green, red and opacity of every pixel, the colours already multiplied by
    /// the opacity.
    /// </summary>
    public byte[] Paint(Rgb slat)
    {
        double joint = Bars ? Pitch : Pitch * Joint, body = Pitch - joint, middle = body + joint / 2;
        double r = SlotHeight / 2, straight = Bars ? Gap : (SlotWidth - SlotHeight) / 2;
        int edge = Math.Max(1, Pitch / 34);
        var pixels = new byte[Pitch * Gap * 4];
        for (int y = 0, i = 0; y < Pitch; y++)
        {
            double t = y + 0.5;
            double shade = Bars ? 1 : y < edge ? 1.34 : t < body ? 1.10 - 0.24 * t / body : 0.72; // it is round, and lit from above
            for (int x = 0; x < Gap; x++, i += 4)
            {
                double dx = Math.Max(0, Math.Abs(x + 0.5 - Gap / 2.0) - straight), dy = t - middle;
                double solid = Math.Clamp(Math.Sqrt(dx * dx + dy * dy) - r + 0.5, 0, 1);
                pixels[i] = (byte)(slat.B * shade * solid);
                pixels[i + 1] = (byte)(slat.G * shade * solid);
                pixels[i + 2] = (byte)(slat.R * shade * solid);
                pixels[i + 3] = (byte)(255 * solid);
            }
        }
        return pixels;
    }
}
