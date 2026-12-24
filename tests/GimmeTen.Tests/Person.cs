namespace GimmeTen.Tests;

/// <summary>
/// An invented person in front of the camera: turns a movement, given in face heights, into the frames the counter gets.
/// The seed makes every run the same.
/// </summary>
internal sealed class Person(int seed = 7)
{
    private readonly Random _random = new(seed);

    /// <summary>Height of the face in pixels while standing.</summary>
    public double Face { get; init; } = 100;
    public double StandingAt { get; init; } = 200;
    public double FramesPerSecond { get; init; } = 15;
    /// <summary>Share of frames in which Windows doesn't find the face.</summary>
    public double Missed { get; init; }
    /// <summary>Jitter of the face box, in face heights.</summary>
    public double Noise { get; init; } = 0.06;

    /// <param name="drop">How far down the head is at a moment, in face heights.</param>
    /// <param name="size">Size of the face compared to standing (closer to the camera = bigger).</param>
    public IEnumerable<HeadFrame> Moves(double seconds, Func<double, double> drop, Func<double, double>? size = null)
    {
        for (double t = 0; t < seconds; t += 1 / FramesPerSecond)
        {
            if (_random.NextDouble() < Missed) { yield return new HeadFrame(t, null); continue; }
            double y = StandingAt + (drop(t) + Jitter(Noise)) * Face;
            yield return new HeadFrame(t, y, Face * (size?.Invoke(t) ?? 1) * (1 + Jitter(0.08)));
        }
    }

    /// <summary>Squats of the given depth and length one after another, starting at a moment.</summary>
    public static Func<double, double> Squats(double depth = 2.2, double seconds = 3, double start = 1, int count = int.MaxValue, double rest = 0) => t =>
    {
        double since = t - start, period = seconds + rest;
        if (since < 0 || since >= count * period) return 0;
        double into = since % period;
        return into < seconds ? depth * (1 - Math.Cos(2 * Math.PI * into / seconds)) / 2 : 0;
    };

    /// <summary>0 before 0, 1 after 1, and a soft step in between.</summary>
    public static double Ease(double x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

    private double Jitter(double amount) => (_random.NextDouble() - 0.5) * amount;
}
