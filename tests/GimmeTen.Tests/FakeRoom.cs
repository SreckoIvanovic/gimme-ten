using Windows.Graphics.Imaging;
using Windows.Storage;

namespace GimmeTen.Tests;

/// <summary>A portrait at one size. It is made from Pictures/face.jpg (see the README next to it).</summary>
internal sealed class Portrait
{
    // Where the detector finds the face in the photo.
    private const double FaceLeft = 173, FaceTop = 108, FaceAcross = 180, FaceDown = 232;

    public required byte[] Gray { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required double Scale { get; init; }

    public double FaceWidth => FaceAcross * Scale;
    public double FaceHeight => FaceDown * Scale;
    public double FaceX => (FaceLeft + FaceAcross / 2) * Scale;
    public double FaceY => (FaceTop + FaceDown / 2) * Scale;

    public static async Task<Portrait> WithFaceAsync(double width)
    {
        double scale = width / FaceAcross;
        var file = await StorageFile.GetFileFromPathAsync(Path.Combine(AppContext.BaseDirectory, "Pictures", "face.jpg"));
        using var stream = await file.OpenAsync(FileAccessMode.Read);
        var photo = await BitmapDecoder.CreateAsync(stream);
        int across = (int)(photo.PixelWidth * scale), down = (int)(photo.PixelHeight * scale);
        var size = new BitmapTransform { ScaledWidth = (uint)across, ScaledHeight = (uint)down, InterpolationMode = BitmapInterpolationMode.Fant };
        var pixels = (await photo.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, size,
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage)).DetachPixelData();
        return new Portrait { Gray = [.. Enumerable.Range(0, across * down).Select(i => pixels[4 * i])], Width = across, Height = down, Scale = scale };
    }
}

/// <summary>What a camera sees: a wall and, if someone is there, a head that moves up or down while the shutter is open.</summary>
/// <param name="light">1 is a bright room, 0.35 an evening with a lamp, 0.18 is nearly dark.</param>
/// <param name="noise">In shades of gray.</param>
internal sealed class FakeRoom
{
    private readonly double _light;
    private readonly byte[] _wall;
    private readonly sbyte[] _noise;
    private readonly Random _random = new(1);

    public int Width { get; }
    public int Height { get; }

    public FakeRoom(double light, double noise, int width = 1280, int height = 720)
    {
        (_light, Width, Height) = (light, width, height);
        (_wall, _noise) = (new byte[width * height], new sbyte[width * height + 100_000]);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++) _wall[y * Width + x] = (byte)((128 + 20 * Math.Sin(x / 37.0) * Math.Cos(y / 53.0)) * light);
        for (int i = 0; i < _noise.Length; i++)
            _noise[i] = (sbyte)Math.Clamp(noise * (_random.NextDouble() + _random.NextDouble() + _random.NextDouble() - 1.5) * 2, -100, 100);
    }

    /// <param name="who">Whoever is there, in the size in which the camera sees them. Later ones stand in front.</param>
    public byte[] Picture(params (Portrait Portrait, double X, double Y, double Smear)[] who)
    {
        var picture = (byte[])_wall.Clone();
        foreach (var (portrait, x, y, smear) in who) Draw(picture, portrait, (int)(x - portrait.FaceX), (int)Math.Round(y - portrait.FaceY), Math.Max(1, (int)Math.Round(smear)));
        int from = _random.Next(_noise.Length - picture.Length);
        for (int i = 0; i < picture.Length; i++) picture[i] = (byte)Math.Clamp(picture[i] + _noise[from + i], 0, 255);
        return picture;
    }

    // While the shutter is open, every pixel sees the ones above and below it too: the mean of all of them.
    private void Draw(byte[] picture, Portrait portrait, int left, int top, int smear)
    {
        int length = portrait.Height + 2 * smear;
        var sums = new double[length + 1];
        for (int i = Math.Max(0, -left); i < portrait.Width && left + i < Width; i++)
        {
            for (int j = 0; j < length; j++)
            {
                int row = top - smear + j, inside = j - smear;
                sums[j + 1] = sums[j] + (inside >= 0 && inside < portrait.Height ? portrait.Gray[inside * portrait.Width + i] * _light
                    : picture[Math.Clamp(row, 0, Height - 1) * Width + left + i]);
            }
            for (int j = smear / 2; j + smear - smear / 2 <= length; j++)
            {
                int row = top - smear + j;
                if (row >= 0 && row < Height) picture[row * Width + left + i] = (byte)((sums[j - smear / 2 + smear] - sums[j - smear / 2]) / smear);
            }
        }
    }
}
