using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>
/// The colours and sizes that are not always the same. Everything that is lit has the light of this time of day, and people
/// can choose a contrast theme or larger letters in Windows. All other colours are in Theme.xaml.
/// </summary>
internal static class Look
{
    // What the colours in Theme.xaml become while a contrast theme is on.
    private static readonly string[]
        Backs = ["Room", "Slat", "SlatShade", "Rail", "RailShade"], Lines = ["Chalk", "Haze", "Outline", "Edge", "Seam", "Frame"],
        Lit = ["Light", "Picked"], OnLit = ["OnLight", "OnPicked"];
    private static Dictionary<string, object>? _usual; // and what they are in it

    // Tests answer these themselves, so that their pictures always look the same.
    public static Func<DateTime> AskTime { get; set; } = () => DateTime.Now;
    public static Func<ContrastTheme?> AskContrast { get; set; } = ContrastTheme.FromWindows;
    public static Func<double> AskTextScale { get; set; } = () => new global::Windows.UI.ViewManagement.UISettings().TextScaleFactor;
    public static Func<Size> AskScreen { get; set; } = () => SystemParameters.WorkArea.Size;

    /// <summary>The contrast theme that is on, or null.</summary>
    public static ContrastTheme? Contrast { get; private set; }

    /// <summary>How much larger the letters should be: Settings > Accessibility > Text size. 1 to 2.25.</summary>
    public static double TextScale { get; private set; } = 1;

    /// <summary>What shines through a blind.</summary>
    public static Daylight Daylight
    {
        get
        {
            if (Contrast is not { } theme) return Daylight.At(TimeOnly.FromDateTime(AskTime()));
            var text = new Rgb(theme.Text.R, theme.Text.G, theme.Text.B);
            return new(text, text);
        }
    }

    /// <summary>Finds out how everything should look now. Every window does that before it opens.</summary>
    public static void Update()
    {
        (Contrast, TextScale) = (AskContrast(), Math.Clamp(AskTextScale(), 1, 2.25));
        var resources = Application.Current.Resources;
        _usual ??= ((string[])[.. Backs, .. Lines, .. Lit, .. OnLit]).ToDictionary(key => key, key => resources[key]);
        if (Contrast is { } theme)
        {
            foreach (string key in Backs) resources[key] = Brush(theme.Back);
            foreach (string key in Lines) resources[key] = Brush(theme.Text);
            foreach (string key in Lit) resources[key] = Brush(theme.Picked);
            foreach (string key in OnLit) resources[key] = Brush(theme.OnPicked);
            return;
        }
        foreach (var (key, brush) in _usual) resources[key] = brush;
        var light = Daylight.Middle;
        resources["Light"] = Brush(Color.FromRgb(light.R, light.G, light.B));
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

    private static SolidColorBrush Brush(Color colour)
    {
        var brush = new SolidColorBrush(colour);
        brush.Freeze();
        return brush;
    }
}
