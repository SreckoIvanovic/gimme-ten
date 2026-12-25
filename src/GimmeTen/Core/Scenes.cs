namespace GimmeTen;

/// <summary>
/// What covers the screen during a break, and how it does what the person does. The counting, the camera, the schedule and the
/// way out are the same in all of them.
/// </summary>
/// <param name="Name">For people, and for the settings file.</param>
/// <param name="About">A few words that also say it to those who can't see it.</param>
public sealed record Scene(string Name, string About)
{
    /// <summary>The colours that belong to it, for the windows and the card as well. The blind has none, because it comes in all of the <see cref="Themes"/>.</summary>
    public Theme? Theme { get; init; }

    /// <summary>How it begins. The card says in how many seconds.</summary>
    public required string Begins { get; init; }

    /// <summary>What to do without a camera. Then it moves by itself, and the person follows.</summary>
    public required string Follow { get; init; }
}

public static class Scenes
{
    public static readonly Scene Blind = new("Blind", "A blind, and the number is the light behind it") { Begins = "The blind comes down", Follow = "Squat along with the number." };

    /// <summary>In the order in which they are offered.</summary>
    public static IReadOnlyList<Scene> All { get; } = [Blind];

    /// <summary>The usual one for a name that nobody knows: it was mistyped in the settings file, or comes from a newer version.</summary>
    public static Scene Named(string name) => All.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? Blind;
}
