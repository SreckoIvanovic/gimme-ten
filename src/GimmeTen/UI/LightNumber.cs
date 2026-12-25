using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GimmeTen.UI;

/// <summary>A number made of light. It stands on the rail of a blind and squats.</summary>
internal sealed class LightNumber
{
    private const double Lower = 0.42;      // how much of its height a full squat takes away
    private const double Wider = 0.08;
    private const double Changes = 0.12;    // seconds from one number to the next
    private const int StencilHeight = 240;

    private static readonly Dictionary<int, Stencil> Stencils = [];

    // Soft enough to hide that the camera is slower than the screen.
    private readonly Spring _depth = new(0) { Stiffness = 420, Damping = 34 };
    private int _number, _before;
    private double _changed = 1, _light;

    public int Number
    {
        get => _number;
        set { if (value != _number) (_before, _number, _changed) = (_number, value, 0); }
    }

    /// <summary>0 = standing, 1 = as low as a squat has to go.</summary>
    public double Depth { set => _depth.Target = Math.Clamp(value, -0.1, 1.15); }

    /// <summary>How bright it should be, 0 to 1.</summary>
    public double Light { get; set; }

    /// <summary>A little jump, because one more is done.</summary>
    public void Jump() => _depth.Velocity -= 5;

    public void Step(double dt)
    {
        _depth.Step(dt);
        _changed = Math.Min(1, _changed + dt / Changes);
        _light += (Light - _light) * (1 - Math.Exp(-dt * 12));
    }

    /// <summary>Without any movement.</summary>
    public void Snap()
    {
        _depth.Snap();
        (_changed, _light) = (1, Light);
    }

    /// <param name="middle">In slots from the left.</param>
    /// <param name="high">How many slats it is high while it stands.</param>
    /// <param name="wide">How many slots it may be wide.</param>
    public void Draw(SlotLight light, BlindGrid grid, double middle, double high, double wide)
    {
        if (_changed < 1) Draw(_before, 1 - _changed);
        Draw(_number, _changed);

        void Draw(int number, double part)
        {
            var stencil = StencilOf(number);
            double natural = Math.Min(stencil.Aspect * high * grid.Pitch / grid.Gap, wide);
            if (grid.Weave == Weave.Panes)
            {
                // Every pane is lit as a whole. A number that fills whole ones has clear edges.
                natural = Math.Round(natural);
                middle = Math.Round(middle - natural / 2) + natural / 2;
            }
            light.Shine(stencil, middle, high * (1 - Lower * _depth.Value), natural * (1 + Wider * _depth.Value), _light * part);
        }
    }

    private static Stencil StencilOf(int number)
    {
        if (Stencils.TryGetValue(number, out var known)) return known;
        var face = new Typeface((FontFamily)Application.Current.FindResource("Display"), FontStyles.Normal, FontWeights.Bold, FontStretches.Condensed);
        var text = new FormattedText(number.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 100, Brushes.White, 1);
        var shape = text.BuildGeometry(new Point());
        double scale = StencilHeight / shape.Bounds.Height;
        int width = (int)Math.Ceiling(shape.Bounds.Width * scale);

        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
            d.PushTransform(new MatrixTransform(scale, 0, 0, scale, -shape.Bounds.X * scale, -shape.Bounds.Y * scale));
            d.DrawGeometry(Brushes.White, null, shape);
        }
        var picture = new RenderTargetBitmap(width, StencilHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        var pixels = new byte[width * StencilHeight * 4];
        picture.CopyPixels(pixels, width * 4, 0);
        return Stencils[number] = new Stencil([.. Enumerable.Range(0, width * StencilHeight).Select(i => pixels[i * 4 + 3])], width, StencilHeight);
    }
}
