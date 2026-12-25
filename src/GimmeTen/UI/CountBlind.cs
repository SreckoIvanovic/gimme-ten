namespace GimmeTen.UI;

/// <summary>What covers a screen during a break: the blind, and the number of squats as the light behind it.</summary>
internal sealed class CountBlind : Blind
{
    private const double Closes = 0.45, Opens = 0.6;    // seconds
    private const double Open = 0.42;                   // slots without the number, so that it can still be read
    private const double Waiting = 0.3, Standing = 0.88; // the number; low enough and finished are 1

    private readonly BreakSession _session;
    private readonly LightNumber _number = new();
    private double _open, _frame;

    /// <param name="alone">There is nothing else on this screen, so the number is in the middle.</param>
    public CountBlind(BreakSession session, bool alone)
    {
        _session = session;
        Plan = (width, height) =>
        {
            var layout = BlindLayout.For(width, height);
            Layout = alone ? layout.Alone : layout;
            return layout.Grid;
        };
        session.Counted += _ => { if (Motion.On) _number.Jump(); };
    }

    public BlindLayout? Layout { get; private set; }

    /// <summary>The blind has reached the bottom. Until then it hangs, and light comes through all of its slots.</summary>
    public bool IsDown { get; set; } = true;

    /// <summary>The person is in the right place and can start: light all around the picture.</summary>
    public bool FramesPicture { get; set; }

    /// <summary>Starts with all slots open, because it is about to slide down.</summary>
    public void Hang() => (_open, IsDown) = (1, false);

    /// <summary>Brings the light up to date, once per frame.</summary>
    public void Refresh(double dt)
    {
        if (Grid is not { } grid || Layout is not { } layout) return;
        bool finished = _session.IsFinished;
        var (number, depth) = _session.Shown;
        _number.Number = number;
        _number.Depth = depth;
        if (finished || depth >= 1) _number.Light = 1;
        else if (_session.Phase is BreakPhase.Starting or BreakPhase.Framing) _number.Light = Waiting;
        else if (_session.Phase != BreakPhase.Over) _number.Light = Standing; // skipped: it goes up as it is
        _number.Step(dt);

        bool open = finished || !IsDown;
        if (!Motion.On) (_open, _frame) = (open ? 1 : 0, FramesPicture ? 1 : 0);
        else
        {
            _open = Math.Clamp(_open + (open ? dt / Opens : -dt / Closes), 0, 1);
            _frame += ((FramesPicture ? 1 : 0) - _frame) * (1 - Math.Exp(-dt * 10));
        }

        Light.Clear();
        _number.Draw(Light, grid, layout.NumberMiddle, layout.NumberHigh, layout.NumberWide);
        if (_frame > 0.01) Light.Surround(layout.Picture, _frame);
        Light.Open(_open, Open);
        Shine();
        Say($"{number} of {_session.Target}");
    }
}
