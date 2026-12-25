using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GimmeTen.UI;

/// <summary>
/// A blind with daylight behind it. The slats are a small picture that repeats, in the pixels of the screen. The light is
/// a picture with one pixel per slot, and all that ever changes. That costs next to nothing, even on a big screen.
/// </summary>
internal class Blind : FrameworkElement
{
    private const double Spill = 0.15; // how much of the light falls on the slats around a slot
    private const int PartsOfABar = 8;

    private readonly Daylight _day = Look.Daylight;
    private Brush? _slats, _spill;
    private WriteableBitmap? _behind;
    private byte[] _pixels = [];
    private double _scale = 1;

    public Blind()
    {
        ClipToBounds = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
    }

    /// <summary>Says which slats a blind of this size has, in pixels.</summary>
    public Func<int, int, BlindGrid>? Plan { get; set; }

    public BlindGrid? Grid { get; private set; }

    /// <summary>What shines through the slots. <see cref="Shine"/> shows it.</summary>
    public SlotLight Light { get; private set; } = new(0, 0);

    /// <summary>The size changed, there is a new grid.</summary>
    public event Action? Fitted;

    /// <summary>Real pixels for one unit of WPF.</summary>
    public double PixelsPerUnit => _scale;

    public void Shine()
    {
        if (_behind == null) return;
        for (int r = 0, i = 0; r < Light.Rows; r++)
        {
            var colour = Rgb.Mix(_day.High, _day.Low, (r + 0.5) / Light.Rows);
            for (int c = 0; c < Light.Columns; c++, i += 4)
            {
                double light = Light[r, c];
                _pixels[i] = (byte)(colour.B * light);
                _pixels[i + 1] = (byte)(colour.G * light);
                _pixels[i + 2] = (byte)(colour.R * light);
                _pixels[i + 3] = (byte)(255 * light);
            }
        }
        _behind.WritePixels(new Int32Rect(0, 0, Light.Columns, Light.Rows), _pixels, Light.Columns * 4, 0);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        Fit();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Fit();
    }

    private void Fit()
    {
        _scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int width = (int)Math.Round(ActualWidth * _scale), height = (int)Math.Round(ActualHeight * _scale);
        if (Plan == null || width < 1 || height < 1) return;
        var grid = Plan(width, height) with { Bars = Look.Contrast != null };
        if (grid == Grid) return;

        Grid = grid;
        var slat = Look.Colour("Slat");
        var tile = BitmapSource.Create(grid.Gap, grid.Pitch, 96, 96, PixelFormats.Pbgra32, null, grid.Paint(new Rgb(slat.R, slat.G, slat.B)), grid.Gap * 4);
        _slats = new ImageBrush(tile)
        {
            TileMode = TileMode.Tile,
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(Units(grid.Left), Units(grid.Top), Units(grid.Gap), Units(grid.Pitch)),
        };
        _slats.Freeze();
        Light = new SlotLight(grid.Rows, grid.Columns, grid.Bars ? PartsOfABar : 1);
        _pixels = new byte[Light.Rows * Light.Columns * 4];
        _behind = new WriteableBitmap(Light.Columns, Light.Rows, 96, 96, PixelFormats.Pbgra32, null);
        _spill = new ImageBrush(_behind) { Opacity = Spill };
        InvalidateVisual();
        Fitted?.Invoke();
        Shine();
    }

    protected override void OnRender(DrawingContext d)
    {
        if (Grid is not { } g) return;
        var slats = new Rect(0, 0, Units(g.Width), Units(g.Floor));
        var slots = new Rect(Units(g.Left), Units(g.Top), Units(g.Columns * g.Gap), Units(g.Rows * g.Pitch));

        d.DrawRectangle(Look.Named("Room"), null, slats);
        d.PushClip(new RectangleGeometry(slats));
        d.DrawImage(_behind, slots);
        d.DrawRectangle(_slats, null, slats);
        if (!g.Bars) d.DrawRectangle(_spill, null, slots);
        d.Pop();

        if (g.Floor >= g.Height) return;
        double pixel = Units(Math.Max(1, g.Pitch / 34));
        d.DrawRectangle(Look.Named("RailShade"), null, new Rect(0, slats.Bottom, slats.Width, Units(g.Height - g.Floor)));
        d.DrawRectangle(Look.Named("Edge"), null, new Rect(0, slats.Bottom, slats.Width, pixel));
        d.DrawRectangle(Look.Named("Seam"), null, new Rect(0, slats.Bottom - 3 * pixel, slats.Width, 3 * pixel));
    }

    private double Units(double pixels) => pixels / _scale;

    // The number is light and not text, so programs that read the screen aloud need to be told.
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    public void Say(string text)
    {
        if (AutomationProperties.GetName(this) != text) AutomationProperties.SetName(this, text);
    }
}
