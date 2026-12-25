using System.Windows;

namespace GimmeTen.Services;

/// <summary>What a break has to cover.</summary>
internal static class Screens
{
    /// <summary>For development on a computer with only one: each half counts as a screen of its own.</summary>
    public static bool Halved { get; set; }

    /// <summary>In real pixels. The main one comes first.</summary>
    public static IReadOnlyList<Int32Rect> All
    {
        get
        {
            var all = System.Windows.Forms.Screen.AllScreens.OrderBy(s => s.Primary ? 0 : 1).Select(s => new Int32Rect(s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height));
            return [.. Halved ? all.SelectMany(Halves) : all];
        }
    }

    internal static Int32Rect[] Halves(Int32Rect all)
    {
        int half = all.Width / 2;
        return [all with { Width = half }, all with { X = all.X + half, Width = all.Width - half }];
    }

    /// <summary>
    /// A blind starts out above its screen and slides down from there. If another screen is up there, it would slide across that one.
    /// </summary>
    internal static bool IsFreeAbove(Int32Rect screen, IEnumerable<Int32Rect> all) => !all.Any(other =>
        other.X < screen.X + screen.Width && screen.X < other.X + other.Width && other.Y < screen.Y && screen.Y - screen.Height < other.Y + other.Height);
}
