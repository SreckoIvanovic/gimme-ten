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
    /// <summary>It took five minutes, nobody is there.</summary>
    TimedOut,
    /// <summary>The computer was locked or put to sleep, or the app is closing.</summary>
    Interrupted,
}

/// <summary>What to tell the person right now.</summary>
public enum BreakHint { None, StandUp, NoFace, StepBack, TiltUp, StandStill, Ready, Deeper, LastOne }

/// <summary>
/// One break from the moment the cover comes down. Knows nothing about windows or cameras: it gets the time, what the
/// camera sees and what the person does, and says what to show.
/// </summary>
public sealed class BreakSession
{
    public const double MaxSeconds = 300;
    /// <summary>A minute for ten squats.</summary>
    public const double CountdownSecondsPerSquat = 6;
    private const double SilentCamera = 10;     // no frames at all for this long: something is wrong with it
    private const double OfferAfterLost = 15;   // no face for this long: offer the countdown
    private const double OfferAfterFraming = 30; // or when there is no way to fit in the picture
    private const double DoneSeconds = 2.2;
    private const double HintSeconds = 0.5;     // a hint has to be true for this long, so they don't flicker
    private const double DeeperSeconds = 2.5;
    private const double BigFace = 0.21;        // of the picture's height: closer than that, stepping back helps most

    private readonly SquatCounter _counter = new();
    private double _now, _lastFrame, _lastFace, _countdownEnds, _doneAt, _deeperUntil = double.NegativeInfinity, _deepest;
    private BreakHint _candidate = BreakHint.StandUp;
    private double _candidateSince;
    private HeadSample _sample;
    private bool _everSeen;

    private readonly double _maxSeconds;

    public BreakSession(int squats, double maxSeconds = MaxSeconds) => (Target, _maxSeconds) = (Math.Max(1, squats), maxSeconds);

    public int Target { get; }
    public BreakPhase Phase { get; private set; } = BreakPhase.Starting;
    public BreakOutcome? Outcome { get; private set; }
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
    public double? LineY => _counter.LineY;

    /// <summary>The camera is needed (it goes off as soon as this is false).</summary>
    public bool NeedsCamera => Phase is BreakPhase.Starting or BreakPhase.Framing or BreakPhase.Counting;

    public event Action? BecameReady;
    public event Action<int>? Counted;
    /// <summary>The outcome is known. The cover may still show the last words.</summary>
    public event Action<BreakOutcome>? Finished;

    /// <param name="now">Seconds since the break started.</param>
    public void Tick(double now)
    {
        _now = now;
        if (Phase is BreakPhase.Over) return;
        if (Phase is BreakPhase.Done)
        {
            if (_now - _doneAt >= DoneSeconds) Phase = BreakPhase.Over;
            return;
        }
        if (_now >= _maxSeconds) { End(BreakOutcome.TimedOut); return; }
        if (Phase is BreakPhase.Countdown)
        {
            if (_now >= _countdownEnds) End(BreakOutcome.OnHonor);
            return;
        }
        if (_now - _lastFrame > SilentCamera) { CameraFailed(CameraProblem.Failed); return; }

        double lost = _now - _lastFace;
        OffersCountdown = Phase != BreakPhase.Starting && (lost > OfferAfterLost || (Phase == BreakPhase.Framing && _now > OfferAfterFraming));
        if (lost > 1.5) InPlace = false;
        ChooseHint(lost);
    }

    public void See(HeadSample sample)
    {
        if (!NeedsCamera) return;
        _sample = sample;
        _lastFrame = _now;
        if (Phase == BreakPhase.Starting) (Phase, _lastFace) = (BreakPhase.Framing, _now);
        if (sample.Face == null) return;
        _lastFace = _now;
        _everSeen = true;

        _counter.Add(sample.ToFrame());
        InPlace = _counter.Phase != SquatPhase.Calibrating && _counter.HasRoomBelow(sample.FrameHeight);
        if (Phase == BreakPhase.Framing && InPlace)
        {
            Phase = BreakPhase.Counting;
            BecameReady?.Invoke();
        }
        if (Phase != BreakPhase.Counting) return;

        WatchDepth();
        if (_counter.Count > Count)
        {
            Count = _counter.Count;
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
        bool finished = outcome is BreakOutcome.Completed or BreakOutcome.OnHonor;
        if (finished) Count = Target;
        (Phase, _doneAt) = (finished ? BreakPhase.Done : BreakPhase.Over, _now);
        Finished?.Invoke(outcome);
    }

    // ---- hints ---------------------------------------------------------------------------------------------------

    /// <summary>Someone who turns around too early should hear why it didn't count.</summary>
    private void WatchDepth()
    {
        if (_counter.Phase != SquatPhase.Standing) { _deepest = 0; return; }
        _deepest = Math.Max(_deepest, Depth);
        if (Depth > 0.25) return;
        if (_deepest is > 0.6 and < 1) _deeperUntil = _now + DeeperSeconds;
        _deepest = 0;
    }

    private void ChooseHint(double lost)
    {
        var hint = Wanted(lost);
        if (hint != _candidate) (_candidate, _candidateSince) = (hint, _now);
        double needs = hint switch
        {
            BreakHint.Ready or BreakHint.LastOne => 0, // good news at once
            BreakHint.StandStill => 3 * HintSeconds,   // normally the counter needs less than a second
            _ => HintSeconds,
        };
        if (_now - _candidateSince >= needs) Hint = hint;
    }

    private BreakHint Wanted(double lost)
    {
        if (Phase == BreakPhase.Starting) return BreakHint.StandUp;
        if (lost > (Phase == BreakPhase.Framing ? OfferAfterLost : 3)) return BreakHint.NoFace;
        if (!_everSeen || (Phase == BreakPhase.Framing && lost > 1.5)) return BreakHint.StandUp;

        if (_counter.Phase == SquatPhase.Calibrating)
            return Phase == BreakPhase.Framing && TooClose ? BreakHint.StandUp : BreakHint.StandStill;
        if (!_counter.HasRoomBelow(_sample.FrameHeight)) return TooClose ? BreakHint.StepBack : BreakHint.TiltUp;
        if (_now < _deeperUntil) return BreakHint.Deeper;
        if (Count == 0) return BreakHint.Ready;
        return Count == Target - 1 ? BreakHint.LastOne : BreakHint.None;
    }

    private bool TooClose => _sample.Face is { } f && f.Height > BigFace * _sample.FrameHeight;
}
