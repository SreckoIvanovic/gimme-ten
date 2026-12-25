namespace GimmeTen;

/// <summary>Esc has to be held for a while, so nobody leaves a break by accident. Letting go drains it again, quickly.</summary>
internal sealed class HoldToSkip
{
    public const double Seconds = 3;
    private const double DrainSpeed = 4;

    /// <summary>0 to 1, for the row of slots that lights up.</summary>
    public double Progress { get; private set; }

    /// <summary>True once, when it has been held long enough.</summary>
    public bool Update(bool held, double dt)
    {
        if (Progress >= 1) return false;
        Progress = Math.Clamp(Progress + (held ? dt : -dt * DrainSpeed) / Seconds, 0, 1);
        if (Progress > 1 - 1e-9) Progress = 1;
        return Progress >= 1;
    }
}
