namespace GimmeTen;

/// <summary>How a blind is made, and with it the shape of its slots.</summary>
public enum Weave
{
    /// <summary>Long and round at both ends, where a slat hooks into the next one.</summary>
    Slots,
    /// <summary>Round, in a flat sheet.</summary>
    Holes,
    /// <summary>With eight points.</summary>
    Stars,
    /// <summary>From one side of the window to the other, with cords that hold the slats.</summary>
    Lines,
    /// <summary>Paper between thin bars of wood.</summary>
    Panes,
    /// <summary>Three thin ones for every row, between reeds that are held by a thread.</summary>
    Reeds,
    /// <summary>High diamonds between thin bars that cross each other.</summary>
    Lattice,
    /// <summary>With five petals.</summary>
    Blossoms,
    /// <summary>For contrast themes: no shade at all, and so little of the slats that a number is made of thick bars.</summary>
    Bars,
}

/// <summary>
/// One piece of a blind as a picture with holes. The whole blind is this again and again: blue, green, red and opacity of every
/// pixel, the colours already multiplied by the opacity.
/// </summary>
/// <param name="Columns">Slots next to each other.</param>
/// <param name="Rows">Slats on top of each other.</param>
public sealed record WeavePiece(int Columns, int Rows, byte[] Pixels)
{
    public static WeavePiece Of(BlindGrid grid, Rgb slat)
    {
        double pitch = grid.Pitch, gap = grid.Gap;
        int line = Math.Max(1, grid.Pitch / 34);
        var (columns, rows) = grid.Weave switch
        {
            Weave.Holes or Weave.Lattice or Weave.Blossoms => (1, 2), // every other row is moved by half a slot
            Weave.Lines => (9, 1),
            Weave.Reeds => (7, 4),
            _ => (1, 1),
        };
        Func<double, double, (double Distance, double Shade)> look = grid.Weave switch
        {
            Weave.Slots => Slots,
            Weave.Holes => (x, y) => Sheet(x, y, (dx, dy) => Math.Sqrt(dx * dx + dy * dy) - 0.30 * pitch),
            Weave.Stars => (x, y) => Sheet(x, y, Star),
            Weave.Lattice => (x, y) => Sheet(x, y, Diamond),
            Weave.Blossoms => (x, y) => Sheet(x, y, Blossom),
            Weave.Lines => Lines,
            Weave.Panes => Panes,
            Weave.Reeds => Reeds,
            _ => (_, y) => (Math.Abs(y - pitch / 2) - 0.36 * pitch, 1),
        };

        int width = columns * grid.Gap, height = rows * grid.Pitch;
        var pixels = new byte[width * height * 4];
        for (int y = 0, i = 0; y < height; y++)
            for (int x = 0; x < width; x++, i += 4)
            {
                var (distance, shade) = look(x + 0.5, y + 0.5);
                double solid = Math.Clamp(distance + 0.5, 0, 1);
                pixels[i] = (byte)(Math.Min(255, slat.B * shade) * solid);
                pixels[i + 1] = (byte)(Math.Min(255, slat.G * shade) * solid);
                pixels[i + 2] = (byte)(Math.Min(255, slat.R * shade) * solid);
                pixels[i + 3] = (byte)(255 * solid);
            }
        return new(columns, rows, pixels);

        // Each of these says for one point how far it is from the edge of the nearest hole (less than 0: in it), and how much
        // light from the room falls on the slat there.

        (double, double) Slots(double x, double y)
        {
            double joint = 0.35 * pitch, body = pitch - joint, r = 0.1075 * pitch;
            double dx = Math.Max(0, Math.Abs(x - gap / 2) - (0.39 * gap - r)), dy = y - body - joint / 2;
            double shade = y < line ? 1.34 : y < body ? 1.10 - 0.24 * y / body : 0.72; // it is round, and lit from above
            return (Math.Sqrt(dx * dx + dy * dy) - r, shade);
        }

        (double, double) Lines(double x, double y)
        {
            double body = pitch - Math.Round(0.27 * pitch), cord = Math.Abs(x - 4.5 * gap) - 0.12 * gap;
            if (Math.Abs(cord) < line) return (1, y < body ? 2.0 : 1.3);
            double shine = (y / body - 0.24) / 0.17;
            return (body - y, 0.80 + 0.95 * Math.Exp(-shine * shine));
        }

        (double, double) Panes(double x, double y)
        {
            double bar = Math.Max(1, Math.Round(0.075 * pitch)), inside = Math.Min(Math.Min(x - bar, y - bar), Math.Min(gap - x, pitch - y));
            // The paper is glued to the bars from behind, so there is a little of their shadow on it.
            return (inside <= 0 ? 1 : 0.14 * Math.Max(0, 1 - inside / (0.2 * pitch)) - 0.5, y < bar ? 1.15 : 0.9);
        }

        (double, double) Reeds(double x, double y)
        {
            double third = pitch / 3, slit = Math.Max(1, Math.Round(0.11 * pitch));
            int reed = (int)(y / third);
            double top = Math.Round(reed * third), end = Math.Round((reed + 1) * third) - slit;
            if (y < top) (reed, top, end) = (reed - 1, Math.Round((reed - 1) * third), top - slit);
            double t = (y - top) / (end - top), grain = 1 + 0.06 * Math.Sin(reed * 2.4 + 1);
            double thread = x - 3.5 * gap;
            if (Math.Abs(thread) < 2 * line && (thread < 0) == (reed % 2 == 0)) return (1, 0.62);
            return (end - y, grain * (1.08 - 0.30 * t * t));
        }

        double Star(double dx, double dy)
        {
            double size = 0.29 * pitch;
            return Math.Min(Math.Max(Math.Abs(dx), Math.Abs(dy)), (Math.Abs(dx) + Math.Abs(dy)) / Math.Sqrt(2)) - size;
        }

        double Diamond(double dx, double dy)
        {
            double a = 0.44 * gap, b = 0.72 * pitch;
            return (Math.Abs(dx) / a + Math.Abs(dy) / b - 1) / Math.Sqrt(1 / (a * a) + 1 / (b * b));
        }

        double Blossom(double dx, double dy)
        {
            double nearest = Math.Sqrt(dx * dx + dy * dy) - 0.18 * pitch;
            for (int petal = 0; petal < 5; petal++)
            {
                var (sin, cos) = Math.SinCos(petal * 2 * Math.PI / 5);
                nearest = Math.Min(nearest, Math.Sqrt(Math.Pow(dx - 0.27 * pitch * sin, 2) + Math.Pow(dy + 0.27 * pitch * cos, 2)) - 0.18 * pitch);
            }
            return nearest;
        }

        // Holes punched into a flat sheet, every other row moved by half a slot. They may reach between those of the next row.
        // The thickness of the sheet can be seen at their edges: bright below, dark above.
        (double, double) Sheet(double x, double y, Func<double, double, double> hole)
        {
            double nearest = double.MaxValue, below = 0;
            for (int row = (int)(y / pitch) - 1, i = 0; i < 3; row++, i++)
            {
                double dy = y - (row + 0.5) * pitch, dx = x % gap - (row % 2 == 0 ? gap / 2 : 0);
                if (dx > gap / 2) dx -= gap;
                double distance = hole(dx, row % 2 == 0 ? dy : -dy);
                if (distance < nearest) (nearest, below) = (distance, dy);
            }
            double edge = Math.Max(0, 1 - Math.Max(0, nearest) / (2.5 * line));
            return (nearest, 1 + 0.3 * edge * Math.Clamp(below / (0.3 * pitch), -1, 1));
        }
    }
}
