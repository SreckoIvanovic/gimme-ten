using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>
/// The sun over the sea. It sets when the person goes down and rises again with them, and has the next number on it then. Evening
/// falls over the desktop at the beginning, and at the end there is nothing but light.
/// </summary>
internal sealed class SunScene(Func<Moment?> ask, bool alone) : SceneView(ask, alone)
{
    // Parts of the height that the sky and the sea have: the middle of the sun while the person stands, while they are down, and
    // as long as they aren't in the right place.
    private const double Up = 0.385, Down = 0.93, Away = 1.07, Horizon = 0.745, Radius = 0.3;
    private const int SkyBands = 9, SeaBands = 5;

    // While the sun is up, while it sets, and at night.
    private static readonly Rgb[] Top = [0x3589C7, 0x5A3F86, 0x0B1130], Bottom = [0xD3ECF2, 0xFF9E66, 0x33306E];
    private static readonly Rgb[] Near = [0x1C6189, 0x3E2C60, 0x080C22], Far = [0x2F8FB3, 0x8A4F7C, 0x1A2152];
    private static readonly Rgb[] Sun = [0xFFF3CC, 0xFFC56B, 0xFF7F50], Number = [0xCB4F1D, 0xB03A1C, 0x8E2F22];
    private static readonly Rgb[] Rock = [0x1D4259, 0x37234F, 0x10142F], Edge = [0x2C5A73, 0x5B3562, 0x1A2046];
    private static readonly Rgb Night = 0x15153A, Glow = 0xFF9E66;

    // The edge of the rock on the left: how far it is from the sky and the sea in units, and how far down.
    private static readonly (double Out, double Along)[] Shore =
        [(46, 0), (18, 0.10), (34, 0.21), (-12, 0.35), (4, 0.46), (-22, 0.59), (10, 0.68), (0, 0.76), (54, 0.84), (118, 0.90), (150, 0.96), (210, 1)];

    // Parts of the width and of the height of the sky, how large in units, and how bright.
    private static readonly (double X, double Y, double Size, double Bright)[] Stars = Sprinkle(new Random(25), 46);

    // It takes its time to rise.
    private readonly Spring _risen = new(0) { Stiffness = 20, Damping = 8.6 };
    private double _time;
    private int _done;
    private bool _next;

    protected override bool WordsBelow => true;
    protected override double ComesIn => 1.1;
    protected override double GoesIn => 1.1;
    protected override double Pose => _risen.Value + _time * 1000;

    private bool Bursts => Moment.Finished;
    private double Burst => Bursts ? Going : 0;

    /// <summary>How far the evening is that falls over the desktop: at 0.6 it is dark, and then the rest of the scene comes out of it.</summary>
    private double Evening => Bursts ? Coming : Math.Min(Coming, 1 - Going);
    private double Shown => Smooth((Evening - 0.6) / 0.4);

    public override double WordsShown => Shown * (1 - Smooth(Burst / 0.3));

    protected override void Step(double dt, bool moves)
    {
        _risen.Target = Moment.Ready ? 1 : 0;
        if (moves) _risen.Step(dt);
        else _risen.Snap();
        if (moves) _time += dt;

        // Nobody can see how the number changes, because the sun is behind the horizon then.
        if (_done != Moment.Done) (_done, _next) = (Moment.Done, false);
        else if (Moment.Depth >= 1 && Low > 0.85) _next = true;
        else if (Moment.Depth < 0.3) _next = false;
    }

    protected override void Draw(DrawingContext d, SceneLayout layout)
    {
        if (Shown > 0) Everything(d, layout);
        double part = Smooth(Evening / 0.6);
        if (Shown < 1) d.Box(Rgb.Mix(Glow, Night, part), 0, 0, layout.Width, layout.Height, opacity: Shown > 0 ? 1 - Shown : part);
    }

