using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>
/// Everything that is not always the same: the scene and the theme that somebody has chosen, the light of this time of day, and
/// the contrast theme and the larger letters that can be chosen in Windows.
/// </summary>
internal static class Look
{
    // Tests answer these themselves, so that their pictures always look the same.
    public static Func<Scene> AskScene { get; set; } = () => Scenes.Blind;
    public static Func<Theme> AskTheme { get; set; } = () => Themes.Shutter;
    public static Func<DateTime> AskTime { get; set; } = () => DateTime.Now;
    public static Func<ContrastTheme?> AskContrast { get; set; } = ContrastTheme.FromWindows;
    public static Func<double> AskTextScale { get; set; } = () => new global::Windows.UI.ViewManagement.UISettings().TextScaleFactor;
    public static Func<Size> AskScreen { get; set; } = () => SystemParameters.WorkArea.Size;

    /// <summary>The scene in use. With a contrast theme it is always the blind: four colours are enough for that one.</summary>
    public static Scene Scene { get; private set; } = Scenes.Blind;

    /// <summary>The theme in use: that of the scene, or the chosen one. A contrast theme takes its place.</summary>
    public static Theme Theme { get; private set; } = Themes.Shutter;

    /// <summary>The contrast theme that is on, or null.</summary>
    public static ContrastTheme? Contrast { get; private set; }

    /// <summary>How much larger the letters should be: Settings > Accessibility > Text size. 1 to 2.25.</summary>
    public static double TextScale { get; private set; } = 1;

    /// <summary>The colours in Styles.xaml have changed. What is drawn in code has to be drawn again.</summary>
    public static event Action? Updated;

    /// <summary>Finds out how everything should look now. Every window does that before it opens.</summary>
    public static void Update()
    {
        (Contrast, TextScale) = (AskContrast(), Math.Clamp(AskTextScale(), 1, 2.25));
        Scene = Contrast == null ? AskScene() : Scenes.Blind;
        Theme = Scene.Theme ?? AskTheme();
        var resources = Application.Current.Resources;
        foreach (var (key, brush) in Brushes(Theme)) resources[key] = brush;
        Updated?.Invoke();
    }

    /// <summary>What shines through a blind.</summary>
    public static Daylight Daylight(Theme theme) =>
        Contrast is { } c ? new(Of(c.Text), Of(c.Text)) : theme.Sky.At(TimeOnly.FromDateTime(AskTime()));

    /// <summary>All colours of a theme, under the names that Styles.xaml has for them.</summary>
    public static Dictionary<string, Brush> Brushes(Theme theme)
    {
        if (Contrast is { } c)
        {
            var (back, text, picked, onPicked) = (Solid(c.Back), Solid(c.Text), Solid(c.Picked), Solid(c.OnPicked));
            return new()
            {
                ["Room"] = back, ["Empty"] = back, ["Slat"] = back, ["SlatShade"] = back, ["Rail"] = back, ["RailShade"] = back,
                ["Chalk"] = text, ["Haze"] = text, ["Outline"] = text, ["Edge"] = text, ["Seam"] = text, ["Frame"] = text, ["Mark"] = text,
                ["Light"] = picked, ["Picked"] = picked, ["LitMark"] = picked, ["OnLight"] = onPicked, ["OnPicked"] = onPicked,
            };
        }
        var light = Daylight(theme).Middle;
        var marks = theme.Marks ?? (theme.Chalk, light);
        return new()
        {
            ["Room"] = Solid(Of(theme.Room)),
            ["Empty"] = Solid(Of(theme.Empty)),
            ["Slat"] = Solid(Of(theme.Slat)),
            ["SlatShade"] = Shade(theme.SlatShade.High, theme.SlatShade.Low),
            ["Rail"] = Solid(Of(theme.Rail)),
            ["RailShade"] = Shade(theme.RailHigh, theme.Rail),
            ["Chalk"] = Solid(Of(theme.Chalk)),
            ["Haze"] = Solid(Of(theme.Haze)),
            ["Outline"] = Solid(Of(theme.Outline)),
            ["Edge"] = Solid(Color.FromArgb((byte)(theme.IsBright ? 0xB0 : 0x22), 0xFF, 0xFF, 0xFF)),   // where light falls on a slat
            ["Seam"] = Solid(Color.FromArgb((byte)(theme.IsBright ? 0x30 : 0x90), 0, 0, 0)),            // the shadow of the rail
            ["Frame"] = System.Windows.Media.Brushes.Transparent,                                       // around the card, only contrast themes need it
            ["Mark"] = Solid(Of(marks.Usual)),
            ["LitMark"] = Solid(Of(marks.Lit)),
            ["Light"] = Solid(Of(light)),
            ["OnLight"] = Solid(Of(theme.OnLight)),
            ["Picked"] = Solid(Of(theme.Picked)),
            ["OnPicked"] = Solid(Of(theme.Chalk)),
        };
    }

    /// <summary>
    /// Makes a window as large as its letters have to be, but not larger than the screen. What is too high then can be
    /// scrolled.
    /// </summary>
    /// <param name="content">Has a width of its own. The window follows it.</param>
    /// <returns>How much larger it is than usual.</returns>
    public static double Grow(Window window, FrameworkElement content)
    {
        var screen = AskScreen();
        double scale = Math.Clamp(screen.Width / content.Width, 1, TextScale);
        content.LayoutTransform = new ScaleTransform(scale, scale);
        window.MaxHeight = screen.Height;
        return scale;
    }

    public static Brush Named(string key) => (Brush)Application.Current.FindResource(key);

    public static Color Colour(string key) => ((SolidColorBrush)Named(key)).Color;

    public static Color Of(Rgb c) => Color.FromRgb(c.R, c.G, c.B);
    public static Rgb Of(Color c) => new(c.R, c.G, c.B);

    private static SolidColorBrush Solid(Color colour)
    {
        var brush = new SolidColorBrush(colour);
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush Shade(Rgb high, Rgb low)
    {
        var brush = new LinearGradientBrush(Of(high), Of(low), 90);
        brush.Freeze();
        return brush;
    }
}
