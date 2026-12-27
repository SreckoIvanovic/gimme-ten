using GimmeTen.Camera;

namespace GimmeTen;

public enum BreakPhase
{
    /// <summary>The cover is down, the camera is still starting.</summary>
    Starting,
    /// <summary>The person is finding a place where the camera sees all of a squat.</summary>
    Framing,
    Counting,
    /// <summary>No camera, or nobody it can see: a countdown, and squats on your honor.</summary>
    Countdown,
    /// <summary>The last words, for a moment.</summary>
    Done,
    Over,
}

public enum BreakOutcome
{
    /// <summary>All squats were seen.</summary>
    Completed,
    /// <summary>The countdown ran out.</summary>
    OnHonor,
    /// <summary>Esc.</summary>
    Skipped,
    /// <summary>Nobody is there, or it took five minutes.</summary>
    TimedOut,
    /// <summary>The computer was locked or put to sleep, its screen went dark, or the app is closing.</summary>
    Interrupted,
}

/// <summary>What to tell the person right now.</summary>
public enum BreakHint { None, StandUp, Dark, NoFace, StepBack, TiltUp, TiltDown, StandStill, Ready, Deeper, LookUp, LastOne }

/// <summary>
/// One break from the moment the cover comes down. Knows nothing about windows or cameras: it gets the time, what the
/// camera sees and what the person does, and says what to show.
/// </summary>
public sealed class BreakSession
{
    public const double MaxSeconds = 300;
    /// <summary>
    /// Nobody seen and nothing touched for this long: they left before the cover came down. The camera doesn't go on looking at
    /// an empty room. Whoever is there and can't be seen has long been told why, and has a button to press.
    /// </summary>
    public const double NobodySeconds = 90;
    /// <summary>A minute for ten squats: each time three seconds standing and three for the squat.</summary>
    public const double CountdownSecondsPerSquat = 6;
    private const double PaceStands = 3, PaceIsUpAgain = 5.4;
    private const double SilentCamera = 10;     // no frames at all for this long: something is wrong with it
    private const double OfferAfterLost = 15;   // no face for this long: offer the countdown
    private const double OfferAfterNothing = 30; // or when nothing gets counted, for whatever reason
    private const double DoneSeconds = 2.2;
    private const double HintSeconds = 0.5;     // a hint has to be true for this long, so they don't flicker
    private const double DeeperSeconds = 2.5;
    private const double OutOfSight = 0.3;      // a gap in which the head can have been somewhere else
    private const double LongestFrame = 1;      // seconds; after a longer one, the computer had no time for this app
    private const double Dark = 20, DarkSeconds = 2; // of 255. Many cameras begin with a few black pictures, so not at once

    private readonly SquatCounter _counter;
    private readonly Placement _placement = new();
    private double _real, _now, _lastFrame, _lastFace, _progress, _countdownEnds, _doneAt;
    private double _deeperUntil = double.NegativeInfinity, _deepest, _lastDepth;
    private bool _turnedUnseen;
    private BreakHint _candidate = BreakHint.StandUp;
    private double _candidateSince;
    private double? _darkSince;
    private BreakHint? _problem;
    private bool _everSeen;

    private readonly double _maxSeconds;

    public BreakSession(int squats, double maxSeconds = MaxSeconds, SquatCounter? counter = null) =>
        (Target, _maxSeconds, _counter) = (Math.Max(1, squats), maxSeconds, counter ?? new SquatCounter());

    public int Target { get; }
    public BreakPhase Phase { get; private set; } = BreakPhase.Starting;
    public BreakOutcome? Outcome { get; private set; }
    /// <summary>All squats are done, seen or on their honor.</summary>
    public bool IsFinished => Outcome is BreakOutcome.Completed or BreakOutcome.OnHonor;
    public BreakHint Hint { get; private set; } = BreakHint.StandUp;
    public CameraProblem? Problem { get; private set; }
    public int Count { get; private set; }

    /// <summary>The person has been without a usable picture for a while: show the button for the countdown.</summary>
    public bool OffersCountdown { get; private set; }

    /// <summary>The camera sees the face and a whole squat fits.</summary>
    public bool InPlace { get; private set; }

    public double CountdownLeft => Phase == BreakPhase.Countdown ? Math.Max(0, _countdownEnds - _now) : 0;

    /// <summary>How deep the person is, 0 = standing and 1 = low enough.</summary>
    public double Depth => _counter.Drop / _counter.DownAt;

    /// <summary>
    /// The number on the screen and how deep it is. It does what the person does. During the countdown it is the other way
    /// around: it squats by itself, and the person follows.
    /// </summary>
    public (int Number, double Depth) Shown
    {
        get
        {
            if (Phase != BreakPhase.Countdown) return (Count, NeedsCamera ? Depth : 0);
            double gone = (Target - Count) * CountdownSecondsPerSquat - CountdownLeft, into = gone % CountdownSecondsPerSquat;
            int number = Count + (int)(gone / CountdownSecondsPerSquat) + (into > PaceIsUpAgain ? 1 : 0);
            double down = Math.Max(0, into - PaceStands) / (CountdownSecondsPerSquat - PaceStands);
            return (Math.Min(number, Target), Moment.DepthOf(down));
        }
    }
    public double? LineY => _counter.LineY;

    /// <summary>The camera is needed (it goes off as soon as this is false).</summary>
    public bool NeedsCamera => Phase is BreakPhase.Starting or BreakPhase.Framing or BreakPhase.Counting;

    public event Action? BecameReady;
    public event Action<int>? Counted;
    /// <summary>The outcome is known. The cover may still show the last words.</summary>
    public event Action<BreakOutcome>? Finished;

