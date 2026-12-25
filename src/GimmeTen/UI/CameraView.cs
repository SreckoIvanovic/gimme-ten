using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GimmeTen.Camera;

namespace GimmeTen.UI;

/// <summary>The camera picture, turned around like a mirror, with a box around the head and the line it has to pass.</summary>
internal sealed class CameraView : FrameworkElement
{
    private WriteableBitmap? _bitmap;
    private HeadSample _sample;
    private double? _line;
    private double _drop;
    private bool _ready;

    /// <summary>The person is in the right place.</summary>
    public bool Ready
    {
        get => _ready;
        set { if (_ready != value) { _ready = value; InvalidateVisual(); } }
    }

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

    /// <summary>Where the head is. <paramref name="lineY"/>: how far down it has to get, in the picture's pixels.</summary>
    /// <param name="drop">How far down it is, 0 = standing and 1 = a squat that counts.</param>
    public void Show(HeadSample sample, double? lineY, double drop)
    {
        (_sample, _line, _drop) = (sample, lineY, drop);
        InvalidateVisual();
    }

    public void Clear()
    {
        (_bitmap, _sample, _line) = (null, default, null);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d)
    {
        var area = new Rect(RenderSize);
        if (area.IsEmpty || area.Width < 1) return;
        double unit = area.Width / 736, corner = 6 * unit; // drawn 736 units wide, like on the cover
        d.DrawRoundedRectangle(Look.Named("Room"), null, area, corner, corner);
        d.PushClip(new RectangleGeometry(area, corner, corner));
        Draw(d, area, unit);
        d.Pop();
    }

    private void Draw(DrawingContext d, Rect area, double unit)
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

        var (light, chalk, room) = (Look.Named("Light"), Look.Named("Chalk"), Look.Named("Room"));
        bool contrast = Look.Contrast != null; // then there is something of the background around every line, whatever the picture shows
        if (_line is { } y)
        {
            // A row of slots like the ones of the blind. They light up when the head is low enough.
            const double gap = 32, wide = 25, high = 6;
            bool low = _drop >= 1;
            if (contrast) d.DrawRectangle(room, null, new Rect(0, top + (y * scale) - 10 * unit, area.Width, 20 * unit));
            d.PushOpacity(low || contrast ? 1 : 0.6);
            for (double x = (gap - wide) / 2 * unit; x < area.Width; x += gap * unit)
                Slot.Draw(d, new Rect(x, top + y * scale - high / 2 * unit, wide * unit, high * unit), low ? light : chalk);
            d.Pop();
        }
        if (_sample.Face is { } f)
        {
            double size = Math.Max(f.Width, f.Height) * scale * 1.35;
            var middle = new Point(area.Width - (left + f.CenterX * scale), top + f.CenterY * scale);
            var box = new Rect(middle.X - size / 2, middle.Y - size / 2, size, size);
            if (contrast) d.DrawRoundedRectangle(null, new Pen(room, 11 * unit), box, 6 * unit, 6 * unit);
            d.DrawRoundedRectangle(null, new Pen(Ready ? light : chalk, (contrast ? 5 : 3) * unit), box, 6 * unit, 6 * unit);
        }
    }
}
