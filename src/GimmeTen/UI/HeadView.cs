using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GimmeTen.Camera;

namespace GimmeTen.UI;

/// <summary>What the person sees of themselves during a break.</summary>
internal abstract class HeadView : FrameworkElement
{
    protected static readonly Brush Back = Frozen(new SolidColorBrush(Color.FromRgb(0x17, 0x18, 0x1F)));
    protected static readonly Brush Fg = Frozen(new SolidColorBrush(Color.FromRgb(0xF5, 0xF5, 0xF7)));
    protected static readonly Brush Accent = Frozen(new SolidColorBrush(Color.FromRgb(0x0A, 0x84, 0xFF)));
    protected static readonly Brush Good = Frozen(new SolidColorBrush(Color.FromRgb(0x1E, 0xD7, 0x60)));
    private static readonly Pen Border = Frozen(new Pen(Frozen(new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF))), 1.5));

    private bool _ready;

    /// <summary>The person is in the right place: everything turns green.</summary>
    public bool Ready
    {
        get => _ready;
        set { if (_ready != value) { _ready = value; InvalidateVisual(); } }
    }

    /// <summary>Draws the last frame. <paramref name="lineY"/>: how far down the head has to get, in the picture's pixels.</summary>
    /// <param name="drop">How far down the head is, 0 = standing and 1 = a squat that counts.</param>
    public abstract void Show(HeadSample sample, double? lineY, double drop);

    protected override void OnRender(DrawingContext d)
    {
        var area = new Rect(RenderSize);
        if (area.IsEmpty || area.Width < 1) return;
        double radius = Math.Min(area.Width, area.Height) * 0.06;
        d.DrawRoundedRectangle(Back, null, area, radius, radius);
        d.PushClip(Frozen(new RectangleGeometry(area, radius, radius)));
        Draw(d, area);
        d.Pop();
        double thick = Ready ? area.Height * 0.011 : Border.Thickness;
        var edge = Rect.Inflate(area, -thick / 2, -thick / 2);
        d.DrawRoundedRectangle(null, Ready ? new Pen(Good, thick) : Border, edge, radius - thick / 2, radius - thick / 2);
    }

    protected abstract void Draw(DrawingContext d, Rect area);

    protected static T Frozen<T>(T item) where T : Freezable { item.Freeze(); return item; }
}

/// <summary>The camera picture, turned around like a mirror, with a box around the head and the line it has to pass.</summary>
internal sealed class CameraView : HeadView
{
    private WriteableBitmap? _bitmap;
    private HeadSample _sample;
    private double? _line;
    private double _drop;

    /// <summary>Copies the picture to the screen. Nothing else keeps it.</summary>
    public void Show(CameraPicture picture)
    {
        if (_bitmap == null || _bitmap.PixelWidth != picture.Width || _bitmap.PixelHeight != picture.Height)
        {
            _bitmap = new WriteableBitmap(picture.Width, picture.Height, 96, 96, PixelFormats.Bgr32, null);
            InvalidateVisual();
        }
        _bitmap.WritePixels(new Int32Rect(0, 0, picture.Width, picture.Height), picture.Pixels, picture.Width * 4, 0);
    }

    public override void Show(HeadSample sample, double? lineY, double drop)
    {
        (_sample, _line, _drop) = (sample, lineY, drop);
        InvalidateVisual();
    }

    public void Clear()
    {
        (_bitmap, _sample, _line) = (null, default, null);
        InvalidateVisual();
    }

