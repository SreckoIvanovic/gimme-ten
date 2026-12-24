namespace GimmeTen;

/// <summary>One camera frame: when it was taken, and the centre and height of the face box in pixels (no face: null).</summary>
public readonly record struct HeadFrame(double Seconds, double? CenterY, double FaceHeight = 0);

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

    private const int StillFrames = 10;                 // about 0.7 s at 15 frames per second
    private const double StillSpread = 0.15;            // face heights
    // Shares of the way to go, per frame at 15 frames per second. Fewer or missed frames take bigger steps.
    private const double Smoothing = 0.6;
    private const double Follow = 0.03;                 // people drift a little between squats
    private const double FollowUp = 0.15;               // standing is as high as the head goes, so upwards it is followed sooner
    private const double MinSize = 0.7, MaxSize = 1.4;  // of the face while standing: leaning in is not a squat
    private const int MovedFrames = 5;
    private const double LostAfterSeconds = 1.5;

    private readonly Queue<(double Y, double Height)> _recent = new();
    private double _standing, _size, _y, _now, _lastSeen = double.NegativeInfinity;
    private int _moved;

    public int Count { get; private set; }
    public SquatPhase Phase { get; private set; } = SquatPhase.Calibrating;

    /// <summary>How far down the head is now, in face heights (0 = standing). For drawing.</summary>
    public double Drop { get; private set; }

    /// <summary>Where the centre of the head has to get to, in pixels from the top. For drawing.</summary>
    public double? LineY => Phase == SquatPhase.Calibrating ? null : _standing + DownAt * _size;

    /// <summary>No face for a while: time to tell the person.</summary>
    public bool IsLost => _now - _lastSeen > LostAfterSeconds;

    /// <summary>Raised on the way up, once per squat.</summary>
    public event Action? Counted;

    /// <summary>False when the head would leave the picture at the bottom: ask the person to step back or tilt the screen.</summary>
    public bool HasRoomBelow(double frameHeight) =>
        Phase == SquatPhase.Calibrating || (frameHeight - _standing) / _size > DownAt + 0.6;

    public void Add(HeadFrame frame)
    {
        _now = frame.Seconds;
        if (frame.CenterY is not { } y || frame.FaceHeight <= 0) return;
        double frames = Math.Clamp((frame.Seconds - _lastSeen) * 15, 0, 15);
        _lastSeen = frame.Seconds;

        if (Phase == SquatPhase.Calibrating)
        {
            _recent.Enqueue((y, frame.FaceHeight));
            if (_recent.Count > StillFrames) _recent.Dequeue();
            TryCalibrate();
            return;
        }

        _y += Share(Smoothing, frames) * (y - _y);
        Drop = (_y - _standing) / _size;
        double size = frame.FaceHeight / _size;

        if (Phase == SquatPhase.Standing)
        {
            // Closer, farther or higher than where we started (someone got up from the chair): start over from there.
            if (size is < MinSize or > MaxSize || Drop < -0.5)
            {
                if (++_moved >= MovedFrames) Recalibrate();
                return;
            }
            _moved = 0;
            if (Math.Abs(Drop) < 0.5)
            {
                _standing += Share(_y < _standing ? FollowUp : Follow, frames) * (_y - _standing);
                _size += Share(Follow, frames) * (frame.FaceHeight - _size);
            }
            if (Drop > DownAt) Phase = SquatPhase.Down;
        }
        else if (Drop < UpAt)
        {
            Phase = SquatPhase.Standing;
            Count++;
            Counted?.Invoke();
        }
    }

    private void TryCalibrate()
    {
        if (_recent.Count < StillFrames) return;
        double height = Median(_recent.Select(r => r.Height));
        double spread = (_recent.Max(r => r.Y) - _recent.Min(r => r.Y)) / height;
        double growth = (_recent.Max(r => r.Height) - _recent.Min(r => r.Height)) / height;
        if (spread > StillSpread || growth > 0.2) return;

        _standing = _y = Median(_recent.Select(r => r.Y));
        _size = height;
        _moved = 0;
        Drop = 0;
        Phase = SquatPhase.Standing;
    }

    private void Recalibrate()
    {
        _recent.Clear();
        Drop = 0;
        Phase = SquatPhase.Calibrating;
    }

    private static double Share(double perFrame, double frames) => 1 - Math.Pow(1 - perFrame, frames);

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        return sorted[sorted.Length / 2];
    }
}
