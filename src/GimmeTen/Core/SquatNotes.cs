namespace GimmeTen;

/// <summary>
/// Puts into words how the squats went, for the log: when one wasn't counted, it should still be possible to tell why on the
/// next day. How deep the head went and how much room there was below it are in face heights, as everywhere. And how much bigger
/// the face got: people lean forward in a squat, but someone who only leans in doesn't do one.
/// </summary>
public sealed class SquatNotes
{
    private const double Stands = 0.35, Moves = 0.6; // up to the first the person stands, and from the second on it was more than a nod

    private readonly SquatCounter _counter;
    private SquatPhase _phase = SquatPhase.Calibrating;
    private double _deepest, _bigger, _height, _started, _now, _seen, _light;
    private int _count, _missed, _pictures, _faces, _lit;
    private bool _told, _comesUp;

    public SquatNotes(SquatCounter counter) => _counter = counter;

    /// <param name="sample">What the counter has just been given.</param>
    /// <returns>What there is to say about it, or null.</returns>
    public string? See(HeadSample sample)
    {
        (_now, _height) = (sample.Seconds, sample.FrameHeight);
        if (_pictures++ == 0) _started = _now;
        if (sample.Light is { } light) (_light, _lit) = (_light + light, _lit + 1);
        if (sample.Face is not { } face) return null;
        double gone = _now - _seen;
        _seen = _now;
        _faces++;

        string? note = null;
        bool isKnown = _phase == SquatPhase.Calibrating && _counter.Phase != SquatPhase.Calibrating;
        if (_counter.Count > _count)
        {
            if (!_told) note = "a squat, but there is too little room for them: " + Say(_counter.Last);
            else if (isKnown) note = Place("started at once");
            (_count, _told, _comesUp, _deepest) = (_counter.Count, false, _counter.Phase == SquatPhase.Standing, 0);
        }
        else if (_counter.Phase == SquatPhase.Calibrating)
        {
            if (_phase != SquatPhase.Calibrating) note = "moved, so it starts over";
            _deepest = 0;
        }
        else if (isKnown) note = Place(_counter.Phase == SquatPhase.Down ? "started at once" : "stands still");
        else if (_counter.Missed > _missed) note = FormattableString.Invariant($"out of sight for {gone:0.0} s, room for {Room:0.0}");
        else if (_counter.Drop < Stands)
        {
            if (_deepest > Moves) note = "not a squat: " + Say((_deepest, _bigger));
            (_deepest, _comesUp) = (0, false);
        }
        if (!_comesUp && _counter.StandingFace is { } standing && _counter.Drop > _deepest) (_deepest, _bigger) = (_counter.Drop, face.Height / standing);
        (_phase, _missed) = (_counter.Phase, _counter.Missed);
        return note;
    }

    /// <summary>For the squat that is just being counted.</summary>
    public string Counted()
    {
        _told = true;
        return Say(_counter.Last);
    }

    /// <summary>How well the person was seen, or null when there were no pictures.</summary>
    public string? Summary => _pictures == 0 ? null
        : FormattableString.Invariant($"a face in {100.0 * _faces / _pictures:0}% of {_pictures} pictures, {_pictures / Math.Max(1, _now - _started):0} of them a second")
        + (_lit == 0 ? "" : FormattableString.Invariant($", {_light / _lit:0} of 255 bright"));

    private double Room => _counter.RoomBelow(_height) ?? 0;

    private string Place(string how) => FormattableString.Invariant($"{how}, the face is {_counter.StandingFace:0} pixels high, room for {Room:0.0}");

    private string Say((double Deep, double Bigger) squat) =>
        FormattableString.Invariant($"{squat.Deep:0.0} deep, the face {squat.Bigger:0.0} times as big, room for {Room:0.0}");
}
