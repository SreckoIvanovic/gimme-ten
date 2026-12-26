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
    private double _deepest, _bigger, _room, _started, _now, _seen, _light;
    private int _count, _missed, _pictures, _faces, _lit;
    private bool _told, _comesUp;

    public SquatNotes(SquatCounter counter) => _counter = counter;

    /// <param name="sample">What the counter has just been given.</param>
    /// <returns>What there is to say about it, or null.</returns>
    public string? See(HeadSample sample)
    {
        _now = sample.Seconds;
        if (_pictures++ == 0) _started = _now;
        if (sample.Light is { } light) (_light, _lit) = (_light + light, _lit + 1);
        if (sample.Face is not { } face) return null;
        double gone = _now - _seen;
        (_seen, _room) = (_now, _counter.RoomBelow(sample.FrameHeight) ?? _room);
        _faces++;

        string? note = null;
        if (_counter.Count > _count)
        {
            if (!_told) note = "a squat, but there is too little room for them: " + Measures;
            (_count, _told, _comesUp, _deepest) = (_counter.Count, false, true, 0);
        }
        else if (_counter.Phase == SquatPhase.Calibrating)
        {
            if (_phase != SquatPhase.Calibrating) note = "moved, so it starts over";
            _deepest = 0;
        }
        else if (_phase == SquatPhase.Calibrating) note = FormattableString.Invariant($"stands still, the face is {_counter.StandingFace:0} pixels high, room for {_room:0.0}");
        else if (_counter.Missed > _missed) note = FormattableString.Invariant($"out of sight for {gone:0.0} s, room for {_room:0.0}");
        else if (_counter.Drop < Stands)
        {
            if (_deepest > Moves) note = "not a squat: " + Measures;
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
        return Measures;
    }

    /// <summary>How well the person was seen, or null when there were no pictures.</summary>
    public string? Summary => _pictures == 0 ? null
        : FormattableString.Invariant($"a face in {100.0 * _faces / _pictures:0}% of {_pictures} pictures, {_pictures / Math.Max(1, _now - _started):0} of them a second")
        + (_lit == 0 ? "" : FormattableString.Invariant($", {_light / _lit:0} of 255 bright"));

    private string Measures => FormattableString.Invariant($"{_deepest:0.0} deep, the face {_bigger:0.0} times as big, room for {_room:0.0}");
}
