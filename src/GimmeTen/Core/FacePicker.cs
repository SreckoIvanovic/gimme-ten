namespace GimmeTen;

/// <summary>
/// Which of the faces in the picture belongs to the one who does the squats. There may be others: someone on the sofa, someone who
/// walks by, a portrait on the wall.
/// </summary>
internal sealed class FacePicker
{
    // Seconds without the face, until somebody else can be the one. Longer in the middle of squats.
    private const double GoneAfter = 1, GoneAfterWhileMoving = 2;
    // Up or down by a face height within two seconds are squats. Whoever does them stays the one for a while.
    private const double Moved = 1, MovedWithin = 2, MovingFor = 6;
    // Of the picture's width. Whoever is that close still sits at the computer, or bends down to it.
    private const double TooCloseForSquats = 0.15;
    // Someone else has to be this much bigger, for this many seconds.
    private const double Closer = 1.25, CloserFor = 1;
    // How much one and the same face can differ from one time to the next: sideways in face widths, and in size. Up and down it can be
    // anywhere.
    private const double Sideways = 1.5, Smallest = 0.55, Largest = 1.8;

    private readonly Queue<(double At, double Y)> _path = new();
    private FaceBox? _face;
    private double _seenAt, _movingUntil = double.NegativeInfinity;
    private double? _closerSince;

    /// <summary>Where the followed face was last, or null when it has been gone for too long.</summary>
    public FaceBox? Followed(double now) => now - _seenAt <= (IsMoving(now) ? GoneAfterWhileMoving : GoneAfter) ? _face : null;

    /// <param name="faces">All faces in one picture.</param>
    /// <param name="now">When it was taken, in seconds.</param>
    /// <param name="pictureWidth">In the same pixels as the faces.</param>
    public FaceBox? Pick(IReadOnlyList<FaceBox> faces, double now, double pictureWidth)
    {
        if (faces.Count == 0) return null;
        var closest = faces.MaxBy(f => f.Width);
        if (Followed(now) is not { } last) return Follow(closest, now, pictureWidth, isNew: true);

        var same = faces.Where(f => CanBe(f, last)).OrderBy(f => Difference(f, last)).Cast<FaceBox?>().FirstOrDefault();
        if (same is not { } face) return null; // only others: better nobody than the wrong one

        // Someone turns around to step back from the computer, and for a moment only the one on the sofa has a face. So whoever is
        // closer gets to be the one again. Only not during the squats, when someone may just be walking by.
        if (closest.Width <= Closer * face.Width || IsMoving(now)) _closerSince = null;
        else if (now - (_closerSince ??= now) >= CloserFor) return Follow(closest, now, pictureWidth, isNew: true);
        return Follow(face, now, pictureWidth, isNew: false);
    }

    private bool IsMoving(double now) => now < _movingUntil;

    private FaceBox Follow(FaceBox face, double now, double pictureWidth, bool isNew)
    {
        if (isNew)
        {
            _path.Clear();
            (_movingUntil, _closerSince) = (double.NegativeInfinity, null);
        }
        (_face, _seenAt) = (face, now);
        _path.Enqueue((now, face.CenterY));
        while (_path.Peek().At < now - MovedWithin) _path.Dequeue();
        if (face.Width < TooCloseForSquats * pictureWidth && _path.Max(p => p.Y) - _path.Min(p => p.Y) > Moved * face.Height) _movingUntil = now + MovingFor;
        return face;
    }

    private static bool CanBe(FaceBox face, FaceBox last) =>
        Math.Abs(face.CenterX - last.CenterX) <= Sideways * Math.Max(face.Width, last.Width) &&
        face.Width >= Smallest * last.Width && face.Width <= Largest * last.Width;

    // By place and by size, both in face widths.
    private static double Difference(FaceBox face, FaceBox last) =>
        Math.Sqrt(Math.Pow(face.CenterX - last.CenterX, 2) + Math.Pow(face.CenterY - last.CenterY, 2)) / last.Width +
        3 * Math.Abs(Math.Log(face.Width / last.Width));
}
