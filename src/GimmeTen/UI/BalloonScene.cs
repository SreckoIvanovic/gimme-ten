using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>
/// A balloon and a pump. The handle goes down and up with the person, and every squat makes the balloon larger. It begins with a
/// balloon that covers the whole desktop, and it ends with one, until that bursts.
/// </summary>
internal sealed class BalloonScene(Func<Moment?> ask, bool alone) : SceneView(ask, alone)
{
    private static readonly Rgb Wall = 0xD6ECE7, Sunny = 0xE4F5F1, Floor = 0xA9D2C9, Shade = 0x94C2B8;
    private static readonly Rgb Rubber = 0xC92E22, Torn = 0xE2503F, Knot = 0xA3221A, Shine = 0xF08A7C, Digits = 0xFFF6EC;
    private static readonly Rgb Iron = 0x1D2B33, Steel = 0x8FA4AC, Brass = 0xF2B632;

    private const double Long = 1.08;    // it is a little higher than wide
    private const double Handle = 118;   // from the middle of the pump, in units
    private const double Filled = 0.45;  // the part of the way in after which the first balloon covers everything
    private const double Bang = 0.3;     // the part of the way out after which the last one does

    // Rubber gives way, and swings a little.
    private readonly Spring _air = new(0) { Stiffness = 110, Damping = 10 };
    private double _time, _tense;

    protected override double ComesIn => 1;
    protected override double GoesIn => 1.2;
    protected override double Pose => _air.Value + _time * 1000;

    private bool Bursts => Moment.Finished && Going > 0;
    private double There => Bursts ? 1 : Math.Min(Coming, 1 - Going);

    public override double WordsShown => Bursts ? 1 - Smooth(Going / (Bang * 0.5)) : Smooth((There - 0.75) / 0.25);

    protected override void Step(double dt, bool moves)
    {
        // Going down presses the air out of the pump. Getting up is what counts.
        _air.Target = Math.Min(1, (Moment.Done + 0.5 * Math.Min(1, Low)) / Moment.Target);
        if (moves) _air.Step(dt);
        else _air.Snap();
        if (!moves) return;
        _time += dt;
        if (Moment.Finished) _tense += dt;
    }

    protected override void Placed(SceneLayout layout) => _air.Value = _air.Target = (double)Moment.Done / Moment.Target;

    protected override void Draw(DrawingContext d, SceneLayout layout)
    {
        var (free, u) = (layout.Free, layout.Scale);
        // On upright screens the words at the bottom are right in front of the pump, so there is more floor.
        double floor = layout.Places is { } p ? p.Rail.Y - (layout.Upright ? Math.Round(70 * u) : 0) : layout.Height - Math.Round(78 * u);
        double most = Math.Min((free.Width / u - 2 * Handle - 30) / 2, ((floor - free.Y) / u - 60) / 2 / Long) * u;
        double left = free.X + Math.Max(0, (free.Width - 2 * Handle * u - 2 * most) / 2 - 6 * u), pump = left + Handle * u;
        double radius = most * (0.56 + 0.44 * _air.Value) * (0.75 + 0.25 * Awake) * (1 + 0.01 * Math.Sin(_time * 3));
        double x = pump + (Handle - 12) * u + most, y = floor - 34 * u - radius * Long;
        double all = Math.Sqrt(Math.Pow(Math.Max(x, layout.Width - x), 2) + Math.Pow(Math.Max(y, layout.Height - y), 2)) * 1.02;

        if (Bursts && Going >= Bang)
        {
            Pieces(d, layout, (Going - Bang) / (1 - Bang));
            return;
        }
        if (There < Filled)
        {
            double size = all * Math.Sin(There / Filled * Math.PI / 2);
            d.Dot(Rubber, x, y, size, size * Long);
            return;
        }

        d.Box(Wall, 0, 0, layout.Width, floor);
        Window(d, layout, floor);
        d.Box(Floor, 0, floor, layout.Width, layout.Height - floor);
        if (ShowsPicture && layout.Places is { } places) Frame(d, places, Iron, Brass, Iron);
        d.Dot(Shade, x, floor + 26 * u, radius * 0.8, 15 * u);
        d.Dot(Shade, pump, floor + 20 * u, 170 * u, 13 * u);
        Hose(d, new(pump + 116 * u, floor - 12 * u), new(x, floor - 8 * u), 40 * u, 15 * u);
        Pump(d, pump, floor, Math.Min(640, (floor - free.Y) / u * 0.93) * u, u);

        double grown = Bursts ? Math.Pow(Going / Bang, 3) : 1 - Smooth((There - Filled) / (1 - Filled));
        radius += (all - radius) * grown;
        y = Math.Max(y, floor - 34 * u - radius * Long) * (1 - grown) + y * grown;
        x += Math.Sin(_time * 70) * Math.Min(1, _tense / 2) * 3 * u;
        d.Shape(Knot, 1, new(x - 27 * u, floor - 4 * u), new(x + 27 * u, floor - 4 * u), new(x, floor - 62 * u));
        d.Dot(Rubber, x, y, radius, radius * Long);
        d.PushTransform(new RotateTransform(-35, x - 0.5 * radius, y - 0.76 * radius));
        d.Dot(Shine, x - 0.5 * radius, y - 0.76 * radius, 0.19 * radius, 0.08 * radius);
        d.Pop();
        double digits = Size(Moment.Done, Math.Min(radius, 1.6 * most));
        Count(d, Rgb.Mix(Rubber, Digits, 0.5 + 0.5 * Awake), Moment.Done, x, y, digits);
    }