    protected override void Draw(DrawingContext d, Rect area)
    {
        double w = _bitmap?.PixelWidth ?? _sample.FrameWidth, h = _bitmap?.PixelHeight ?? _sample.FrameHeight;
        if (w <= 0 || h <= 0) return;
        double scale = Math.Max(area.Width / w, area.Height / h);
        double left = (area.Width - w * scale) / 2, top = (area.Height - h * scale) / 2;

        if (_bitmap != null)
        {
            d.PushTransform(new MatrixTransform(-1, 0, 0, 1, area.Width, 0));
            d.DrawImage(_bitmap, new Rect(left, top, w * scale, h * scale));
            d.Pop();
        }

        double thick = area.Height * 0.008;
        var colour = Ready ? Good : Accent;
        if (_line is { } y)
        {
            var dashes = new Pen(_drop >= 1 ? Good : Fg, thick * 0.7) { DashStyle = new DashStyle([3, 3], 0), DashCap = PenLineCap.Round };
            double lineY = top + y * scale;
            d.DrawLine(dashes, new Point(area.Width * 0.05, lineY), new Point(area.Width * 0.95, lineY));
        }
        if (_sample.Face is { } f)
        {
            double size = Math.Max(f.Width, f.Height) * scale * 1.35;
            var center = new Point(area.Width - (left + f.CenterX * scale), top + f.CenterY * scale);
            d.DrawRoundedRectangle(null, new Pen(colour, thick), new Rect(center.X - size / 2, center.Y - size / 2, size, size), size * 0.2, size * 0.2);
        }
    }
}

/// <summary>
/// A drawn figure that squats along with the person, for people who would rather not look at themselves. During the
/// countdown without a camera it sets the pace.
/// </summary>
internal sealed class FigureView : HeadView
{
    private double _drop, _shown;
    private bool _seen;

    public override void Show(HeadSample sample, double? lineY, double drop) => Pose(drop, sample.Face != null);

    /// <param name="drop">0 = standing, 1 = as low as a squat has to go.</param>
    public void Pose(double drop, bool seen)
    {
        if (seen != _seen) InvalidateVisual();
        (_drop, _seen) = (Math.Clamp(drop, -0.1, 1.5), seen);
    }

    /// <summary>Moves a bit closer to the last pose. The camera is slower than the screen, this fills the gaps.</summary>
    public void Step(double dt)
    {
        double move = (1 - Math.Exp(-dt * 16)) * (_drop - _shown);
        if (Math.Abs(move) < 0.0005) return;
        _shown += move;
        InvalidateVisual();
    }

    protected override void Draw(DrawingContext d, Rect area)
    {
        const double height = 230;        // the figure is drawn 230 units high, its feet at 204
        double unit = area.Height / height, middle = area.Width / 2;
        Point At(double x, double y) => new(middle + x * unit, y * unit);

        double k = _shown * 0.76, down = 46 * k; // at the line k is 0.76
        var line = new Pen(_shown >= 1 ? Good : Fg, 1.6 * unit) { DashStyle = new DashStyle([3, 3], 0), DashCap = PenLineCap.Round };
        d.PushOpacity(0.45);
        d.DrawLine(line, At(-88, 93), At(-40, 93));
        d.DrawLine(line, At(40, 93), At(88, 93));
        d.Pop();

        d.PushOpacity(_seen ? 1 : 0.35);
        var body = new Pen(Ready ? Good : Fg, 5.5 * unit) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        Lines(d, body, At(-20, 204), At(-12 - 26 * k, 164 + 6 * k), At(0, 126 + down), At(12 + 26 * k, 164 + 6 * k), At(20, 204));
        Lines(d, body, At(0, 74 + down), At(0, 126 + down));
        Lines(d, body, At(-30 - 6 * k, 112 + 24 * k), At(0, 87 + down), At(30 + 6 * k, 112 + 24 * k));
        d.DrawEllipse(null, body, At(0, 58 + down), 15 * unit, 15 * unit);
        d.Pop();
    }

    private static void Lines(DrawingContext d, Pen pen, params Point[] points)
    {
        var shape = new StreamGeometry();
        using (var g = shape.Open())
        {
            g.BeginFigure(points[0], false, false);
            g.PolyLineTo(points[1..], true, true);
        }
        d.DrawGeometry(null, pen, Frozen(shape));
    }
}
