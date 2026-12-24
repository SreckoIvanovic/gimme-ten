namespace GimmeTen;

/// <summary>Where the face is in the picture, in pixels from the top left corner.</summary>
public readonly record struct FaceBox(double X, double Y, double Width, double Height)
{
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;
}

/// <summary>What one camera frame says about the head. Only numbers, no picture.</summary>
public readonly record struct HeadSample(double Seconds, FaceBox? Face, int FrameWidth, int FrameHeight)
{
    public HeadFrame ToFrame() => Face is { } f ? new HeadFrame(Seconds, f.CenterY, f.Height) : new HeadFrame(Seconds, null);
}

internal static class FacePicker
{
    private const double ForgetAfterSeconds = 2;

    /// <summary>
    /// With more people in the picture: the one we were already following, or the closest one (the biggest face) at first.
    /// </summary>
    public static FaceBox? Pick(IReadOnlyList<FaceBox> faces, FaceBox? last, double secondsSinceLast)
    {
        if (faces.Count == 0) return null;
        if (last is not { } l || secondsSinceLast > ForgetAfterSeconds) return faces.MaxBy(f => f.Width);

        // How different a face is from the last one: by place and by size, both in face widths.
        double Distance(FaceBox f) =>
            Math.Sqrt(Math.Pow(f.CenterX - l.CenterX, 2) + Math.Pow(f.CenterY - l.CenterY, 2)) / l.Width +
            3 * Math.Abs(Math.Log(f.Width / l.Width));
        return faces.MinBy(Distance);
    }
}
