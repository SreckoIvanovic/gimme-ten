namespace GimmeTen;

/// <summary>The way of a cover: down until it stands on the bottom edge of the screen, and later up and out of sight.</summary>
/// <param name="height">Of the screen, in pixels.</param>
internal sealed class Slide(double height)
{
    private readonly Spring _y = new(-height) { Target = 0, Stiffness = 95, Damping = 16.5 };
    private bool _leaving;

    /// <summary>How far it is from its place, in pixels. 0 is down, minus the height is just out of sight.</summary>
    public double Y => Math.Min(0, _y.Value);

    /// <summary>It has landed. From then on it stands still, the spring doesn't get to swing.</summary>
    public bool IsDown { get; private set; }

    public bool IsUp => _leaving && _y.Value <= -height;

    public void GoUp()
    {
        _leaving = true;
        (_y.Target, _y.Stiffness, _y.Damping) = (-height * 1.02, 120, 24);
    }

    public void Step(double dt)
    {
        if (IsDown && !_leaving) return;
        _y.Step(dt);
        if (_leaving || _y.Value < -0.5) return;
        IsDown = true;
        _y.Snap();
    }
}
