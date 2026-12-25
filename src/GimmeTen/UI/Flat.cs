using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>Flat shapes in one colour. The scenes are made of nothing else.</summary>
internal static class Flat
{
    private static readonly Dictionary<(Rgb, byte), Brush> Brushes = [];
    private static readonly Dictionary<int, Geometry> Numbers = [];

    public static Brush Of(Rgb colour, double opacity = 1)
    {
        var key = (colour, (byte)Math.Round(255 * Math.Clamp(opacity, 0, 1)));
        if (Brushes.TryGetValue(key, out var brush)) return brush;
        if (Brushes.Count > 1000) Brushes.Clear(); // some colours change all the time
        brush = new SolidColorBrush(Color.FromArgb(key.Item2, colour.R, colour.G, colour.B));
        brush.Freeze();
        return Brushes[key] = brush;
    }

    public static void Box(this DrawingContext d, Rgb colour, double x, double y, double width, double height, double round = 0, double opacity = 1)
    {
        if (width <= 0 || height <= 0) return;
        if (round > 0) d.DrawRoundedRectangle(Of(colour, opacity), null, new Rect(x, y, width, height), round, round);
        else d.DrawRectangle(Of(colour, opacity), null, new Rect(x, y, width, height));
    }

    public static void Dot(this DrawingContext d, Rgb colour, double x, double y, double wide, double high, double opacity = 1) =>
        d.DrawEllipse(Of(colour, opacity), null, new Point(x, y), wide, high);

    public static void Shape(this DrawingContext d, Rgb colour, double opacity, params ReadOnlySpan<Point> corners)
    {
        var shape = new StreamGeometry();
        using (var g = shape.Open())
        {
            g.BeginFigure(corners[0], isFilled: true, isClosed: true);
            foreach (var corner in corners[1..]) g.LineTo(corner, isStroked: false, isSmoothJoin: false);
        }
        shape.Freeze();
        d.DrawGeometry(Of(colour, opacity), null, shape);
    }

    /// <param name="x">Of its middle.</param>
    /// <param name="high">How high a digit is.</param>
    public static void Number(this DrawingContext d, Rgb colour, int number, double x, double y, double high, double opacity = 1)
    {
        d.PushTransform(new MatrixTransform(high, 0, 0, high, x, y));
        d.DrawGeometry(Of(colour, opacity), null, NumberShape(number));
        d.Pop();
    }

    /// <summary>With digits that are 1 high, and its middle at 0.</summary>
    public static Geometry NumberShape(int number)
    {
        if (Numbers.TryGetValue(number, out var known)) return known;
        var face = new Typeface((FontFamily)Application.Current.FindResource("Display"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.SemiCondensed);
        Geometry Outline(string text) => new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 100, System.Windows.Media.Brushes.Black, 1).BuildGeometry(new Point());

        var digit = Outline("1").Bounds; // a flat one. Round ones are a little higher
        var bounds = Outline(number.ToString(CultureInfo.InvariantCulture));
        var shape = Geometry.Combine(bounds, Geometry.Empty, GeometryCombineMode.Union, new MatrixTransform(
            1 / digit.Height, 0, 0, 1 / digit.Height, -(bounds.Bounds.X + bounds.Bounds.Width / 2) / digit.Height, -(digit.Y + digit.Height / 2) / digit.Height));
        shape.Freeze();
        return Numbers[number] = shape;
    }
}
