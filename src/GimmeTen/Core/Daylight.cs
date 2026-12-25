namespace GimmeTen;

/// <summary>A colour, without any window system.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    /// <summary>Written like everywhere else: 0xFFE3AE.</summary>
    public static implicit operator Rgb(int colour) => new((byte)(colour >> 16), (byte)(colour >> 8), (byte)colour);

    public static Rgb Mix(Rgb from, Rgb to, double part)
    {
        byte At(byte a, byte b) => (byte)Math.Round(a + (b - a) * Math.Clamp(part, 0, 1));
        return new(At(from.R, to.R), At(from.G, to.G), At(from.B, to.B));
    }

    /// <summary>How bright it looks, 0 to 1, as the web guidelines define it.</summary>
    public double Luminance
    {
        get
        {
            static double Linear(byte v) => v / 255.0 is var x && x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
            return 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);
        }
    }
}

/// <summary>What shines through a blind at one moment.</summary>
/// <param name="High">At the top of the screen.</param>
/// <param name="Low">Near the ground.</param>
public readonly record struct Daylight(Rgb High, Rgb Low)
{
    /// <summary>One colour for everything that is too small for two.</summary>
    public Rgb Middle => Rgb.Mix(High, Low, 0.5);
}

/// <summary>The light behind a blind from morning till night. Halfway from one time of day to the next, it is a mix of both.</summary>
public sealed record Sky(Daylight Night, Daylight Dawn, Daylight Day, Daylight Noon, Daylight Dusk)
{
    /// <summary>One that is always the same, because it doesn't come from the sun.</summary>
    public Sky(Daylight light) : this(light, light, light, light, light) { }

    public Daylight At(TimeOnly time)
    {
        ReadOnlySpan<(double Hour, Daylight Light)> hours =
            [(0, Night), (5, Night), (6.5, Dawn), (8.5, Day), (12, Noon), (14, Noon), (17, Day), (19.5, Dusk), (21.5, Night), (24, Night)];
        double hour = time.ToTimeSpan().TotalHours;
        int next = 1;
        while (hours[next].Hour <= hour) next++;
        var (from, to) = (hours[next - 1], hours[next]);
        double part = (hour - from.Hour) / (to.Hour - from.Hour);
        return new(Rgb.Mix(from.Light.High, to.Light.High, part), Rgb.Mix(from.Light.Low, to.Light.Low, part));
    }
}
