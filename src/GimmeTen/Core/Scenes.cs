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

    /// <summary>Graphite, and the lamps above the doors.</summary>
    public static readonly Scene Lift = new("Lift", "A lift, one floor up for every squat")
    {
        Begins = "The doors close", Follow = "Squat along with the lift.",
        Theme = new("Lift", "Graphite and the lamps of a lift", Weave.Slots, new Sky(new Daylight(0xFFD873, 0xF2B632)))
        {
            Slat = 0x20292F, SlatShade = (0x273138, 0x1D262B), Rail = 0x2C373E, RailHigh = 0x3D4A52, Room = 0x0F1417, Empty = 0x46525A,
            Chalk = 0xF7F3E8, Haze = 0xB9BDB8, Outline = 0x8F999C, OnLight = 0x1D1605, Picked = 0x42505A,
        },
    };

    /// <summary>The colours of an evening at the sea.</summary>
    public static readonly Scene Sun = new("Sun", "The sun, setting and rising again with you")
    {
        Begins = "The sun sets", Follow = "Squat along with the sun.",
        Theme = new("Sun", "Dusk at the sea", Weave.Slots, new Sky(new Daylight(0xFFCB78, 0xFF9E57)))
        {
            Slat = 0x2A2249, SlatShade = (0x312853, 0x261E42), Rail = 0x3A2F62, RailHigh = 0x44386F, Room = 0x140F29, Empty = 0x5F7191,
            Chalk = 0xFFF6E9, Haze = 0xC6BFDB, Outline = 0xA096BA, OnLight = 0x2A1206, Picked = 0x54478A,
        },
    };

    /// <summary>A pale wall, and rubber as red as it gets.</summary>
    public static readonly Scene Balloon = new("Balloon", "A balloon, and you are the pump until it bursts")
    {
        Begins = "The balloon needs you", Follow = "Squat along with the pump.",
        Theme = new("Balloon", "Pale green and a red balloon", Weave.Slots, new Sky(new Daylight(0xCF3427, 0xC0291E)))
        {
            Slat = 0xD6ECE7, SlatShade = (0xE2F3EF, 0xCDE6E0), Rail = 0xBCDDD6, RailHigh = 0xCDE7E1, Room = 0xB4D6CF, Empty = 0x7FAFA6,
            Chalk = 0x10302F, Haze = 0x365754, Outline = 0x4F736E, OnLight = 0xFFFFFF, Picked = 0xA6D2C9, Marks = (0xFFFFFF, 0xFFD45E), Spill = 0.4,
        },
    };

    /// <summary>Red rock in the evening.</summary>
    public static readonly Scene Bridges = new("Bridges", "The roof of a train, and a low bridge for every squat")
    {
        Begins = "The train leaves", Follow = "Squat under every bridge.",
        Theme = new("Bridges", "Red rock and warm light", Weave.Slots, new Sky(new Daylight(0xFFDC98, 0xF7B95E)))
        {
            Slat = 0x5F2E20, SlatShade = (0x693625, 0x58291C), Rail = 0x713B29, RailHigh = 0x7A4330, Room = 0x33170F, Empty = 0x9A6A52,
            Chalk = 0xFFF3DF, Haze = 0xE2C7AC, Outline = 0xC99F82, OnLight = 0x2B1208, Picked = 0x8F523B,
        },
    };

    /// <summary>In the order in which they are offered.</summary>
    public static IReadOnlyList<Scene> All { get; } = [Blind, Lift, Sun, Balloon, Bridges];

    /// <summary>The usual one for a name that nobody knows: it was mistyped in the settings file, or comes from a newer version.</summary>
    public static Scene Named(string name) => All.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? Blind;
}
