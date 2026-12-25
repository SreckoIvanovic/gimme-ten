namespace GimmeTen;

/// <summary>
/// Whether a whole squat fits in the picture, and what to do when it doesn't. It gets every face right after the counter, and
/// learns from the squats: a place from which they are seen is good enough, whatever was measured before.
/// </summary>
public sealed class Placement
{
    // Of the picture's height. With a bigger face a squat can't fit however the screen is tilted, so only stepping back helps.
    private const double BigFace = 0.27;

    // Below the head, in face heights. Measured: squats go 2 to 3 of them deep, and the face has to be seen at the bottom,
    // because on the way it is often too blurred to be found.
    private const double Enough = 3.0;
    // Someone who stands close can't have that much. Squats that don't go so deep still fit.
    private const double Least = 2.4;
    // Where even the deepest ones fit.
    private const double Plenty = 3.6;
    // Kept free above for the head itself and for a screen that is never tilted exactly right.
    private const double Above = 1.8;
    // Getting into place takes more than staying there, so that nobody at the border is sent back and forth.
    private const double Slack = 0.4;
    // Seconds. Whoever still stands there after that can't or doesn't want to do anything about it. Then it's worth a try.
    private const double Patience = 5;

    private double _proven = Enough;    // so much room was enough before
    private double _missedAt;           // and so much wasn't
    private double? _tightSince;
    private int _counted, _missed;

    /// <summary>Below the head of the standing person, in face heights.</summary>
    public double? Room { get; private set; }

    /// <summary>A squat seen from here is one, even if there is a better place to stand. With less room it can also be someone who
    /// bends down to the screen.</summary>
    public bool CanCount => Room > Least;

    /// <summary>What has to change before squats can be counted, or null when everything is fine.</summary>
    /// <param name="face">Where the face is now.</param>
    /// <param name="wasFine">What the answer was the last time.</param>
    public BreakHint? See(SquatCounter counter, HeadSample sample, FaceBox face, bool wasFine)
    {
        double size = counter.StandingFace ?? face.Height;
        bool tooClose = size > BigFace * sample.FrameHeight, squat = counter.Count > _counted;
        _counted = counter.Count;
        Room = counter.RoomBelow(sample.FrameHeight);
        if (Room is not { } room)
        {
            _tightSince = null;
            // On the way back from the computer the head comes in from above by itself. Only when it stays there, the screen is wrong.
            if (counter.StandsCutOff && !tooClose) return BreakHint.TiltUp;
            return tooClose || SquatCounter.IsCutOff(face.CenterY, face.Height) ? BreakHint.StandUp : BreakHint.StandStill;
        }

        if (squat && CanCount) _proven = Math.Min(_proven, room - Slack / 2);
        if (counter.Missed != _missed) (_missed, _missedAt) = (counter.Missed, room);
        double needed = Math.Min(_proven, Math.Clamp(sample.FrameHeight / size - Above, Least, Enough)) - (wasFine ? Slack : 0);
        // A squat that wasn't seen says more than any number. Only a single one, before all others, may just have been a look at the feet.
        if (_missed > 0) needed = _missed > 1 || counter.Count > 0 ? Math.Clamp(_missedAt + Slack, Enough, Plenty) : Enough;

        BreakHint? advice = room <= needed ? tooClose ? BreakHint.StepBack : BreakHint.TiltDown // low in the picture: the camera looks too high up
            : _missed > 1 && _missedAt > Plenty ? BreakHint.LookUp // there was room for all of it, but the face was gone
            : null;

        bool mayWork = advice != null && CanCount && _missed == 0;
        if (!mayWork) _tightSince = null;
        else if (sample.Seconds - (_tightSince ??= sample.Seconds) >= Patience)
        {
            (_proven, _tightSince) = (room - Slack / 2, null);
            return null;
        }
        return advice;
    }
}
