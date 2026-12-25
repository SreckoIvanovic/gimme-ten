using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>
/// On the roof of a train. In front of every bridge it stops and waits until the person is low enough. It comes out of a tunnel
/// that begins in the desktop, and after the last squat there is another one, with the desktop at its other end.
/// </summary>
internal sealed class BridgeScene(Func<Moment?> ask, bool alone) : SceneView(ask, alone)
{
    private static readonly Rgb Sky = 0xF6D8A6, Cloud = 0xFBE8C6, Far = 0xE8AE78, Near = 0xD08A56, Sand = 0xB26B44, Bush = 0x95553A;
    private static readonly Rgb Bed = 0x7A432F, Sleeper = 0x55301F, Rail = 0xF2DFC0, Pole = 0x5A3222;
    private static readonly Rgb Top = 0x773D2A, Middle = 0x6B3524, Foot = 0x5F2E1F;
    private static readonly Rgb Roof = 0x8F2F20, Rim = 0xB5432F;
    private static readonly Rgb Steel = 0x263442, Shade = 0x141C24, Side = 0x1C2731, Stripe = 0xF2B632, Digits = 0xFFDF9E;
    private static readonly Rgb Mountain = 0x8A4630, Stone = 0xC98A62, Night = 0x160D12;

    // In metres, and the person stands at 0 on the roof.
    private const double Standing = 1.75, Squatting = 1.15, Ground = -3;
    private const double Underside = 1.55, Deck = 2.85, Thick = 2, Ends = 4.8;
    private const double Waits = 2.2, Portal = 8;        // how far in front of a bridge and of the tunnel the train stops
    private const double Appears = 30, Closest = 0.3, Horizon = 2000;
    private const double Dark = 0.45;                    // the part of the way in or out after which there is nothing but the tunnel

    private static readonly double[] Edge = [.. new Random(7).GetItems<double>([3.1, 3.3, 3.6, 3.9, 4.3], 32)];

    private readonly Spring _way = new(0) { Stiffness = 22, Damping = 9.4 };
    private int _number;     // of the bridge ahead. 0 = there hasn't been any yet
    private double _at;      // where it is
    private bool _open;      // the person is low enough for it
    private double _x, _y, _f, _eye, _side;

    protected override double ComesIn => 1.1;
    protected override double GoesIn => 1.1;
    protected override bool WordsBelow => true;
    protected override double Pose => _way.Value;

    public override double WordsShown => Math.Min(Smooth((Coming - 0.8) / 0.2), 1 - Smooth(Going / (0.6 * Dark)));

    protected override void Step(double dt, bool moves)
    {
        // The next one comes when this one has been counted, and after the last one the tunnel.
        if (Moment.Ready && Moment.Done >= _number && (_number == 0 || _way.Value > _at + Thick))
            (_number, _at, _open) = (Moment.Done + 1, _way.Value + (Moment.Finished ? 1.5 : 1) * Appears, false);
        if (_number > 0 && !Moment.Finished) _open |= Moment.Depth >= 1 || Low > 0.85 || Moment.Done >= _number;

        if (_number > 0 && !_open)
        {
            _way.Target = _at - (Moment.Finished ? Portal : Waits);
            if (moves) _way.Step(dt);
            else _way.Snap();
        }
        else if (moves)
        {
            _way.Velocity += ((_open ? 20 : 5) - _way.Velocity) * (1 - Math.Exp(-12 * dt));
            _way.Value += _way.Velocity * dt;
        }
        else if (_open) _way.Value = _at + Thick + 1;
    }

