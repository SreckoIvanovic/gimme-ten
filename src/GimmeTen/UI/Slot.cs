using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>The shape of everything that can be lit: round at both ends, however long and high it is.</summary>
internal sealed class Slot : FrameworkElement
{
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Slot),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(Slot),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ThickProperty = DependencyProperty.Register(nameof(Thick), typeof(double), typeof(Slot),
        new FrameworkPropertyMetadata(1.5, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    /// <summary>Of the line around it.</summary>
    public double Thick { get => (double)GetValue(ThickProperty); set => SetValue(ThickProperty, value); }

    protected override void OnRender(DrawingContext d) => Draw(d, new Rect(RenderSize), Fill, Stroke, Thick);

    public static void Draw(DrawingContext d, Rect area, Brush? fill, Brush? stroke = null, double thick = 0)
    {
        double inset = stroke == null ? 0 : thick / 2;
        if (area.Width <= 2 * inset || area.Height <= 2 * inset) return;
        area.Inflate(-inset, -inset);
        double r = Math.Min(area.Width, area.Height) / 2;
        d.DrawRoundedRectangle(fill, stroke == null ? null : new Pen(stroke, thick), area, r, r);
    }
}
