namespace GimmeTen.Tests;

/// <summary>Plays a break: the clock runs 30 times a second and the camera sends what the person does.</summary>
internal sealed class Stage
{
    private const int Width = 1280, Height = 720;

    public readonly BreakSession Session;
    public readonly List<BreakHint> Hints = [];
    public readonly List<int> Counts = [];
    public readonly List<BreakOutcome> Outcomes = [];
    public double Now;
    public double? ReadyAt;
    /// <summary>How many hints there were when the first squat was counted.</summary>
    public int HintsBeforeFirst;
    /// <summary>What the camera sent last.</summary>
    public HeadSample Last = new(0, null, Width, Height);
    /// <summary>How bright the pictures are, if the camera says so.</summary>
    public double? Light;
    /// <summary>When somebody touched the mouse or the keyboard last. Without it, somebody does all the time.</summary>
    public double? Touched;

    public Stage(int squats = 10)
    {
        Session = new BreakSession(squats);
        Session.Counted += n => { Counts.Add(n); if (n == 1) HintsBeforeFirst = Hints.Count; };
        Session.Finished += Outcomes.Add;
        Session.BecameReady += () => ReadyAt = Now;
    }

    /// <summary>Time passes and the camera sends nothing.</summary>
    public Stage Wait(double seconds)
    {
        for (double end = Now + seconds; Now < end;) Step();
        return this;
    }

    public Stage Watch(IEnumerable<HeadFrame> frames)
    {
        double start = Now;
        foreach (var f in frames)
        {
            while (Now < start + f.Seconds) Step();
            double wide = f.FaceWidth ?? f.FaceHeight;
            Last = new HeadSample(Now, f.CenterY is { } y ? new FaceBox(640 - wide / 2, y - f.FaceHeight / 2, wide, f.FaceHeight) : null, Width, Height, Light);
            Session.See(Last);
        }
        return this;
    }

    public Stage Nobody(double seconds) => Watch(new Person { Missed = 1 }.Moves(seconds, _ => 0));

    private void Step()
    {
        Now += 1 / 30.0;
        Session.Tick(Now, Now - (Touched ?? Now));
        if (Hints.LastOrDefault((BreakHint)(-1)) != Session.Hint) Hints.Add(Session.Hint);
    }
}
