namespace GimmeTen;

/// <summary>Whether a whole squat fits in the picture, and what to do when it doesn't.</summary>
public static class Placement
{
    // Of the picture's height. With a bigger face a squat can't fit however the screen is tilted, so only stepping back helps.
    private const double BigFace = 0.27;

    // Below the head, in face heights. Measured: squats go 2 to 3 of them deep, and the face has to be seen at the bottom,
    // because on the way it is often too blurred to be found.
    private const double Enough = 3.0;
    // Someone who stands close can't have that much. Squats that don't go so deep still fit.
    private const double Least = 2.4;
    // Kept free above for the head itself and for a screen that is never tilted exactly right.
    private const double Above = 1.8;
    // Getting into place takes more than staying there, so that nobody at the border is sent back and forth.
    private const double Slack = 0.4;

    /// <summary>A squat seen from here is one, even if there is a better place to stand. With less room it can also be someone who
    /// bends down to the screen.</summary>
    public static bool CanCount(SquatCounter counter, double frameHeight) => counter.RoomBelow(frameHeight) > Least;

    /// <summary>What has to change before squats can be counted, or null when everything is fine.</summary>
    /// <param name="face">Where the face is now.</param>
    /// <param name="wasFine">What the answer was the last time.</param>
    public static BreakHint? Problem(SquatCounter counter, FaceBox face, double frameHeight, bool wasFine)
    {
        double size = counter.StandingFace ?? face.Height;
        bool tooClose = size > BigFace * frameHeight;
        if (counter.RoomBelow(frameHeight) is not { } room)
        {
            // On the way back from the computer the head comes in from above by itself. Only when it stays there, the screen is wrong.
            if (counter.StandsCutOff && !tooClose) return BreakHint.TiltUp;
            return tooClose || SquatCounter.IsCutOff(face.CenterY, face.Height) ? BreakHint.StandUp : BreakHint.StandStill;
        }

        double needed = counter.LeftThePicture ? Enough : Math.Clamp(frameHeight / size - Above, Least, Enough) - (wasFine ? Slack : 0);
        if (room > needed) return null;
        // The head is low in the picture, so the camera looks too high up.
        return tooClose ? BreakHint.StepBack : BreakHint.TiltDown;
    }
}
