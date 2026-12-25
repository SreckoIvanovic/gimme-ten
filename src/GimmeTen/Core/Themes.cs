namespace GimmeTen;

/// <summary>
/// One look of the app. Each is another kind of blind on another window: what it is made of, the shape of its holes, and what
/// shines through them.
/// </summary>
/// <param name="Name">For people, and for the settings file.</param>
/// <param name="About">A few words that also say it to those who can't see it.</param>
public sealed record Theme(string Name, string About, Weave Weave, Sky Sky)
{
    /// <summary>What the blind and everything else is made of.</summary>
    public required Rgb Slat { get; init; }
    /// <summary>The same as part of a window, where light falls on it from above.</summary>
    public required (Rgb High, Rgb Low) SlatShade { get; init; }
    public required Rgb Rail { get; init; }
    public required Rgb RailHigh { get; init; }
    /// <summary>Where nothing shines through: empty slots, and the seams between two slats.</summary>
    public required Rgb Room { get; init; }
    /// <summary>The empty slots of a <c>SlotRow</c>. They count something, so they have to be seen better than all the others.</summary>
    public Rgb Empty { get => _empty ?? Room; init => _empty = value; }
    private readonly Rgb? _empty;
    /// <summary>Letters.</summary>
    public required Rgb Chalk { get; init; }
    /// <summary>Letters that matter less.</summary>
    public required Rgb Haze { get; init; }
    public required Rgb Outline { get; init; }
    /// <summary>Letters on something that is lit.</summary>
    public required Rgb OnLight { get; init; }
    /// <summary>Behind the entry of a list that the mouse is on.</summary>
    public required Rgb Picked { get; init; }
    /// <summary>The two lines on the camera picture, usual and lit. They have to be seen in a dark room as well.</summary>
    public (Rgb Usual, Rgb Lit)? Marks { get; init; }
    /// <summary>How much of the light falls on the slats around a slot.</summary>
    public double Spill { get; init; } = 0.15;

    /// <summary>Dark letters on a bright blind. The light is what is outside, and that is darker then.</summary>
    public bool IsBright => Slat.Luminance > Chalk.Luminance;
}

public static class Themes
{
    /// <summary>A metal shutter. The light has the colour it has outside: pink in the morning, white at noon, orange in the evening and blue like the moon at night.</summary>
    public static readonly Theme Shutter = new("Shutter", "Dark metal with the light of day behind it", Weave.Slots, new Sky(
        Night: new(0xDFE8FB, 0xADC4EF), Dawn: new(0xFFE6D6, 0xFFBDA0), Day: new(0xFFF1D0, 0xFFD58C), Noon: new(0xFFFBF0, 0xFFEBC4), Dusk: new(0xFFDCB4, 0xFFA46C)))
    {
        Slat = 0x1C292E, SlatShade = (0x213137, 0x1A262B), Rail = 0x2A3B41, RailHigh = 0x37494F, Room = 0x0A1013,
        Chalk = 0xEEF3F1, Haze = 0xA5B7BB, Outline = 0x8CA1A7, OnLight = 0x14191B, Picked = 0x3A4F57,
    };

    /// <summary>Perforated metal under water.</summary>
    public static readonly Theme Lagoon = new("Lagoon", "Deep teal with round holes and water behind them", Weave.Holes, new Sky(
        Night: new(0xC3DBFF, 0x86B4FF), Dawn: new(0xFFE3D6, 0x9BE8DC), Day: new(0xDDFFF4, 0x74E8D6), Noon: new(0xF0FFFA, 0x9CF5E4), Dusk: new(0xFFD3AE, 0x7FD9D2)))
    {
        Slat = 0x0B414C, SlatShade = (0x0E4B57, 0x0A3C46), Rail = 0x0F4C5A, RailHigh = 0x155969, Room = 0x072E37, Empty = 0x041A20,
        Chalk = 0xECFBF8, Haze = 0xA3D0D1, Outline = 0x78B2B6, OnLight = 0x05211F, Picked = 0x1C6B7C,
    };

    /// <summary>A carved screen in a blue courtyard, with a brass lantern behind it.</summary>
    public static readonly Theme Riad = new("Riad", "Deep blue with stars and a brass lantern behind them", Weave.Stars, new Sky(
        Night: new(0xFFDC94, 0xF2A13A), Dawn: new(0xFFE3BE, 0xFFB57E), Day: new(0xFFEDB8, 0xF8C250), Noon: new(0xFFF4D2, 0xFBD36E), Dusk: new(0xFFD79A, 0xF8984A)))
    {
        Slat = 0x262E78, SlatShade = (0x2C3587, 0x232A70), Rail = 0x333C94, RailHigh = 0x3C46A3, Room = 0x1B215A, Empty = 0x0F1340,
        Chalk = 0xF6F1E4, Haze = 0xBFC3E8, Outline = 0x959CDA, OnLight = 0x1D1706, Picked = 0x4650B0,
    };

