namespace GimmeTen;

/// <summary>
/// Which of the faces in the picture belongs to the one who does the squats. There may be others: someone on the sofa, someone who
/// walks by, a portrait on the wall.
/// </summary>
internal sealed class FacePicker
{
    // Seconds without a face, until it is forgotten. Longer in the middle of squats.
    private const double GoneAfter = 1, GoneAfterWhileMoving = 2;
    // Down or up by a face height is half a squat. Whoever does that stays the one for a while.
    private const double HalfASquat = 1, MovingFor = 6;
    // Of the picture's width. Whoever is that close still sits at the computer, or bends down to it.
    private const double TooCloseForSquats = 0.15;
    // Someone else has to be this much bigger, for this many seconds.
    private const double Closer = 1.25, CloserFor = 1;
    // How much one and the same face can differ from one time to the next: sideways in face widths, and in size. Up and down it can be
    // anywhere.
    private const double Sideways = 1.5, Smallest = 0.55, Largest = 1.8;

    private readonly List<Somebody> _all = [];
    private Somebody? _one;
    private FaceBox _last;
    private double? _closerSince;

    /// <summary>Changes when somebody else is followed than before.</summary>
    public int Who { get; private set; }

    /// <summary>Where the followed face was last, or null when it has been gone for too long.</summary>
    public FaceBox? Followed(double now) => _one is { } one && !one.IsGone(now) ? one.Face : null;

    /// <param name="faces">All faces in one picture.</param>
    /// <param name="now">When it was taken, in seconds.</param>
    /// <param name="pictureWidth">In the same pixels as the faces.</param>
    public FaceBox? Pick(IReadOnlyList<FaceBox> faces, double now, double pictureWidth)
    {
        _all.RemoveAll(s => s.IsGone(now));
        if (faces.Count == 0) return null;

        // Whose faces are these? The followed one comes first.
        var left = faces.ToList();
        foreach (var somebody in _all.OrderBy(s => s == _one ? 0 : 1).ToArray())
            if (left.Where(f => CanBe(f, somebody.Face)).OrderBy(f => Difference(f, somebody.Face)).Cast<FaceBox?>().FirstOrDefault() is { } face)
            {
                somebody.See(face, now, pictureWidth);
                left.Remove(face);
            }
        _all.AddRange(left.Select(f => new Somebody(f, now)));

        var here = _all.Where(s => s.SeenAt == now).ToArray();
        var closest = here.MaxBy(s => s.Face.Width)!;
        if (_one == null || !_all.Contains(_one)) return Follow(closest);
        if (_one.SeenAt != now) return null; // only others: better nobody than the wrong one

        // A portrait on the wall can be as large as the person. But it does no squats.
        if (here.MaxBy(s => s.Halves(now))! is var mover && mover.Halves(now) >= _one.Halves(now) + 2) return Follow(mover);

        // Someone turns around to step back from the computer, and for a moment only the one on the sofa has a face. So whoever is
        // closer gets to be the one again. But not once there were squats, when someone may just be walking by.
        if (closest.Face.Width <= Closer * _one.Face.Width || _one.HasSquatted) _closerSince = null;
        else if (now - (_closerSince ??= now) >= CloserFor) return Follow(closest);
        return Follow(_one);
    }

    private FaceBox Follow(Somebody one)
    {
        if (one != _one)
        {
            // Whoever comes back to about the same place is no one else.
            if (_one != null && (_all.Contains(_one) || !CanBe(one.Face, _last))) Who++;
            (_one, _closerSince) = (one, null);
        }
        return _last = one.Face;
    }

    private static bool CanBe(FaceBox face, FaceBox last) =>
        Math.Abs(face.CenterX - last.CenterX) <= Sideways * Math.Max(face.Width, last.Width) &&
        face.Width >= Smallest * last.Width && face.Width <= Largest * last.Width;

    // By place and by size, both in face widths.
    private static double Difference(FaceBox face, FaceBox last) =>
        Math.Sqrt(Math.Pow(face.CenterX - last.CenterX, 2) + Math.Pow(face.CenterY - last.CenterY, 2)) / last.Width +
        3 * Math.Abs(Math.Log(face.Width / last.Width));

    /// <summary>A person or a portrait, from one picture to the next.</summary>
    private sealed class Somebody(FaceBox face, double now)
    {
        private readonly Queue<double> _halves = new();
        private double _turn = face.CenterY; // the highest point on the way up, or the lowest on the way down
        private bool _goesDown;

        public FaceBox Face { get; private set; } = face;
        public double SeenAt { get; private set; } = now;
        public bool HasSquatted { get; private set; }

        /// <summary>How many half squats there were in the last seconds.</summary>
        public int Halves(double now) => _halves.Count(at => now - at < MovingFor);

        public bool IsGone(double now) => now - SeenAt > (Halves(now) > 0 ? GoneAfterWhileMoving : GoneAfter);

        public void See(FaceBox face, double now, double pictureWidth)
        {
            (Face, SeenAt) = (face, now);
            if (_goesDown ? face.CenterY > _turn : face.CenterY < _turn) _turn = face.CenterY;
            if (Math.Abs(face.CenterY - _turn) <= HalfASquat * face.Height) return;
            (_turn, _goesDown) = (face.CenterY, !_goesDown);
            if (face.Width >= TooCloseForSquats * pictureWidth) return;
            _halves.Enqueue(now);
            HasSquatted |= Halves(now) > 1;
        }
    }
}
