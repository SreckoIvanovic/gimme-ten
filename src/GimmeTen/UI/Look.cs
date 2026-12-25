using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>The one colour that changes: everything that is lit has the light of this time of day. The others are in Theme.xaml.</summary>
internal static class Look
{
    /// <summary>What time it is outside. Tests set it, so that their pictures always look the same.</summary>
    public static Func<DateTime> Clock { get; set; } = () => DateTime.Now;

    public static Daylight Daylight => Daylight.At(TimeOnly.FromDateTime(Clock()));

    /// <summary>Gives the buttons and switches the light of this hour. Every window asks for it when it opens.</summary>
    public static void Update() => Application.Current.Resources["Light"] = Brush(Daylight.Middle);

    public static Brush Named(string key) => (Brush)Application.Current.FindResource(key);

    public static Color Colour(string key) => ((SolidColorBrush)Named(key)).Color;

    public static SolidColorBrush Brush(Rgb c)
    {
        var brush = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        brush.Freeze();
        return brush;
    }
}
