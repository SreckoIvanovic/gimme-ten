namespace GimmeTen;

/// <summary>A colour, without any window system.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb Mix(Rgb from, Rgb to, double part)
    {
        byte At(byte a, byte b) => (byte)Math.Round(a + (b - a) * Math.Clamp(part, 0, 1));
        return new(At(from.R, to.R), At(from.G, to.G), At(from.B, to.B));
    }
}

/// <summary>
/// The light behind the blind. It has the colour of the light outside at this time of day: pink in the morning, white at
/// noon, orange in the evening and blue like the moon at night.
/// </summary>
/// <param name="High">At the top of the screen.</param>
/// <param name="Low">Near the ground, where it is deeper.</param>
public readonly record struct Daylight(Rgb High, Rgb Low)
{
    private static readonly Daylight
        Night = new(new(0xDF, 0xE8, 0xFB), new(0xAD, 0xC4, 0xEF)),
        Dawn = new(new(0xFF, 0xE6, 0xD6), new(0xFF, 0xBD, 0xA0)),
        Day = new(new(0xFF, 0xF1, 0xD0), new(0xFF, 0xD5, 0x8C)),
        Noon = new(new(0xFF, 0xFB, 0xF0), new(0xFF, 0xEB, 0xC4)),
        Dusk = new(new(0xFF, 0xDC, 0xB4), new(0xFF, 0xA4, 0x6C));

    private static readonly (double Hour, Daylight Light)[] Hours =
        [(0, Night), (5, Night), (6.5, Dawn), (8.5, Day), (12, Noon), (14, Noon), (17, Day), (19.5, Dusk), (21.5, Night), (24, Night)];

    public static Daylight At(TimeOnly time)
    {
        double hour = time.ToTimeSpan().TotalHours;
        int next = Array.FindIndex(Hours, h => h.Hour > hour);
        var (from, to) = (Hours[next - 1], Hours[next]);
        double part = (hour - from.Hour) / (to.Hour - from.Hour);
        return new(Rgb.Mix(from.Light.High, to.Light.High, part), Rgb.Mix(from.Light.Low, to.Light.Low, part));
    }

    /// <summary>One colour for everything that is too small for two.</summary>
    public Rgb Middle => Rgb.Mix(High, Low, 0.5);
}
