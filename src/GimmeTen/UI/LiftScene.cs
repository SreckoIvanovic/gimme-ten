using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>
/// A lift with glass doors, and a number on the wall of every floor. It gives way under the person's feet, and every squat takes it
/// one floor up. At the top the doors open, and there is the desktop again.
/// </summary>
internal sealed class LiftScene(Func<Moment?> ask, bool alone) : SceneView(ask, alone)
{
    private const double Slab = 115, Sill = 20, Beam = 74; // in units
    private const double Dips = 0.105; // of its height

    // From the cellar to the sky: the wall, and the number on it.
    private static readonly (Rgb Wall, Rgb Number) Ground = (0x1E2A38, 0xF2B632), Roof = (0x2F7FC1, 0xFFFFFF);
    private static readonly (Rgb Wall, Rgb Number)[] Floors =
    [
        (0x20435C, 0xF3E9D2), (0x1F6F78, 0xF9D15B), (0x2A7F65, 0xF7F0DC), (0xC24A35, 0xFBE3C0), (0xE0873E, 0x3B1F1A),
        (0xF0B94A, 0x1E3A4C), (0xE9D9B6, 0xB23E2B), (0xBFD9D4, 0x1F5660), (0xF3EFE4, 0x1E2A38),
    ];
    private static readonly Rgb Dark = 0x14181B, Metal = 0xC8CDD0, Off = 0x3A434A, On = 0xFFE08A, Cloud = 0x5C9BD0;

    private readonly Spring _floor = new(0) { Stiffness = 120, Damping = 15 };
    private double _high;
    private double _shown; // how much of the words

    /// <summary>How far the doors are open.</summary>
    private double Open => Math.Max(1 - Smooth(Coming), Smooth(Going));

    /// <summary>The picture and the words are on the left door. On an upright screen they are too wide for it, and only there while the doors are closed.</summary>
    public override Vector Shift => Layout is { Upright: false } layout ? new(-Math.Round(layout.Free.MiddleX * Open) / PixelsPerUnit, 0) : default;
    public override double WordsShown => Layout is { Upright: true } ? Open > 0 ? 0 : _shown : 1;

    /// <summary>The colours of a floor. The last one is always under the sky.</summary>
    internal static (Rgb Wall, Rgb Number) Colours(int floor, int target) => floor >= target ? Roof : floor <= 0 ? Ground : Floors[(floor - 1) % Floors.Length];

    protected override double Pose => _floor.Value;

    protected override void Placed(SceneLayout layout)
    {
        // As high as possible, but the widest of all numbers has to fit between the walls.
        double widest = Enumerable.Range(0, Moment.Target + 1).Max(n => Flat.NumberShape(n).Bounds.Width);
        _high = Math.Min(0.62 * (layout.Free.Height - Beam * layout.Scale), (layout.Free.Width - 150 * layout.Scale) / widest);
        _floor.Value = _floor.Target = Moment.Done;
    }

    protected override void Step(double dt, bool moves)
    {
        _floor.Target = Moment.Done;
        if (moves) _floor.Step(dt);
        else _floor.Snap();
        _shown = Open > 0 ? 0 : moves ? Math.Min(1, _shown + dt / 0.2) : 1;
    }

    protected override void Draw(DrawingContext d, SceneLayout layout)
    {
        double seam = Math.Round(layout.Free.MiddleX), open = Open;
        if (open <= 0)
        {
            Doors(d, layout, seam);
            return;
        }
        Half(0, seam, -seam);
        Half(seam, layout.Width, layout.Width - seam);

        void Half(double from, double to, double way)
        {
            d.PushTransform(new TranslateTransform(Math.Round(way * open), 0));
            d.PushClip(new RectangleGeometry(new Rect(from, 0, to - from, layout.Height)));
            Doors(d, layout, seam);
            d.Pop();
            d.Pop();
        }
    }

    private void Doors(DrawingContext d, SceneLayout layout, double seam)
    {
        var (free, u) = (layout.Free, layout.Scale);
        double top = free.Y + Math.Round(Beam * u), high = free.Bottom - top, storey = high + Slab * u;
        var theme = Scenes.Lift.Theme!;

        d.Box(Dark, free.X, free.Y, free.Width, free.Height);
        for (int floor = Math.Max(0, (int)Math.Floor(_floor.Value) - 1); floor <= Math.Min(Moment.Target, _floor.Value + 1.2); floor++)
        {
            double y = top + (_floor.Value - floor) * storey - Dips * high * Low;
            if (y > free.Bottom || y + storey < top) continue;
            var (wall, number) = Colours(floor, Moment.Target);
            d.Box(wall, free.X, y, free.Width, high);
            if (floor == Moment.Target) Clouds(d, free, y, high, u);
            d.Box(Metal, free.X, y + high, free.Width, Sill * u);
            var paint = Rgb.Mix(wall, number, 0.45 + 0.55 * Awake);
            if (floor == Moment.Done) Count(d, paint, floor, seam, y + high / 2, _high);
            else d.Number(paint, floor, seam, y + high / 2, _high);
        }

        // The glass: where two doors meet, and where they go into the wall.
        double line = Math.Max(1, Math.Round(6 * u));
        d.Box(0x000000, seam - line, top, 2 * line, high, opacity: 0.45);
        d.Box(0x000000, free.X, top, line, high, opacity: 0.25);

        // Everything around the doors is one piece of metal.
        d.Box(theme.Slat, 0, 0, free.X, layout.Height);
        d.Box(theme.Slat, free.X, 0, layout.Width - free.X, top);
        d.Box(theme.Slat, free.X, free.Bottom, layout.Width - free.X, layout.Height - free.Bottom);

        int lamps = Moment.Target;
        double pitch = Math.Min(52 * u, (free.Width - 60 * u) / lamps), size = Math.Min(15 * u, pitch * 0.36);
        for (int i = 0; i < lamps; i++)
        {
            double x = seam + (i - (lamps - 1) / 2.0) * pitch, y = free.Y + (top - free.Y) / 2;
            d.Dot(theme.Room, x, y, size * 1.4, size * 1.4);
            d.Dot(i < Moment.Done ? On : Off, x, y, size, size);
        }

        if (ShowsPicture && layout.Places is { } places) Frame(d, places, theme.RailHigh);
    }

    private static void Clouds(DrawingContext d, Box free, double y, double high, double u)
    {
        foreach (var (left, down, size) in new[] { (0.05, 0.86, 1.0), (0.80, 0.15, 0.8), (0.86, 0.72, 1.2) })
        {
            double x = free.X + left * free.Width, middle = y + down * high, h = 44 * u * size;
            d.Box(Cloud, x - 2 * h, middle - h / 2, 5 * h, h, h / 2);
            d.Box(Cloud, x - 0.9 * h, middle - 1.1 * h, 2.4 * h, 1.4 * h, 0.7 * h);
        }
    }
}