    protected override void Draw(DrawingContext d, SceneLayout layout)
    {
        var free = layout.Free;
        double size = Math.Min(free.Width / 912, free.Height / 900);
        (_x, _y, _f) = (free.MiddleX, Math.Round(free.MiddleY - 75 * size), 825 * size);
        (_eye, _side) = (Standing + (Squatting - Standing) * Low, layout.Upright ? 2.3 : 1.35);
        double words = layout.Places is { } column && !layout.Upright ? Math.Round(column.Words.Right + 8 * layout.Scale) : 0;

        if (Coming <= 0) return;
        if (Coming < Dark)
        {
            d.Shape(Night, 1, Arch(Closer(60, Coming / Dark)));
            return;
        }
        if (Going >= Dark)
        {
            Tunnel(d, layout, Closer(20, (Going - Dark) / (1 - Dark)));
            return;
        }

        double mouth = Closer(Portal, Going / Dark), ahead = _at - _way.Value, end = Horizon;
        d.Box(Sky, 0, 0, layout.Width, _y);
        foreach (var (x, y, wide) in new[] { (-190, -262, 210), (120, -318, 300), (330, -196, 180), (760, -270, 260) })
            d.Box(Cloud, _x + x * size, _y + y * size, wide * size, 16 * size, 8 * size);
        Hills(d, Far, size, (-700, 0), (-700, -70), (-190, -70), (-160, -26), (40, -26), (84, -104), (232, -104), (262, -40), (420, -40), (466, -128), (720, -128), (762, -48), (1500, -48), (1500, 0));
        Hills(d, Near, size, (-700, 0), (-700, -30), (-60, -30), (-30, -10), (150, -10), (190, -52), (330, -52), (366, -16), (560, -16), (610, -62), (900, -62), (950, -20), (1500, -20), (1500, 0));
        d.Box(Sand, 0, _y, layout.Width, layout.Height - _y);

        if (Moment.Finished && _number > Moment.Done)
        {
            end = Going > 0 ? mouth : ahead;
            Entrance(d, end);
        }
        double way = Moment.Finished && Going > 0 ? _at - mouth : _way.Value;
        Track(d, way, end);
        Wall(d, way, end);
        if (ShowsPicture && layout.Places is { } places) Frame(d, places, Mountain);
        if (!Moment.Finished && _number > 0 && ahead > -Thick)
        {
            // On its way over the train it must not come between the words and the rock.
            d.PushClip(new RectangleGeometry(new(words, 0, layout.Width - words, layout.Height)));
            Bridge(d, ahead);
            d.Pop();
        }
        if (Going > 0 && !Moment.Finished) d.Shape(Night, 1, Arch(mouth));
        if (Coming < 1) Tunnel(d, layout, Closer(20, (Coming - Dark) / (1 - Dark)));
        // So narrow that it doesn't come near the words either, however low the person is.
        double roof = layout.Upright ? 2 : Math.Min(1.05, (_x - words) * (Standing + (Squatting - Standing) * 1.2) / (layout.Height - _y));
        Train(d, layout, roof, Math.Min(Smooth((Coming - Dark) / (1 - Dark)), 1 - Smooth(Going / Dark)));
    }

    /// <summary>Where a point is on the screen.</summary>
    private Point P(double x, double y, double z) => new(_x + x / z * _f, _y + (_eye - y) / z * _f);

    /// <summary>A little closer in every frame, by the same part of what is left.</summary>
    private static double Closer(double from, double part) => from * Math.Pow(0.2 / from, part);

    /// <summary>In the distance everything has the colour of the sky.</summary>
    private static Rgb Hazy(Rgb colour, double z) => Rgb.Mix(colour, Sky, 0.9 * Smooth((z - 10) / 20));

    private void Hills(DrawingContext d, Rgb colour, double size, params (double X, double Y)[] corners) =>
        d.Shape(colour, 1, [.. corners.Select(c => new Point(_x + c.X * size, _y + c.Y * size))]);

    private void Track(DrawingContext d, double way, double end)
    {
        for (int i = 14; i >= 0; i--)
        {
            double z = i * 5.5 + 5.5 - way % 5.5, x = 3.4 + (Index(way, 5.5, i) * 7 % 11) * 0.8;
            if (z > 1 && z < end) d.Dot(Rgb.Mix(Bush, Sand, Smooth((z - 15) / 50)), P(x, Ground, z).X, P(x, Ground, z).Y, 0.6 / z * _f, 0.28 / z * _f);
        }
        d.Shape(Bed, 1, P(-1.7, Ground, end), P(1.7, Ground, end), P(1.7, Ground, 2), P(-1.7, Ground, 2));
        for (double z = 58 - way % 1.8; z > 5; z -= 1.8)
            if (z < end) d.Shape(Rgb.Mix(Sleeper, Bed, Smooth((z - 15) / 40)), 1, P(-1.25, Ground, z), P(1.25, Ground, z), P(1.25, Ground, z + 0.5), P(-1.25, Ground, z + 0.5));
        foreach (double x in new[] { -0.8, 0.8 })
            d.Shape(Rail, 1, P(x - 0.05, Ground, end), P(x + 0.05, Ground, end), P(x + 0.05, Ground, 4), P(x - 0.05, Ground, 4));
        for (int i = 5; i >= 0; i--)
        {
            double z = i * 15 + 15 - way % 15;
            if (z < Closest || z > end) continue;
            var colour = Hazy(Pole, z * 0.6);
            d.Shape(colour, 1, P(5.3, Ground, z), P(5.3, 3.4, z), P(5.45, 3.4, z), P(5.45, Ground, z));
            d.Shape(colour, 1, P(4.75, 2.9, z), P(4.75, 3.03, z), P(6, 3.03, z), P(6, 2.9, z));
        }
    }

    private static int Index(double way, double every, int i) => (int)(way / every) + i;