    /// <summary>Black lacquer, and the sign across the street. It is on all day.</summary>
    public static readonly Theme Neon = new("Neon", "Black lacquer with a neon sign across the street", Weave.Lines, new Sky(new Daylight(0xFF9AD0, 0xFF6A5C)))
    {
        Slat = 0x24142B, SlatShade = (0x2C1935, 0x211227), Rail = 0x3A2145, RailHigh = 0x492B57, Room = 0x0B050F,
        Chalk = 0xFBEFFA, Haze = 0xC6ABCC, Outline = 0xA07FAA, OnLight = 0x1D0A16, Picked = 0x543363, Spill = 0.24,
    };

    /// <summary>Paper in a wooden frame. At night there is a lamp behind it.</summary>
    public static readonly Theme Shoji = new("Shoji", "Paper in a dark wooden frame", Weave.Panes, new Sky(
        Night: new(0xFFE6BC, 0xFFC684), Dawn: new(0xFFEBE0, 0xFFCDB4), Day: new(0xFFF5E2, 0xFFE2B6), Noon: new(0xFFFBF3, 0xFFF1DA), Dusk: new(0xFFDEB2, 0xFFB674)))
    {
        Slat = 0x2B1F18, SlatShade = (0x34261D, 0x281D16), Rail = 0x241A14, RailHigh = 0x32251C, Room = 0x40372F, Empty = 0x5A4D41,
        Chalk = 0xFBF3E6, Haze = 0xCDBFAC, Outline = 0xA8947E, OnLight = 0x22170F, Picked = 0x57412F,
    };

    /// <summary>Straw-coloured reeds in front of a garden.</summary>
    public static readonly Theme Reed = new("Reed", "Pale reeds with a garden behind them", Weave.Reeds, new Sky(
        Night: new(0x1D3F3C, 0x122E30), Dawn: new(0x4C5719, 0x33491B), Day: new(0x28581F, 0x18431D), Noon: new(0x2C6020, 0x1C4A1D), Dusk: new(0x66420F, 0x434116)))
    {
        Slat = 0xE4D6AC, SlatShade = (0xECE0BC, 0xDFD0A3), Rail = 0xD6C592, RailHigh = 0xE0D1A3, Room = 0xC8B684, Empty = 0xA8945C,
        Chalk = 0x141D0C, Haze = 0x43421F, Outline = 0x665E30, OnLight = 0xFBF6E0, Picked = 0xBFAA6C, Marks = (0xFFFBEA, 0xC9F08E), Spill = 0.46,
    };

    /// <summary>In a garden, with the sky behind it.</summary>
    public static readonly Theme Trellis = new("Trellis", "A white lattice with the blue sky behind it", Weave.Lattice, new Sky(
        Night: new(0x16225A, 0x0E1740), Dawn: new(0x4F4AA6, 0xA83F68), Day: new(0x1D4CB0, 0x2B66C9), Noon: new(0x1F56C2, 0x2F6DD0), Dusk: new(0x4A3690, 0xA8442F)))
    {
        Slat = 0xEDF0F4, SlatShade = (0xF7F9FB, 0xE7EBF0), Rail = 0xD6DDE6, RailHigh = 0xE4E9EF, Room = 0xDAE0E8, Empty = 0xAEBBCB,
        Chalk = 0x11203B, Haze = 0x46556F, Outline = 0x6F7E96, OnLight = 0xFFFFFF, Picked = 0xBFD0EA, Marks = (0xFFFFFF, 0x9CC5FF), Spill = 0.34,
    };

    /// <summary>Petals.</summary>
    public static readonly Theme Blossom = new("Blossom", "Pale pink with holes like cherry blossoms", Weave.Blossoms, new Sky(
        Night: new(0x5A2062, 0x40174F), Dawn: new(0xA63A6B, 0xB83A44), Day: new(0xB01F55, 0x94174B), Noon: new(0xBA2259, 0xA31C50), Dusk: new(0x8E2C6C, 0xB03A34)))
    {
        Slat = 0xF5DDE3, SlatShade = (0xFAE8EC, 0xF1D4DB), Rail = 0xEBC4CE, RailHigh = 0xF2D3DA, Room = 0xEDCBD4, Empty = 0xCC93A4,
        Chalk = 0x3A0F21, Haze = 0x74364D, Outline = 0x9C5A71, OnLight = 0xFFF6F8, Picked = 0xE3B0BE, Marks = (0xFFF8FA, 0xFFA9C6), Spill = 0.40,
    };

    /// <summary>In the order in which they are offered.</summary>
    public static IReadOnlyList<Theme> All { get; } = [Shutter, Lagoon, Riad, Neon, Shoji, Reed, Trellis, Blossom];

    /// <summary>The usual one for a name that nobody knows: it was mistyped in the settings file, or comes from a newer version.</summary>
    public static Theme Named(string name) => All.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? Shutter;
}
