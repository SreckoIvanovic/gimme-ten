namespace GimmeTen;

/// <summary>Makes the app's short sounds as WAV files in memory, so there are no recordings to license or ship.</summary>
internal static class Tone
{
    private const int Rate = 44100;
    private const double Volume = 0.32;

    private static readonly int[] Pentatonic = [0, 2, 4, 7, 9];

    /// <summary>One note per squat. They climb two octaves from the first to the last, so the end can be heard coming.</summary>
    public static byte[] Count(int number, int total) => Notes((0, Step((int)Math.Round(10.0 * (number - 1) / Math.Max(1, total - 1)))));

    /// <summary>You are in the picture, go.</summary>
    public static byte[] Ready() => Notes((0, Step(2)), (0.13, Step(5)));

    public static byte[] Done() => Notes((0, Step(5)), (0.11, Step(7)), (0.22, Step(8)), (0.33, Step(10)));

    /// <summary>Frequency of a step of the pentatonic scale from G4.</summary>
    internal static double Step(int step) => 392 * Math.Pow(2, (step / 5 * 12 + Pentatonic[step % 5]) / 12.0);

    internal static byte[] Notes(params (double At, double Frequency)[] notes)
    {
        const double length = 0.55;
        const int samples = (int)(length * Rate);
        var sound = new double[notes.Max(n => (int)(n.At * Rate)) + samples];
        foreach (var (at, frequency) in notes)
        {
            int start = (int)(at * Rate);
            for (int i = 0; i < samples; i++)
            {
                double t = (double)i / Rate, w = 2 * Math.PI * frequency * t;
                double shape = Math.Min(t / 0.004, 1) * Math.Exp(-t * 9) * Math.Min((length - t) / 0.05, 1);
                sound[start + i] += shape * (Math.Sin(w) + 0.25 * Math.Sin(2 * w) + 0.08 * Math.Sin(3 * w));
            }
        }
        return Wav(sound);
    }

    private static byte[] Wav(double[] sound)
    {
        var stream = new MemoryStream();
        var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + sound.Length * 2);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);            // size of what follows about the format
        writer.Write((short)1);      // plain samples
        writer.Write((short)1);      // mono
        writer.Write(Rate);
        writer.Write(Rate * 2);      // bytes per second
        writer.Write((short)2);      // bytes per sample
        writer.Write((short)16);     // bits per sample
        writer.Write("data"u8);
        writer.Write(sound.Length * 2);
        foreach (double s in sound) writer.Write((short)(Math.Clamp(s * Volume, -1, 1) * short.MaxValue));
        return stream.ToArray();
    }
}
