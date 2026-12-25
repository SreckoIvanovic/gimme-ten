using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>The shape of everything that can be lit: round at both ends, however long and high it is.</summary>
internal sealed class Slot : FrameworkElement
{
    private const double Thick = 1.5;

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Slot),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(Slot),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    protected override void OnRender(DrawingContext d) => Draw(d, new Rect(RenderSize), Fill, Stroke);

    public static void Draw(DrawingContext d, Rect area, Brush? fill, Brush? stroke = null)
    {
        double inset = stroke == null ? 0 : Thick / 2;
        if (area.Width <= 2 * inset || area.Height <= 2 * inset) return;
        area.Inflate(-inset, -inset);
        double r = Math.Min(area.Width, area.Height) / 2;
        d.DrawRoundedRectangle(fill, stroke == null ? null : new Pen(stroke, Thick), area, r, r);
    }
}