    private void Everything(DrawingContext d, SceneLayout layout)
    {
        var (free, u) = (layout.Free, layout.Scale);
        double wide = layout.Width, high = free.Height, x = free.MiddleX, horizon = free.Y + Math.Round(Horizon * high);
        double low = Smooth(Low) + Math.Max(0, Low - 1) * 0.4, away = 1 - Smooth(_risen.Value);
        double y = free.Y + high * (Up + (Down - Up) * low), late = Math.Clamp(Math.Max(low, away), 0, 1);
        y += (free.Y + high * Away - y) * away;
        Rgb At(Rgb[] c) => late < 0.5 ? Rgb.Mix(c[0], c[1], late * 2) : Rgb.Mix(c[1], c[2], late * 2 - 1);

        double burst = Smooth(Burst / 0.5), gone = Smooth((Burst - 0.5) / 0.5), radius = Radius * high * (1 + 0.012 * Math.Sin(_time * 1.6));
        var sun = At(Sun);
        if (gone > 0)
        {
            d.Box(sun, 0, 0, wide, layout.Height, opacity: 1 - gone);
            return;
        }

        d.Box(At(Bottom), 0, 0, wide, layout.Height); // no gaps between the bands
        for (int i = 0; i < SkyBands; i++) Band(free.Y + (horizon - free.Y) * i / SkyBands, free.Y + (horizon - free.Y) * (i + 1) / SkyBands, Rgb.Mix(At(Top), At(Bottom), i / (SkyBands - 1.0)));
        double stars = Math.Clamp((late - 0.55) * 2.2, 0, 1);
        if (stars > 0)
            foreach (var star in Stars) d.Dot(0xFFFFFF, star.X * wide, free.Y + star.Y * (horizon - free.Y), star.Size * u, star.Size * u, stars * star.Bright);

        d.PushClip(new RectangleGeometry(new Rect(0, 0, wide, horizon)));
        d.Dot(sun, x, y, radius, radius);
        int number = Moment.Done + (_next && Moment.Done < Moment.Target ? 1 : 0);
        // As large as the sun allows, but all of it has to go behind the horizon.
        double digits = high * Math.Min(2 * (Down - Horizon) - 0.01, 1.62 * Radius / Math.Sqrt(1 + Math.Pow(Flat.NumberShape(Moment.Target).Bounds.Width, 2)));
        if (y - digits / 2 < horizon) Count(d, At(Number), number, x, y, digits);
        d.Pop();

        double sea = layout.Upright ? layout.Height : free.Bottom;
        for (int i = 0; i < SeaBands; i++) Band(horizon + (sea - horizon) * i / SeaBands, horizon + (sea - horizon) * (i + 1) / SeaBands, Rgb.Mix(At(Far), At(Near), i / (SeaBands - 1.0)));
        for (int i = 0; i < 6; i++)
        {
            double w = (1.62 - i * 0.2) * Radius * high * (1 + 0.12 * Math.Sin(_time * 2.2 + i * 1.9)), h = 0.017 * high;
            d.Box(sun, x - w / 2, horizon + (0.026 + i * 0.041) * high, w, h, h / 2, opacity: (0.9 - 0.5 * late - i * 0.05) * (1 - away));
        }

        if (layout.Places is { } places)
        {
            Cliff(d, layout, At(Rock), At(Edge));
            if (ShowsPicture) Frame(d, places, At(Edge));
        }

        if (burst <= 0) return;
        double corner = Math.Sqrt(Math.Pow(Math.Max(x, wide - x), 2) + Math.Pow(Math.Max(y, layout.Height - y), 2));
        d.Dot(sun, x, y, radius + (corner - radius) * burst, radius + (corner - radius) * burst);
        Count(d, Rgb.Mix(At(Number), sun, burst), number, x, y, digits * (1 + 0.5 * burst));

        void Band(double from, double to, Rgb colour) => d.Box(colour, 0, Math.Round(from), wide, Math.Round(to) - Math.Round(from));
    }

    /// <summary>By chance, but none of them close to another one.</summary>
    private static (double, double, double, double)[] Sprinkle(Random random, int count)
    {
        var stars = new List<(double X, double Y, double, double)>();
        while (stars.Count < count)
        {
            var (x, y) = (random.NextDouble(), random.NextDouble() * 0.9);
            if (stars.All(s => Math.Abs(s.X - x) * 1.8 + Math.Abs(s.Y - y) > 0.11)) stars.Add((x, y, 2.2 + 3 * Math.Pow(random.NextDouble(), 3), 0.5 + 0.5 * random.NextDouble()));
        }
        return [.. stars];
    }

    /// <summary>Something calm behind the words.</summary>
    private static void Cliff(DrawingContext d, SceneLayout layout, Rgb rock, Rgb edge)
    {
        var (free, u) = (layout.Free, layout.Scale);
        Point At(double way, double along) => layout.Upright
            ? new(along * layout.Width, free.Bottom - (way * 0.7 + 30) * u)
            : new(free.X + way * u, along * layout.Height);

        d.Shape(rock, 1, [.. Shore.Select(p => At(p.Out, p.Along)), new(layout.Upright ? layout.Width : 0, layout.Height), new(0, layout.Upright ? layout.Height : 0)]);
        for (int i = 0; i + 2 < Shore.Length; i += 2)
        {
            var (a, b, c) = (Shore[i], Shore[i + 1], Shore[i + 2]);
            d.Shape(edge, 1, At(a.Out, a.Along), At(b.Out, b.Along), At(c.Out, c.Along), At(Math.Min(b.Out, (a.Out + c.Out) / 2) - 26, b.Along));
        }
    }
}
