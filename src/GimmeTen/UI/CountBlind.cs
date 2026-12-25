namespace GimmeTen.UI;

/// <summary>What covers a screen during a break: the blind, and the number of squats as the light behind it.</summary>
internal sealed class CountBlind : Blind, IScene
{
    private const double Closes = 0.45, Opens = 0.6;    // seconds
    private const double Standing = 0.88;               // the number; low enough and finished are 1

    // In a contrast theme the number has to stand out all the time: it is never dark, and no other slots open.
    private readonly double _waiting = Look.Contrast == null ? 0.3 : 0.6;  // the number until the person is in the right place
    private readonly double _others = Look.Contrast == null ? 0.42 : 0;    // slots without the number, so that it can still be read
    private readonly BreakSession _session;
    private readonly LightNumber _number = new();
    private double _open, _frame;
    private bool _hangs;

    /// <param name="alone">There is nothing else on this screen, so the number is in the middle.</param>
    public CountBlind(BreakSession session, bool alone)
    {
        _session = session;
        Plan = (width, height) =>
        {
            var layout = BlindLayout.For(width, height, Look.TextScale);
            Layout = alone ? layout.Alone : layout;
            return layout.Grid;
        };
        session.Counted += _ => { if (Motion.On) _number.Jump(); };
    }

    public BlindLayout? Layout { get; private set; }
    public Places? Places => Layout?.Places;

    public bool ShowsPicture { get; set; }
    public bool FramesPicture { get; set; }

    /// <summary>With all slots open, because it is about to slide down.</summary>
    public void Enter() => (_open, _hangs) = (1, true);

    /// <summary>It has reached the bottom. Until then light comes through all of its slots.</summary>
    public void Land() => _hangs = false;

    // The window takes care of everything else.
    bool IScene.MovesItself => false;
    bool IScene.IsGone => false;
    System.Windows.Vector IScene.Shift => default;
    double IScene.WordsShown => 1;
    void IScene.Leave() { }

    public void Refresh(double dt)
    {
        if (Grid is not { } grid || Layout is not { } layout) return;
        if (_session.Phase != BreakPhase.Over) // once it is over, it goes up as it is
        {
            var (number, depth) = _session.Shown;
            _number.Number = number;
            _number.Depth = depth;
            _number.Light = _session.IsFinished || depth >= 1 ? 1 : _session.Phase is BreakPhase.Starting or BreakPhase.Framing ? _waiting : Standing;
            Say($"{number} of {_session.Target}");
        }
        _number.Step(dt);

        bool open = _session.IsFinished || _hangs;
        if (!Motion.On) (_open, _frame) = (open ? 1 : 0, FramesPicture ? 1 : 0);
        else
        {
            _open = Math.Clamp(_open + (open ? dt / Opens : -dt / Closes), 0, 1);
            _frame += ((FramesPicture ? 1 : 0) - _frame) * (1 - Math.Exp(-dt * 10));
        }

        Light.Clear();
        _number.Draw(Light, grid, layout.NumberMiddle, layout.NumberHigh, layout.NumberWide);
        if (_frame > 0.01) Light.Surround(layout.Picture, _frame);
        Light.Open(_open, _others);
        Shine();
    }
}
