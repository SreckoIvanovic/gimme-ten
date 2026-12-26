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
    // But people lean forward in a squat too. The face got 1.47 times as big from 1.5 m away (measured), and it's twice or more from
    // close to the camera. On the way down that looks like leaning towards the screen, so the lowest point decides: a squat goes
    // deeper for the same size. Bending down to the desk looks like a squat even there, but takes longer. So a face that rests has to
    // be smaller than one that moves.
    private const double LeansFrom = 0.7, CloserPerDrop = 0.8, CloserAtBottom = 1.5, CloserAtRest = 0.25;
    // Whoever steps back gets lower in the picture too, but loses at least 0.17 of the size for every face height. In a squat that is
    // less than 0.1, and only in front of a camera that looks down from a monitor. The width is what counts here: at the bottom the
    // chin can be below the picture.
    private const double FartherPerDrop = 0.13;
    private const double MovedSeconds = 0.24;
    private const int MovedFrames = 3;
    private const double RestSeconds = 1.2;             // nobody stops for that long on the way down or up
    private const double Halfway = 1.07;                // the size of a face in half a squat, at least
    private const double LostAfterSeconds = 1.5;
    // On the way down and up the face is blurred and not found for up to 0.65 s. Longer means that the bottom was not seen either.
    private const double GoneAfterSeconds = 0.8, GoneForSeconds = 4;
    private const double Sinking = 0.1;                 // face heights; more than a standing head moves
    // A squat that is over before it's clear where the person stands: how far back to look for it, how long a head stays at the bottom
    // at most, and what counts as the bottom or as the same height, in face heights. A chair is where it stays longer.
    private const double TrailSeconds = 8, StaysDown = 1.6, SameHeight = 0.4;

    private readonly record struct Head(double Seconds, double Y, double Height, double Width);

    private readonly Queue<Head> _recent = new(), _trail = new();
    private double _standing, _size, _width, _y, _now, _lastDrop, _movedSince, _lastSeen = double.NegativeInfinity;
    private Head _low = new(0, double.NegativeInfinity, 0, 0), _top; // the lowest one, and the highest one since then
    private Head _bottom;                               // the lowest one in this squat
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

    /// <summary>Of the last squat that counted: how deep it was, in face heights, and how many times as big the face got.</summary>
    public (double Deep, double Bigger) Last { get; private set; }

    /// <summary>Raised on the way up, once per squat. For one that was over before it was clear where the person stands, it is raised
    /// as soon as that is clear: when they stand still, or go down in the next one.</summary>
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
            _trail.Clear();
            (_who, _low) = (frame.Who, head);
        }

        if (gone > GoneAfterSeconds) _trail.Clear();
        _trail.Enqueue(head);
        while (_now - _trail.Peek().Seconds > TrailSeconds) _trail.Dequeue();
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
        bool isFarther = head.Width < (Drop > 0.5 ? 1 - FartherPerDrop * Drop : MinSize) * _width;
        bool isCloser = head.Height > (MaxSize + CloserPerDrop * Math.Max(0, Drop - LeansFrom)) * _size;
        if (isFarther || isCloser || (Phase == SquatPhase.Standing && (Drop < -0.5 || (Count == 0 && IsCutOff(y, head.Height)))))
        {
            if (_moved++ == 0) _movedSince = _now;
            if (_moved >= MovedFrames && _now - _movedSince > MovedSeconds) Recalibrate();
            return;
        }
        _moved = 0;

        // Wherever the head rests, that's where the person stands now, or bends down to something.
        if (Rests(RestSeconds) is { } rest)
        {
            if (Phase == SquatPhase.Standing && Drop < 0.5) { StandAt(rest); return; }
            bool standsLower = Drop < DownAt && rest.Width < Halfway * _width, isAtTheDesk = rest.Height > (MaxSize + CloserAtRest * Drop) * _size;
            if (Drop > 0.5 && (standsLower || isAtTheDesk)) { Recalibrate(); return; }
        }

        if (Phase == SquatPhase.Standing)
        {
            if (Math.Abs(Drop) < 0.5)
            {
                _standing += Share(_y < _standing ? FollowUp : Follow, frames) * (_y - _standing);
                _size += Share(Follow, frames) * (head.Height - _size);
                _width += Share(Follow, frames) * (head.Width - _width);
            }
            if (Drop > DownAt) (Phase, _bottom) = (SquatPhase.Down, head);
        }
        else if (Drop < UpAt)
        {
            Phase = SquatPhase.Standing;
            CountOne(_bottom);
        }
        else if (y > _bottom.Y) _bottom = head;
    }

    private void CountOne(Head bottom)
    {
        _trail.Clear(); // so that nothing finds this one again
        double deep = (bottom.Y - _standing) / _size, bigger = bottom.Height / _size;
        if (bigger > MaxSize + CloserAtBottom * (deep - DownAt)) return; // leaned towards the screen
        Last = (deep, bigger);
        Missed = 0;
        Count++;
        Counted?.Invoke();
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
        Head? first = BottomBefore(head);
        StandAt(head);
        if (first is { } bottom) CountOne(bottom);
        return true;
    }

    /// <summary>
    /// Whoever starts right away never stands still. But the top between two squats is standing too. If the face gets much smaller
    /// on the way down it was no squat: someone got up and walks away from the camera.
    /// </summary>
    private void LookBetweenSquats(Head head)
    {
        if (head.Y - _top.Y <= DownAt * _top.Height) return;
        if (IsDeep(_low, _top) && IsDeep(head, _top))
        {
            Head? first = BottomBefore(_top);
            StandAt(_top);
            (Phase, _bottom, _y, Drop) = (SquatPhase.Down, head, head.Y, (head.Y - _standing) / _size);
            if (first is { } bottom) CountOne(bottom);
        }
        _low = _top = head;
    }

    private bool IsDeep(Head low, Head standing) =>
        (low.Y - standing.Y) / standing.Height is var drop && drop > DownAt && low.Width > (1 - FartherPerDrop * drop) * standing.Width;

    /// <summary>
    /// The lowest point of a squat that is just over, looking back from where the person stands now. Null when there was none.
    /// Someone who gets up from a chair comes up just as far, but didn't come down before, or has stayed there. And someone who was
    /// at the computer to tilt the screen comes up in another place, closer to the camera, and steps back from there.
    /// </summary>
    private Head? BottomBefore(Head standing)
    {
        var way = _trail.Where(h => h.Seconds <= standing.Seconds).Reverse().ToArray();
        int low = 0, high = 0;
        while (high < way.Length && way[low].Y - way[high].Y < standing.Height)
        {
            if (standing.Y - way[high].Y > SameHeight * standing.Height || IsCutOff(way[high].Y, way[high].Height)) return null;
            if (way[high].Y > way[low].Y) low = high;
            high++;
        }
        if (high == way.Length || !IsDeep(way[low], standing)) return null;
        var bottom = way.Take(high).Where(h => way[low].Y - h.Y < SameHeight * standing.Height).ToArray();
        return bottom[0].Seconds - bottom[^1].Seconds < StaysDown ? way[low] : null;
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