    /// <summary>Rock on the left. The picture and the words are in front of it.</summary>
    private void Wall(DrawingContext d, double way, double end)
    {
        const double Every = 3.4;
        var top = new List<Point> { P(-_side, Standing, Closest) };
        double last = Closest;
        for (int i = 0; i < 24 && last < end; i++)
        {
            double z = Math.Min(end, i * Every + Every - way % Every);
            if (z <= Closest) continue;
            double high = Edge[Index(way, Every, i) % Edge.Length];
            if (last == Closest) top.Add(P(-_side, high, Closest));
            top.Add(P(-_side, high, last = z));
        }
        if (last < end) top.Add(P(-_side, 3.4, last = end));
        top.Add(P(-_side, Standing, last));
        d.Shape(Top, 1, [.. top]);
        foreach (var (colour, from, to) in new[] { (Top, 1.7, 2.5), (Middle, 0.75, 1.95), (Foot, Ground, 0.8) })
            d.Shape(colour, 1, P(-_side, from, Closest), P(-_side, to, Closest), P(-_side, to, end), P(-_side, from, end));
    }

    private void Bridge(DrawingContext d, double z)
    {
        double back = Math.Max(Closest, z + Thick), front = Math.Max(Closest, z);
        d.Shape(Hazy(Shade, z), 1, P(-_side, Underside, front), P(Ends, Underside, front), P(Ends, Underside, back), P(-_side, Underside, back));
        if (z < Closest) return;

        var steel = Hazy(Steel, z);
        d.Shape(Hazy(Side, z), 1, P(3.9, Underside, z), P(3.9, Underside, back), P(3.9, Ground, back), P(3.9, Ground, z));
        d.Shape(steel, 1, P(3.9, Underside, z), P(Ends, Underside, z), P(Ends, Ground, z), P(3.9, Ground, z));
        d.Shape(steel, 1, P(-_side, Deck, z), P(Ends, Deck, z), P(Ends, Underside, z), P(-_side, Underside, z));
        var stripe = Hazy(Stripe, z);
        for (double x = -_side + 0.04; x < Ends - 0.3; x += 0.36) // every driver knows what these mean
            d.Shape(stripe, 1, P(x, Underside, z), P(x + 0.18, Underside, z), P(x + 0.28, Underside + 0.12, z), P(x + 0.1, Underside + 0.12, z));
        var middle = P(0, 2.2, z);
        Count(d, Hazy(Digits, z), _number, middle.X, middle.Y, 0.86 / z * _f);
    }

    /// <summary>A mountain, and the tunnel through it.</summary>
    private void Entrance(DrawingContext d, double z)
    {
        d.Shape(Hazy(Mountain, z), 1, P(-_side, Ground, z), P(-_side, 6.6, z), P(1.2, 7.4, z), P(3, 6.6, z), P(5.5, 6.9, z), P(7.5, 5.4, z), P(9.5, 4.8, z), P(12, 1.5, z), P(16, Ground, z));
        d.Shape(Hazy(Stone, z), 1, Arch(z, 0.3));
        d.Shape(Night, 1, Arch(z));
        var middle = P(0, 3.95, z);
        Count(d, Hazy(Digits, z), Moment.Done, middle.X, middle.Y, 1.9 / z * _f, 1 - Smooth(Going / Dark * 2));
    }

    private Point[] Arch(double z, double more = 0)
    {
        const double Begins = 0.9;
        double wide = _side - 0.4 + more, high = 1.35 + more;
        return
        [
            P(-wide, Ground, z),
            .. Enumerable.Range(0, 25).Select(i => P(-wide * Math.Cos(i * Math.PI / 24), Begins + high * Math.Sin(i * Math.PI / 24), z)),
            P(wide, Ground, z),
        ];
    }

    /// <summary>All around its other end, which is this far away.</summary>
    private void Tunnel(DrawingContext d, SceneLayout layout, double z)
    {
        var shape = new StreamGeometry { FillRule = FillRule.EvenOdd };
        using (var g = shape.Open())
        {
            g.BeginFigure(new(0, 0), isFilled: true, isClosed: true);
            g.PolyLineTo([new(layout.Width, 0), new(layout.Width, layout.Height), new(0, layout.Height)], isStroked: false, isSmoothJoin: false);
            var light = Arch(z);
            g.BeginFigure(light[0], isFilled: true, isClosed: true);
            g.PolyLineTo(light[1..], isStroked: false, isSmoothJoin: false);
        }
        shape.Freeze();
        d.DrawGeometry(Flat.Of(Night), null, shape);
    }

    /// <summary>On upright screens the words are on it, so it fills everything below.</summary>
    private void Train(DrawingContext d, SceneLayout layout, double wide, double light)
    {
        double end = layout.Upright ? 2.7 : 4.4;
        d.Shape(Rgb.Mix(Night, Roof, light), 1, P(-wide, 0, end), P(wide, 0, end), P(wide, 0, Closest), P(-wide, 0, Closest));
        var rim = Rgb.Mix(Night, Rim, light);
        d.Shape(rim, 1, P(-wide, 0, end), P(wide, 0, end), P(wide, 0, end * 0.965), P(-wide, 0, end * 0.965));
        if (layout.Upright) return;
        foreach (double x in new[] { -wide, wide - 0.07 }) d.Shape(rim, 1, P(x, 0, end), P(x + 0.07, 0, end), P(x + 0.07, 0, Closest), P(x, 0, Closest));
    }
}
