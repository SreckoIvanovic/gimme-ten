using System.Globalization;

namespace GimmeTen;

/// <summary>
/// A recording of what the camera saw as numbers: when, and where the face was. There is no picture in it. Real squats
/// recorded this way can be replayed in tests as often as needed.
/// </summary>
public sealed record HeadRecording(int Squats, string Note, IReadOnlyList<HeadSample> Samples)
{
    private const string Header = "seconds,face_x,face_y,face_width,face_height,frame_width,frame_height,light,who";

    public void Save(TextWriter writer)
    {
        writer.WriteLine($"# squats: {Squats.ToString(CultureInfo.InvariantCulture)}");
        writer.WriteLine($"# note: {Note.ReplaceLineEndings(" ")}");
        writer.WriteLine(Header);
        foreach (var s in Samples)
        {
            string face = s.Face is { } f ? $"{N(f.X)},{N(f.Y)},{N(f.Width)},{N(f.Height)}" : ",,,";
            writer.WriteLine($"{s.Seconds.ToString("0.000", CultureInfo.InvariantCulture)},{face},{s.FrameWidth},{s.FrameHeight},{(s.Light is { } light ? N(light) : "")},{s.Who}");
        }
    }

    public static HeadRecording Load(TextReader reader)
    {
        int squats = 0;
        string note = "";
        var samples = new List<HeadSample>();
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith("# squats:")) squats = int.Parse(line["# squats:".Length..], CultureInfo.InvariantCulture);
            else if (line.StartsWith("# note:")) note = line["# note:".Length..].Trim();
            if (line.Length == 0 || line[0] is '#' or 's') continue;

            string[] p = line.Split(',');
            FaceBox? face = p[1].Length == 0 ? null : new FaceBox(D(p[1]), D(p[2]), D(p[3]), D(p[4]));
            var (light, who) = p.Length < 9 ? ("", "0") : (p[7], p[8]); // the first recordings knew neither
            samples.Add(new HeadSample(D(p[0]), face, (int)D(p[5]), (int)D(p[6]), light.Length == 0 ? null : D(light), (int)D(who)));
        }
        return new HeadRecording(squats, note, samples);
    }

    private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    private static double D(string text) => double.Parse(text, CultureInfo.InvariantCulture);
}
