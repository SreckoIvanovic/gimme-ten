namespace GimmeTen;

/// <summary>Where the face is in the picture, in pixels from the top left corner.</summary>
public readonly record struct FaceBox(double X, double Y, double Width, double Height)
{
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;
}

/// <summary>What one camera frame says about the head. Only numbers, no picture.</summary>
/// <param name="Light">How bright the picture is as a whole, from 0 (black) to 255. Null when nobody knows.</param>
public readonly record struct HeadSample(double Seconds, FaceBox? Face, int FrameWidth, int FrameHeight, double? Light = null)
{
    public HeadFrame ToFrame() => Face is { } f ? new HeadFrame(Seconds, f.CenterY, f.Height, f.Width) : new HeadFrame(Seconds, null);
}