    private static double Size(int number, double radius) => Math.Min(1.25 * radius, 1.52 * radius / Math.Sqrt(1 + Math.Pow(Flat.NumberShape(number).Bounds.Width, 2)));

    /// <summary>Light on the wall.</summary>
    private static void Window(DrawingContext d, SceneLayout layout, double floor)
    {
        var free = layout.Free;
        double wide = Math.Min(free.Width, 1.3 * (floor - free.Y)), high = floor - free.Y, x = free.MiddleX - 0.32 * wide;
        foreach (var (from, to) in new[] { (0.0, 0.3), (0.34, 0.64) })
            d.Shape(Sunny, 1, new(x + from * wide, free.Y), new(x + to * wide, free.Y), new(x + (to + 0.2) * wide, free.Y + high), new(x + (from + 0.2) * wide, free.Y + high));
    }

    private void Pump(DrawingContext d, double x, double floor, double high, double u)
    {
        double top = floor - 24 * u - 0.5 * high, hand = floor - high + 0.41 * high * Math.Min(1.1, Low);
        d.Box(Steel, x - 11 * u, hand, 22 * u, top + 20 * u - hand);
        d.Box(Iron, x - 54 * u, top, 108 * u, 0.5 * high + 10 * u, 14 * u);
        d.Box(Brass, x - 54 * u, top + 0.07 * high, 108 * u, 30 * u);
        d.Box(Iron, x - 128 * u, floor - 24 * u, 256 * u, 24 * u, 8 * u);
        d.Box(Brass, x - Handle * u, hand - 21 * u, 2 * Handle * u, 42 * u, 21 * u);
        foreach (double end in new[] { -Handle, Handle - 66 }) d.Box(Iron, x + end * u, hand - 21 * u, 66 * u, 42 * u, 21 * u);
    }

    private static void Hose(DrawingContext d, Point from, Point to, double sag, double thick)
    {
        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            double way = to.X - from.X;
            g.BeginFigure(from, isFilled: false, isClosed: false);
            g.BezierTo(new(from.X + 0.35 * way, from.Y + sag), new(from.X + 0.7 * way, from.Y + 1.6 * sag), to, isStroked: true, isSmoothJoin: true);
        }
        line.Freeze();
        d.DrawGeometry(null, new Pen(Flat.Of(Iron), thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, line);
    }

    /// <param name="part">0 = it has just burst, 1 = nothing is left.</param>
    private void Pieces(DrawingContext d, SceneLayout layout, double part)
    {
        double w = layout.Width, h = layout.Height, size = Math.Min(w, h), left = 1 - part * part * part, falls = 1.1 * h * part * part;
        for (int i = 0; i < 26; i++)
        {
            double way = i * 2.4, far = 0.12 + 0.5 * Math.Sqrt((i + 1) / 26.0) + 0.35 * Math.Sqrt(part), large = (0.07 + i % 5 * 0.022) * size, turn = way + part * (i % 2 == 0 ? 5 : -4);
            double x = w / 2 + Math.Cos(way) * far * 0.62 * w, y = h / 2 + Math.Sin(way) * far * 0.62 * h + falls;
            Point At(double angle, double r) => new(x + Math.Cos(turn + angle) * r * large, y + Math.Sin(turn + angle) * r * large * 0.7);
            d.Shape(i % 3 == 0 ? Torn : Rubber, left, At(0, 1), At(1.2, 0.8), At(2.5, 1.1), At(4.3, 0.7));
        }
    }
}
