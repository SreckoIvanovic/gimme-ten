using System.Windows;

namespace GimmeTen.UI;

/// <summary>Whether things may slide and bounce. Windows has a switch for it: Settings > Accessibility > Visual effects.</summary>
internal static class Motion
{
    /// <summary>For trying out how the app looks without animations.</summary>
    public static bool ForcedOff { get; set; }

    public static bool On => !ForcedOff && SystemParameters.ClientAreaAnimation;
}
