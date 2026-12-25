namespace GimmeTen;

/// <summary>What a scene has to know about the break, once per frame.</summary>
/// <param name="Done">Squats so far.</param>
/// <param name="Depth">How deep the person is: 0 = standing, 1 = low enough.</param>
/// <param name="Ready">The person is in the right place. Until then nothing is expected of them.</param>
/// <param name="Finished">All of them are done.</param>
public readonly record struct Moment(int Done, int Target, double Depth, bool Ready, bool Finished)
{
    /// <summary>How deep a squat is that nobody does, but everybody can follow.</summary>
    /// <param name="part">0 = it begins, 1 = it is over.</param>
    public static double DepthOf(double part) => 1.15 * (1 - Math.Cos(2 * Math.PI * part)) / 2;

    /// <summary>Null when it is over: every scene leaves as it is then, whether all squats were done or not.</summary>
    public static Moment? Of(BreakSession session)
    {
        if (session.Phase == BreakPhase.Over) return null;
        var (number, depth) = session.Shown;
        return new(number, session.Target, depth, session.Phase is not (BreakPhase.Starting or BreakPhase.Framing), session.IsFinished);
    }
}
