using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Media.FaceAnalysis;

namespace GimmeTen.Camera;

/// <summary>
/// Finds the face of the one who does the squats, with the detector that comes with Windows. The detector has two weak spots. A head
/// on its way down or up is smeared, above all in the evening, when the camera takes longer for every picture. And whoever stands far
/// away is too small, because the detector shrinks every picture before it looks. So when there is no face, a second look goes to the
/// place where it was, from closer up and with some of the smear taken back.
/// </summary>
internal sealed class FaceFinder(FaceDetector detector)
{
    private const int LooksAt = 640;        // pixels along the longer side. More of them the detector doesn't use anyway
    private const double Easy = 45;         // of those pixels. A face that wide is found, even in the dark
    // How far apart the pixels are that are compared to take the smear back, in face heights. Tried out with a photo that was moved
    // up and down in the light of day, of an evening and nearly in the dark.
    private const double Reach = 0.13;

    private readonly FacePicker _picker = new();
    private byte[] _part = [], _other = [];
    private int _next;

    /// <summary>How often a face was looked for, how often it was there, and how often only the second look has found it.</summary>
    public (int All, int Found, int Second) Looks { get; private set; }

    /// <summary>Changes when it is somebody else's face than before.</summary>
    public int Who => _picker.Who;

    /// <summary>How bright the last picture was as a whole, from 0 (black) to 255.</summary>
    public double Light { get; private set; }

    /// <param name="gray">The whole picture, one byte per pixel.</param>
    /// <param name="width">Of the picture.</param>
    /// <param name="height">Of the picture.</param>
    /// <param name="now">When it was taken, in seconds.</param>
    public async Task<FaceBox?> FindAsync(byte[] gray, int width, int height, double now)
    {
        int scale = Math.Max(1, Math.Max(width, height) / LooksAt), across = width / scale, down = height / scale;
        var face = await LookAsync(0, 0, scale, 0);
        bool atFirst = face != null;
        long sum = 0;
        foreach (byte pixel in _part) sum += pixel;
        Light = (double)sum / _part.Length;

        if (!atFirst && _picker.Followed(now) is { } last)
        {
            int closer = Math.Clamp((int)(last.Width / Easy), 1, scale);
            int x = Math.Clamp((int)last.CenterX - closer * across / 2, 0, width - closer * across);
            int y = Math.Clamp((int)last.CenterY - closer * down / 2, 0, height - closer * down);
            face = await LookAsync(x, y, closer, Math.Max(1, (int)Math.Round(Reach * last.Height / closer)));
        }
        else if (!atFirst && scale > 1)
        {
            // Maybe someone stands far away. One part of the picture after the other: all of them take about half a second.
            int closer = scale - 1, columns = 2 * (width - closer * across) / (closer * across) + 1, rows = 2 * (height - closer * down) / (closer * down) + 1;
            _next = (_next + 1) % (columns * rows);
            face = await LookAsync(_next % columns * closer * across / 2, _next / columns * closer * down / 2, closer, 0);
        }

        Looks = (Looks.All + 1, Looks.Found + (face == null ? 0 : 1), Looks.Second + (face == null || atFirst ? 0 : 1));
        return face;

        async Task<FaceBox?> LookAsync(int left, int top, int step, int reach)
        {
            if (_part.Length != across * down) (_part, _other) = (new byte[across * down], new byte[across * down]);
            Shrink(gray, width, height, left, top, step, _part, across);
            if (reach > 0)
            {
                Sharpen(_part, _other, across, reach);
                (_part, _other) = (_other, _part);
            }
            using var picture = SoftwareBitmap.CreateCopyFromBuffer(_part.AsBuffer(), BitmapPixelFormat.Gray8, across, down);
            var faces = await detector.DetectFacesAsync(picture);
            return _picker.Pick([.. faces.Select(f => f.FaceBox).Select(b => new FaceBox(left + b.X * step, top + b.Y * step, b.Width * step, b.Height * step))], now, width);
        }
    }

    /// <summary>
    /// A part of the picture, made smaller by a whole number. Every pixel has a say in it, which takes away most of the noise of a dark
    /// room. When nothing has to be made smaller, the neighbours do the same.
    /// </summary>
    internal static void Shrink(byte[] from, int width, int height, int left, int top, int step, byte[] to, int across)
    {
        int down = to.Length / across;
        for (int y = 0, at = 0; y < down; y++)
            for (int x = 0; x < across; x++, at++)
            {
                int column = left + x * step, row = top + y * step, sum = 0;
                if (step == 1)
                {
                    int above = Math.Max(0, row - 1) * width, middle = row * width, below = Math.Min(height - 1, row + 1) * width;
                    int before = Math.Max(0, column - 1), after = Math.Min(width - 1, column + 1);
                    sum = from[above + before] + 2 * from[above + column] + from[above + after]
                        + 2 * (from[middle + before] + 2 * from[middle + column] + from[middle + after])
                        + from[below + before] + 2 * from[below + column] + from[below + after];
                    to[at] = (byte)((sum + 8) >> 4);
                    continue;
                }
                for (int i = 0; i < step; i++)
                    for (int j = 0; j < step; j++) sum += from[(row + i) * width + column + j];
                to[at] = (byte)((sum + step * step / 2) / (step * step));
            }
    }

    /// <summary>Takes back some of the smear of a head that moves up or down: every pixel gets as different again from the ones above and
    /// below it.</summary>
    internal static void Sharpen(byte[] from, byte[] to, int across, int reach)
    {
        int down = from.Length / across;
        for (int y = 0, at = 0; y < down; y++)
        {
            int above = Math.Max(0, y - reach) * across, below = Math.Min(down - 1, y + reach) * across;
            for (int x = 0; x < across; x++, at++)
                to[at] = (byte)Math.Clamp(2 * from[at] - (from[above + x] + from[below + x]) / 2, 0, 255);
        }
    }
}
