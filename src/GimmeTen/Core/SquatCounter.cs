namespace GimmeTen;

/// <summary>One camera frame: when it was taken, and the centre and size of the face box in pixels (no face: null).</summary>
/// <param name="Who">Another number means that it is somebody else's face than before.</param>
public readonly record struct HeadFrame(double Seconds, double? CenterY, double FaceHeight = 0, double? FaceWidth = null, int Who = 0);

public enum SquatPhase { Calibrating, Standing, Down }

/// <summary>
/// Counts squats from the position of the head alone. Distances are measured in face heights, so the same numbers work
/// close to the camera and far from it.
/// </summary>
public sealed class SquatCounter
{
    /// <summary>How far the head has to drop, in face heights.</summary>
    public double DownAt { get; init; } = 1.4;
    /// <summary>How close to standing it has to come back before the squat counts.</summary>
    public double UpAt { get; init; } = 0.6;

    private const double StillSeconds = 0.6;            // measured in time: a dark room or a slow computer means fewer frames
    private const int StillFrames = 4;
    private const double StillSpread = 0.15;            // face heights
    private const double RoomAbove = 0.1;               // a face at the top edge is cut off: the next move is to fix that, not a squat
    // Shares of the way to go, per frame at 15 frames per second. Fewer or missed frames take bigger steps.
    private const double Smoothing = 0.6;
    private const double Follow = 0.03;                 // people drift a little between squats
    private const double FollowUp = 0.15;               // standing is as high as the head goes, so upwards it is followed sooner
    private const double MinSize = 0.7, MaxSize = 1.4;  // of the face while standing: leaning in is not a squat
    private const double SizePerDrop = 0.15;            // people lean forward at the bottom: measured up to 1.47 at a drop of 2.7
    // Whoever steps back gets lower in the picture too, but in a squat no face gets smaller. The width says so even when the chin is
    // below the picture: at the bottom of 45 real squats it was 1.02 to 1.8 times as wide, and in a single picture 0.92.
    private const double Farther = 0.9, SameSize = 0.93;
    private const double MovedSeconds = 0.24;
    private const int MovedFrames = 3;
    private const double RestSeconds = 1.2;             // that long between standing and down: that's where the person stands now
    private const double LostAfterSeconds = 1.5;
    // On the way down and up the face is blurred and not found for up to 0.65 s. Longer means that the bottom was not seen either.
    private const double GoneAfterSeconds = 0.8, GoneForSeconds = 4;
    private const double Sinking = 0.1;                 // face heights; more than a standing head moves

    private readonly record struct Head(double Seconds, double Y, double Height, double Width);

    private readonly Queue<Head> _recent = new();
    private double _standing, _size, _width, _y, _now, _lastDrop, _movedSince, _lastSeen = double.NegativeInfinity;
    private Head _low = new(0, double.NegativeInfinity, 0, 0), _top; // the lowest one, and the highest one since then
    private int _moved, _who;

    public int Count { get; private set; }
    public SquatPhase Phase { get; private set; } = SquatPhase.Calibrating;

    /// <summary>How far down the head is now, in face heights (0 = standing). For drawing.</summary>
    public double Drop { get; private set; }

    /// <summary>Where the centre of the head has to get to, in pixels from the top. For drawing.</summary>
    public double? LineY => Phase == SquatPhase.Calibrating ? null : _standing + DownAt * _size;

    /// <summary>No face for a while: time to tell the person.</summary>
    public bool IsLost => _now - _lastSeen > LostAfterSeconds;

    /// <summary>Someone stands still, but the top of the head is outside of the picture.</summary>
    public bool StandsCutOff { get; private set; }

    /// <summary>
    /// How often the head went down, was gone, and came back: probably squats that ended below the picture. Since the last one
    /// that counted, and since the person or the screen has moved.
    /// </summary>
    public int Missed { get; private set; }

    /// <summary>Raised on the way up, once per squat.</summary>
    public event Action? Counted;

    /// <summary>Height of the face while standing, in pixels.</summary>
    public double? StandingFace => Phase == SquatPhase.Calibrating ? null : _size;

    /// <summary>From the head of the standing person to the bottom of the picture, in face heights.</summary>
    public double? RoomBelow(double frameHeight) => Phase == SquatPhase.Calibrating ? null : (frameHeight - _standing) / _size;

    /// <summary>The face touches the top edge: part of the head is outside of the picture.</summary>
    public static bool IsCutOff(double centerY, double faceHeight) => centerY < (0.5 + RoomAbove) * faceHeight;

