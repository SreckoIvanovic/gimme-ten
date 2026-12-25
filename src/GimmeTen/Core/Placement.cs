namespace GimmeTen;

/// <summary>Whether a whole squat fits in the picture, and what to do when it doesn't.</summary>
public static class Placement
{
    // Of the picture's height. A squat needs about four face heights of picture: the head itself, and the way down. With a
    // bigger face it can't fit however the screen is tilted, so only stepping back helps.
    private const double BigFace = 0.27;
    // Below the head, in face heights and beyond the depth that counts. Getting into place takes more than staying there,
    // so that nobody at the border is sent back and forth.
    private const double ToStart = 1.0, ToStay = 0.6;

    /// <summary>What has to change before squats can be counted, or null when everything is fine.</summary>
    /// <param name="face">Where the face is now.</param>
    /// <param name="wasFine">What the answer was the last time.</param>
    public static BreakHint? Problem(SquatCounter counter, FaceBox face, double frameHeight, bool wasFine)
    {
        bool tooClose = (counter.StandingFace ?? face.Height) > BigFace * frameHeight;
        if (counter.RoomBelow(frameHeight) is not { } room)
            return tooClose ? BreakHint.StandUp : SquatCounter.IsCutOff(face.CenterY, face.Height) ? BreakHint.TiltUp : BreakHint.StandStill;

        if (room > counter.DownAt + (wasFine ? ToStay : ToStart)) return null;
        // The head is low in the picture, so the camera looks too high up.
        return tooClose ? BreakHint.StepBack : BreakHint.TiltDown;
    }
}
