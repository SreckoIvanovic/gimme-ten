using System.Windows.Forms;
using System.Windows.Media;
using SystemColors = System.Drawing.SystemColors;

namespace GimmeTen.UI;

/// <summary>
/// The colours that somebody has chosen in Windows to see better: Settings > Accessibility > Contrast themes. While one is
/// on, the app uses no others.
/// </summary>
internal sealed record ContrastTheme(Color Back, Color Text, Color Picked, Color OnPicked)
{
    /// <summary>The one that is on at the moment, or null.</summary>
    public static ContrastTheme? FromWindows()
    {
        if (!SystemInformation.HighContrast) return null;
        return new(Of(SystemColors.Window), Of(SystemColors.WindowText), Of(SystemColors.Highlight), Of(SystemColors.HighlightText));

        static Color Of(System.Drawing.Color c) => Color.FromRgb(c.R, c.G, c.B);
    }
}