    public void Add(HeadFrame frame)
    {
        _now = frame.Seconds;
        if (frame.CenterY is not { } y || frame.FaceHeight <= 0) return;
        var head = new Head(_now, y, frame.FaceHeight, frame.FaceWidth ?? frame.FaceHeight);
        double gone = frame.Seconds - _lastSeen, frames = Math.Clamp(gone * 15, 0, 15);
        if (Phase == SquatPhase.Standing && gone is > GoneAfterSeconds and < GoneForSeconds && Math.Max(_lastDrop, (y - _standing) / _size) > Sinking) Missed++;
        _lastSeen = frame.Seconds;
        if (frame.Who != _who)
        {
            Recalibrate();
            _recent.Clear();
            (_who, _low) = (frame.Who, head);
        }

        _recent.Enqueue(head);
        // As short as possible, but never shorter than it takes to tell that someone stands still.
        while (_recent.Count > StillFrames && _now - _recent.ElementAt(1).Seconds >= (Phase == SquatPhase.Calibrating ? StillSeconds : RestSeconds)) _recent.Dequeue();
        if (y >= _low.Y || gone > GoneAfterSeconds || IsCutOff(y, head.Height)) _low = _top = head;
        else if (y <= _top.Y) _top = head;

        if (Phase == SquatPhase.Calibrating)
        {
            if (!StandsStill()) LookBetweenSquats(head);
            return;
        }

        _lastDrop = (y - _standing) / _size;
        _y += Share(Smoothing, frames) * (y - _y);
        Drop = (_y - _standing) / _size;

        // Closer, farther or higher than where we started (someone got up from the chair), or the head doesn't fit in the
        // picture yet: start over from there. During the squats a head at the top edge is no reason to stop.
        bool isFarther = head.Width < (Drop > 0.5 ? Farther : MinSize) * _width, isCloser = head.Height > (MaxSize + SizePerDrop * Math.Max(0, Drop)) * _size;
        if (isFarther || isCloser || (Phase == SquatPhase.Standing && (Drop < -0.5 || (Count == 0 && IsCutOff(y, head.Height)))))
        {
            if (_moved++ == 0) _movedSince = _now;
            if (_moved >= MovedFrames && _now - _movedSince > MovedSeconds) Recalibrate();
            return;
        }
        _moved = 0;
        if (Drop > 0.5 && Drop < DownAt && Rests(RestSeconds) is { } rest && rest.Width < _width / SameSize)
        {
            Recalibrate();
            return;
        }

        if (Phase == SquatPhase.Standing)
        {
            if (Math.Abs(Drop) < 0.5)
            {
                _standing += Share(_y < _standing ? FollowUp : Follow, frames) * (_y - _standing);
                _size += Share(Follow, frames) * (head.Height - _size);
                _width += Share(Follow, frames) * (head.Width - _width);
            }
            if (Drop > DownAt) Phase = SquatPhase.Down;
        }
        else if (Drop < UpAt)
        {
            Phase = SquatPhase.Standing;
            Missed = 0;
            Count++;
            Counted?.Invoke();
        }
    }

    /// <summary>Where the head has been for so long, or null if it moved.</summary>
    private Head? Rests(double seconds)
    {
        if (_recent.Count < StillFrames || _now - _recent.Peek().Seconds < seconds) return null;
        double height = Median(_recent.Select(r => r.Height));
        double spread = (_recent.Max(r => r.Y) - _recent.Min(r => r.Y)) / height;
        double growth = (_recent.Max(r => r.Height) - _recent.Min(r => r.Height)) / height;
        return spread > StillSpread || growth > 0.2 ? null : new Head(_now, Median(_recent.Select(r => r.Y)), height, Median(_recent.Select(r => r.Width)));
    }

    private bool StandsStill()
    {
        StandsCutOff = false;
        if (Rests(StillSeconds) is not { } head || (StandsCutOff = IsCutOff(_recent.Min(r => r.Y), head.Height))) return false;
        StandAt(head);
        return true;
    }

    /// <summary>
    /// Whoever starts right away never stands still. But the top between two squats is standing too. If the face gets smaller on
    /// the way down it was no squat: someone got up and walks away from the camera.
    /// </summary>
    private void LookBetweenSquats(Head head)
    {
        if (head.Y - _top.Y <= DownAt * _top.Height) return;
        if (_low.Y - _top.Y > DownAt * _top.Height && Math.Min(_low.Width, head.Width) > SameSize * _top.Width)
        {
            StandAt(_top);
            (Phase, _y, Drop) = (SquatPhase.Down, head.Y, (head.Y - _standing) / _size);
        }
        _low = _top = head;
    }

    private void StandAt(Head head)
    {
        _standing = _y = head.Y;
        (_size, _width) = (head.Height, head.Width);
        _low = _top = head;
        _moved = 0;
        Drop = _lastDrop = 0;
        Phase = SquatPhase.Standing;
    }

    /// <summary>What was seen last still counts: whoever already stands still at the new place doesn't have to wait again.</summary>
    private void Recalibrate()
    {
        Drop = 0;
        _moved = 0;
        Missed = 0;
        Phase = SquatPhase.Calibrating;
    }

    private static double Share(double perFrame, double frames) => 1 - Math.Pow(1 - perFrame, frames);

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return sorted[sorted.Length / 2];
    }
}
