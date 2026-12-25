using System.Windows;
using System.Windows.Controls;

namespace GimmeTen.UI;

/// <summary>
/// A picture, words and what can be chosen, one below the other. On a small screen or with large letters the picture gives way first,
/// and when that is not enough the words can be scrolled. What can be chosen is always there to be seen.
/// </summary>
internal sealed class PicturePanel : Panel
{
    private const double Least = 90; // with less than that there is nothing to recognize any more

    private double _high;

    /// <summary>How high the picture is when there is room for it.</summary>
    public double PictureHeight { get; set; }

    private UIElement Picture => InternalChildren[0];
    private UIElement Words => InternalChildren[1];
    private UIElement Choices => InternalChildren[2];

    protected override Size MeasureOverride(Size room)
    {
        Choices.Measure(room);
        double left = Math.Max(0, room.Height - Choices.DesiredSize.Height);
        Words.Measure(new Size(room.Width, left));
        left -= Words.DesiredSize.Height;
        _high = left < Math.Min(Least, PictureHeight) ? 0 : Math.Min(left, PictureHeight);
        double wide = Math.Max(Choices.DesiredSize.Width, Words.DesiredSize.Width);
        Picture.Measure(new Size(wide, _high));
        return new Size(wide, _high + Words.DesiredSize.Height + Choices.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        double below = Choices.DesiredSize.Height;
        Picture.Arrange(new Rect(0, 0, size.Width, _high));
        Words.Arrange(new Rect(0, _high, size.Width, Math.Max(0, size.Height - _high - below)));
        Choices.Arrange(new Rect(0, Math.Max(0, size.Height - below), size.Width, below));
        return size;
    }
}
