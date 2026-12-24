using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>A ring that fills up clockwise from the top.</summary>
internal sealed class Ring : FrameworkElement
{
    private double _progress;
    public double Progress
    {
        get => _progress;
        set { if (Math.Abs(value - _progress) > 0.0005) { _progress = value; InvalidateVisual(); } }
    }

    protected override void OnRender(DrawingContext d)
    {
        double size = Math.Min(RenderSize.Width, RenderSize.Height), thick = size * 0.13, r = (size - thick) / 2;
        var middle = new Point(size / 2, size / 2);
        d.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF)), thick), middle, r, r);
        if (_progress <= 0) return;

        var pen = new Pen((Brush)FindResource("Fg"), thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (_progress >= 0.999) { d.DrawEllipse(null, pen, middle, r, r); return; }
        double angle = 2 * Math.PI * _progress;
        var arc = new StreamGeometry();
        using (var g = arc.Open())
        {
            g.BeginFigure(new Point(middle.X, middle.Y - r), false, false);
            g.ArcTo(new Point(middle.X + r * Math.Sin(angle), middle.Y - r * Math.Cos(angle)), new Size(r, r), 0, angle > Math.PI, SweepDirection.Clockwise, true, true);
        }
        d.DrawGeometry(null, pen, arc);
    }
}

/// <summary>One dash per squat; the done ones light up.</summary>
internal sealed class ProgressDots : FrameworkElement
{
    private int _total = 1, _done;
    public int Total { get => _total; set { _total = Math.Max(1, value); InvalidateVisual(); } }
    public int Done { get => _done; set { if (_done != value) { _done = value; InvalidateVisual(); } } }

    protected override void OnRender(DrawingContext d)
    {
        double gap = Math.Min(10, RenderSize.Width / _total * 0.25), width = (RenderSize.Width - gap * (_total - 1)) / _total, h = RenderSize.Height;
        var empty = new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF));
        var full = (Brush)FindResource("Good");
        double r = Math.Min(width, h) / 2;
        for (int i = 0; i < _total; i++) d.DrawRoundedRectangle(i < _done ? full : empty, null, new Rect(i * (width + gap), 0, width, h), r, r);
    }
}