    /// <param name="now">Seconds since the break started.</param>
    /// <param name="untouched">Seconds since somebody touched the mouse or the keyboard.</param>
    public void Tick(double now, double untouched = 0)
    {
        // While the computer was too busy for this app, nobody could see or do anything. That's not the fault of the camera.
        _now += Math.Min(now - _real, LongestFrame);
        _real = now;
        if (Phase is BreakPhase.Over) return;
        if (Phase is BreakPhase.Done)
        {
            if (_now - _doneAt >= DoneSeconds) Phase = BreakPhase.Over;
            return;
        }
        if (_real >= _maxSeconds) { End(BreakOutcome.TimedOut); return; }
        if (Phase is BreakPhase.Countdown)
        {
            if (_now >= _countdownEnds) End(BreakOutcome.OnHonor);
            return;
        }
        if (_now - _lastFrame > SilentCamera) { CameraFailed(CameraProblem.Failed); return; }

        double lost = _now - _lastFace;
        if (Math.Min(lost, untouched) >= NobodySeconds) { End(BreakOutcome.TimedOut); return; }
        OffersCountdown = Phase != BreakPhase.Starting && (lost > OfferAfterLost || _now - _progress > OfferAfterNothing);
        if (lost > 1.5) InPlace = false;
        ChooseHint(lost);
    }

    public void See(HeadSample sample)
    {
        if (!NeedsCamera) return;
        _lastFrame = _now;
        if (Phase == BreakPhase.Starting) (Phase, _lastFace) = (BreakPhase.Framing, _now);
        if (sample.Face == null && sample.Light < Dark) _darkSince ??= _now;
        else _darkSince = null;
        if (sample.Face is not { } face) return;
        double gone = _now - _lastFace;
        _lastFace = _now;
        _everSeen = true;

        int before = _counter.Count;
        _counter.Add(sample.ToFrame());
        bool squat = _counter.Count > before;
        _problem = _placement.See(_counter, sample, face, InPlace);
        InPlace = _problem == null;
        // Whoever starts without waiting to be told gets the squat too.
        if (Phase == BreakPhase.Framing && squat && _placement.CanCount) Phase = BreakPhase.Counting;
        if (Phase == BreakPhase.Framing && InPlace)
        {
            (Phase, _progress) = (BreakPhase.Counting, _now);
            BecameReady?.Invoke();
        }
        if (Phase != BreakPhase.Counting) return;

        WatchDepth(gone);
        if (squat)
        {
            Count++;
            _progress = _now;
            Counted?.Invoke(Count);
            if (Count >= Target) End(BreakOutcome.Completed);
        }
    }

    /// <summary>The camera didn't start or stopped: the rest is on the person's honor.</summary>
    public void CameraFailed(CameraProblem problem)
    {
        if (!NeedsCamera) return;
        Problem = problem;
        UseCountdown();
    }

    public void UseCountdown()
    {
        if (!NeedsCamera) return;
        Phase = BreakPhase.Countdown;
        InPlace = OffersCountdown = false;
        Hint = BreakHint.None;
        _countdownEnds = _now + (Target - Count) * CountdownSecondsPerSquat;
    }

    public void Skip() => End(BreakOutcome.Skipped);
    public void Interrupt() => End(BreakOutcome.Interrupted);

    private void End(BreakOutcome outcome)
    {
        if (Phase is BreakPhase.Done or BreakPhase.Over) return;
        Outcome = outcome;
        OffersCountdown = false;
        Hint = BreakHint.None;
        if (IsFinished) Count = Target;
        (Phase, _doneAt) = (IsFinished ? BreakPhase.Done : BreakPhase.Over, _now);
        Finished?.Invoke(outcome);
    }

    // ---- hints ---------------------------------------------------------------------------------------------------

    /// <summary>Someone who turns around too early should hear why it didn't count. But only when it was seen: after a gap nobody
    /// knows how deep that was.</summary>
    private void WatchDepth(double gone)
    {
        double last = _lastDepth;
        _lastDepth = Depth;
        if (_counter.Phase == SquatPhase.Standing)
        {
            if (gone > OutOfSight && last >= _deepest && Depth < last) _turnedUnseen = true;
            _deepest = Math.Max(_deepest, Depth);
            if (Depth > 0.25) return;
            if (!_turnedUnseen && _deepest is > 0.6 and < 1) _deeperUntil = _now + DeeperSeconds;
        }
        (_deepest, _turnedUnseen) = (0, false);
    }

    private void ChooseHint(double lost)
    {
        var hint = Wanted(lost);
        if (hint != _candidate) (_candidate, _candidateSince) = (hint, _now);
        double needs = hint switch
        {
            BreakHint.Ready or BreakHint.LastOne => 0, // good news at once
            BreakHint.None when _now - _progress < HintSeconds => 0, // a squat was counted, so it was fine as it was
            BreakHint.StandStill => 3 * HintSeconds,   // normally the counter needs less than a second
            _ => HintSeconds,
        };
        if (_now - _candidateSince >= needs) Hint = hint;
    }

    private BreakHint Wanted(double lost)
    {
        if (Phase == BreakPhase.Starting) return BreakHint.StandUp;
        if (_now - _darkSince > DarkSeconds) return BreakHint.Dark;
        if (lost > (Phase == BreakPhase.Framing ? OfferAfterLost : 3)) return BreakHint.NoFace;
        if (!_everSeen || (Phase == BreakPhase.Framing && lost > 1.5)) return BreakHint.StandUp;

        if (_problem is { } problem) return problem;
        if (_now < _deeperUntil) return BreakHint.Deeper;
        if (Count == 0) return BreakHint.Ready;
        return Count == Target - 1 ? BreakHint.LastOne : BreakHint.None;
    }
}
