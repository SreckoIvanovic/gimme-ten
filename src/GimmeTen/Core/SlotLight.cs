namespace GimmeTen;

/// <summary>How much light comes through each slot of a blind, 0 to 1.</summary>
/// <param name="parts">More than one: every slot is lit in parts next to each other, for sharper edges.</param>
public sealed class SlotLight(int rows, int slots, int parts = 1)
{
    private const double SoftRows = 5;

    private readonly int columns = slots * parts;
    private readonly double[] _light = new double[rows * slots * parts];

    public int Rows => rows;
    /// <summary>As many as there are slots, or parts of them.</summary>
    public int Columns => columns;
    public double this[int row, int column] => _light[row * columns + column];

    public void Clear() => Array.Clear(_light);

    /// <summary>
    /// Opens the slots from the top down to a part of the height. A real blind does the same: when it is pulled up, the
    /// upper slats come apart first, and when it is let down, the lower ones close first.
    /// </summary>
    public void Open(double part, double light)
    {
        for (int r = 0; r < rows; r++)
        {
            double open = light * Math.Clamp((part * (rows + SoftRows) - r) / SoftRows, 0, 1);
            if (open > 0) for (int c = 0; c < columns; c++) Raise(r, c, open);
        }
    }

    /// <summary>All slots of an area.</summary>
    public void Fill(Cells area, double light)
    {
        for (int r = area.Row; r < area.Row + area.Rows; r++)
            for (int c = area.Column * parts; c < (area.Column + area.Columns) * parts; c++) Raise(r, c, light);
    }

    /// <summary>The slots all around an area, like light around the edges of a picture.</summary>
    public void Surround(Cells area, double light)
    {
        int bottom = area.Row + area.Rows, left = area.Column * parts, right = left + area.Columns * parts;
        for (int r = area.Row - 1; r <= bottom; r++)
            for (int c = left - parts; c < right + parts; c++)
                if (r == area.Row - 1 || r == bottom || c < left || c >= right) Raise(r, c, light);
    }

    /// <summary>Adds light in the form of a stencil that stands on the rail.</summary>
    /// <param name="middle">Of the stencil, in slots from the left.</param>
    public void Shine(Stencil stencil, double middle, double high, double wide, double light)
    {
        if (light <= 0 || high <= 0 || wide <= 0) return;
        wide *= parts;
        double left = middle * parts - wide / 2, top = rows - high;
        for (int r = Math.Max(0, (int)Math.Floor(top)); r < rows; r++)
            for (int c = Math.Max(0, (int)Math.Floor(left)); c < Math.Min(columns, left + wide); c++)
            {
                double covered = stencil.Covers((c - left) / wide, (r - top) / high, (c + 1 - left) / wide, (r + 1 - top) / high);
                // Clearly more or clearly less than half of a slot, so that the edges stay crisp.
                double t = Math.Clamp((covered - 0.22) / 0.56, 0, 1);
                int i = r * columns + c;
                _light[i] = Math.Min(1, _light[i] + light * t * t * (3 - 2 * t));
            }
    }

    private void Raise(int row, int column, double light)
    {
        if (row < 0 || column < 0 || row >= rows || column >= columns) return;
        int i = row * columns + column;
        _light[i] = Math.Max(_light[i], light);
    }
}

/// <summary>A shape that knows how much of any rectangle it covers. Its own rectangle goes from 0 to 1 in both directions.</summary>
public sealed class Stencil
{
    private readonly int _width, _height;
    private readonly double[] _sums; // of everything above and to the left

    /// <param name="opacity">One byte per pixel, row by row.</param>
    public Stencil(byte[] opacity, int width, int height)
    {
        (_width, _height, _sums) = (width, height, new double[(width + 1) * (height + 1)]);
        for (int y = 0; y < height; y++)
        {
            double row = 0;
            for (int x = 0; x < width; x++)
            {
                row += opacity[y * width + x] / 255.0;
                _sums[(y + 1) * (width + 1) + x + 1] = _sums[y * (width + 1) + x + 1] + row;
            }
        }
    }

    /// <summary>Width by height.</summary>
    public double Aspect => (double)_width / _height;

    public double Covers(double left, double top, double right, double bottom)
    {
        int l = (int)Math.Round(left * _width), r = (int)Math.Round(right * _width), t = (int)Math.Round(top * _height), b = (int)Math.Round(bottom * _height);
        double all = (r - l) * (double)(b - t); // of the whole pixels, or neighbours of the same size would seem to differ
        double Sum(int x, int y) => _sums[Math.Clamp(y, 0, _height) * (_width + 1) + Math.Clamp(x, 0, _width)];
        return all <= 0 ? 0 : (Sum(r, b) - Sum(r, t) - Sum(l, b) + Sum(l, t)) / all;
    }
}
