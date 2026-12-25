using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>
/// A scene that is drawn anew for every frame, out of a few flat shapes. It comes and goes by itself, and around it the rest of
/// the screen can be seen.
/// </summary>
internal abstract class SceneView : Drawn, IScene
{
    private readonly DrawingVisual _drawing = new();
    private readonly Func<Moment?> _ask;
    private readonly bool _alone;
    // Soft enough to hide that the camera is slower than the screen.
    private readonly Spring _low = new(0) { Stiffness = 420, Damping = 34 };
    private bool _leaving;
    private object? _drawn;  // what the last drawing was made of
    private double _still;   // seconds since that has changed

    /// <param name="ask">Null: nothing changes any more.</param>
    /// <param name="alone">There is nothing else on this screen.</param>
    protected SceneView(Func<Moment?> ask, bool alone)
    {
        (_ask, _alone) = (ask, alone);
        Moment = ask() ?? default;
        AddVisualChild(_drawing);
    }

    public SceneLayout? Layout { get; private set; }
    public Places? Places => Layout?.Places;
    public bool ShowsPicture { get; set; }
    public bool FramesPicture { get; set; }

    public bool MovesItself => true;
    public bool IsIn => Coming >= 1;
    public bool IsGone => Going >= 1;
    public virtual Vector Shift => default;
    public virtual double WordsShown => 1;

    /// <summary>The number that says how many are done: where its middle is and how high its digits are, in pixels. Null while it is hidden.</summary>
    internal (int Number, Point Middle, double High)? Figure { get; private set; }

    protected Moment Moment { get; private set; }

    /// <summary>How deep the person is, without jumps. 0 to a little more than 1.</summary>
    protected double Low => _low.Value;
    /// <summary>How much light there is around the picture, 0 to 1.</summary>
    protected double Framed { get; private set; }
    /// <summary>0 until the person is in the right place, then 1.</summary>
    protected double Awake { get; private set; }
    /// <summary>0 = there is nothing of it yet, 1 = it covers everything.</summary>
    protected double Coming { get; private set; } = 1;
    /// <summary>1 = there is nothing left of it.</summary>
    protected double Going { get; private set; }

    /// <summary>In seconds.</summary>
    protected virtual double ComesIn => 0.7;
    protected virtual double GoesIn => 0.8;

    protected virtual bool WordsBelow => false;

    public void Enter() => Coming = 0;
    public void Land() { }
    public void Leave() => _leaving = Motion.On; // otherwise the window just fades away

    public void Refresh(double dt)
    {
        if (Layout == null) return;
        dt = Math.Min(dt, 0.05); // a slow frame must not make it jump
        if (_ask() is { } moment) Moment = moment;
        Say($"{Moment.Done} of {Moment.Target}");

        _low.Target = Math.Clamp(Moment.Depth, 0, 1.15);
        _low.Step(dt);
        bool moves = Motion.On;
        double soon = moves ? 1 - Math.Exp(-dt * 10) : 1;
        Framed += ((FramesPicture ? 1 : 0) - Framed) * soon;
        Awake += ((Moment.Ready ? 1 : 0) - Awake) * soon;
        Coming = Math.Min(1, Coming + dt / ComesIn);
        if (_leaving) Going = Math.Min(1, Going + dt / GoesIn);
        Step(dt, moves);

        // Often the person just stands there, and then a slow computer has better things to do than to draw all of it again. Not at
        // once, because Windows gives fewer frames to those who don't use them, and the next movement would begin with a jerk.
        var now = (Moment with { Depth = 0 }, ShowsPicture, Math.Round(Low, 3), Math.Round(Framed, 2), Math.Round(Awake, 2), Coming, Going, Math.Round(Pose, 4));
        _still = now.Equals(_drawn) ? _still + dt : 0;
        _drawn = now;
        if (_still < 0.5) Draw();
    }

    /// <summary>Everything is where it belongs at once, for a picture of it.</summary>
    public void Settle()
    {
        if (Layout == null) return;
        if (_ask() is { } moment) Moment = moment;
        (_low.Target, Framed, Awake, Coming) = (Moment.Depth, FramesPicture ? 1 : 0, Moment.Ready ? 1 : 0, 1);
        _low.Snap();
        Step(0, moves: false);
        Draw();
    }

    /// <summary>Different whenever something has moved that only this scene knows about.</summary>
    protected virtual double Pose => 0;

    /// <summary>Moves on what moves by itself.</summary>
    /// <param name="moves">False: nothing should on this computer, so everything is where it belongs at once.</param>
    protected abstract void Step(double dt, bool moves);

    /// <summary>In pixels.</summary>
    protected abstract void Draw(DrawingContext d, SceneLayout layout);

    /// <summary>Everything has a new place.</summary>
    protected virtual void Placed(SceneLayout layout) { }

    protected override void Fit(int width, int height)
    {
        Layout = _alone ? SceneLayout.Alone(width, height) : SceneLayout.For(width, height, Look.TextScale, WordsBelow);
        _drawing.Transform = new ScaleTransform(1 / PixelsPerUnit, 1 / PixelsPerUnit);
        Placed(Layout);
        OnFitted();
        Draw();
    }

    private void Draw()
    {
        Figure = null;
        using var d = _drawing.RenderOpen();
        if (!IsGone) Draw(d, Layout!);
    }

    /// <summary>Draws the number that counts. There may be others that don't, on their way in or out.</summary>
    protected void Count(DrawingContext d, Rgb colour, int number, double x, double y, double high, double opacity = 1)
    {
        Figure = (number, new Point(x, y), high);
        d.Number(colour, number, x, y, high, opacity);
    }

    /// <summary>Around the picture. It lights up when the person can start.</summary>
    /// <param name="lit">Null: the light of this scene.</param>
    /// <param name="edge">On a bright wall the light needs something dark around it.</param>
    protected void Frame(DrawingContext d, Places places, Rgb unlit, Rgb? lit = null, Rgb? edge = null)
    {
        if (edge is { } dark) Around(14, dark);
        Around(9, Rgb.Mix(unlit, lit ?? Look.Theme.Sky.Day.High, Framed));

        void Around(double wide, Rgb colour)
        {
            wide = Math.Round(wide * places.Scale);
            var picture = places.Picture;
            d.Box(colour, picture.X - wide, picture.Y - wide, picture.Width + 2 * wide, picture.Height + 2 * wide, wide + 3 * places.Scale);
        }
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => _drawing;

    /// <summary>Slowly at first and at the end.</summary>
    protected static double Smooth(double part) => Math.Clamp(part, 0, 1) is var t ? t * t * (3 - 2 * t) : 0;
}
