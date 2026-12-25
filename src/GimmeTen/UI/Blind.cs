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
    private Theme? _own;
    private Daylight _day;
    private Dictionary<string, Brush> _brushes = [];
    private Brush? _slats, _spill;
    private WriteableBitmap? _behind, _around;
    private double _scale = 1;

    public Blind()
    {
        ClipToBounds = true;
        Loaded += (_, _) => { Look.Updated -= Renew; Look.Updated += Renew; }; // Windows may say twice that it is loaded
        Unloaded += (_, _) => Look.Updated -= Renew;
    }

    /// <summary>The one in use, unless it is told to show another.</summary>
    public Theme Theme { get => _own ?? Look.Theme; set { _own = value; Renew(); } }

    /// <summary>Says which slats a blind of this size has, in pixels.</summary>
    public Func<int, int, BlindGrid>? Plan { get; set; }

    public BlindGrid? Grid { get; private set; }

    /// <summary>What shines through the slots. <see cref="Shine"/> shows it.</summary>
    public SlotLight Light { get; private set; } = new(0, 0);

    /// <summary>The size or the theme changed, there is a new grid.</summary>
    public event Action? Fitted;

    /// <summary>Real pixels for one unit of WPF.</summary>
    public double PixelsPerUnit => _scale;

    public void Shine()
    {
        if (_behind == null || _around == null) return;
        Paint(_behind);
        if (_around != _behind) Paint(_around);
    }

    /// <param name="picture">May have fewer columns than the light. Then some of them become one.</param>
    private void Paint(WriteableBitmap picture)
    {
        int parts = Light.Columns / picture.PixelWidth;
        var pixels = new byte[picture.PixelHeight * picture.PixelWidth * 4];
        for (int r = 0, i = 0; r < Light.Rows; r++)
        {
            var colour = Rgb.Mix(_day.High, _day.Low, (r + 0.5) / Light.Rows);
            for (int c = 0; c < Light.Columns; c += parts, i += 4)
            {
                double light = 0;
                for (int part = 0; part < parts; part++) light += Light[r, c + part] / parts;
                pixels[i] = (byte)(colour.B * light);
                pixels[i + 1] = (byte)(colour.G * light);
                pixels[i + 2] = (byte)(colour.R * light);
                pixels[i + 3] = (byte)(255 * light);
            }
        }
        picture.WritePixels(new Int32Rect(0, 0, picture.PixelWidth, picture.PixelHeight), pixels, picture.PixelWidth * 4, 0);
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

    private void Renew()
    {
        Grid = null;
        Fit();
    }

    private void Fit()
    {
        _scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int width = (int)Math.Round(ActualWidth * _scale), height = (int)Math.Round(ActualHeight * _scale);
        if (Plan == null || width < 1 || height < 1) return;
        var grid = Plan(width, height) with { Weave = Look.Contrast == null ? Theme.Weave : Weave.Bars };
        if (grid == Grid) return;

        Grid = grid;
        (_day, _brushes) = (Look.Daylight(Theme), Look.Brushes(Theme));
        var piece = WeavePiece.Of(grid, Look.Of(((SolidColorBrush)_brushes["Slat"]).Color));
        int wide = piece.Columns * grid.Gap, high = piece.Rows * grid.Pitch;
        _slats = new ImageBrush(BitmapSource.Create(wide, high, 96, 96, PixelFormats.Pbgra32, null, piece.Pixels, wide * 4))
        {
            TileMode = TileMode.Tile,
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(Units(grid.Left), Units(grid.Top), Units(wide), Units(high)),
        };
        _slats.Freeze();
        // Large slots are lit in parts, for sharper edges. What falls on the slats around them stays soft.
        Light = new SlotLight(grid.Rows, grid.Columns, grid.Weave switch { Weave.Bars => 8, Weave.Lines or Weave.Reeds => 4, Weave.Lattice => 2, _ => 1 });
        _behind = new WriteableBitmap(Light.Columns, Light.Rows, 96, 96, PixelFormats.Pbgra32, null);
        _around = Light.Columns == grid.Columns ? _behind : new WriteableBitmap(grid.Columns, grid.Rows, 96, 96, PixelFormats.Pbgra32, null);
        _spill = new ImageBrush(_around) { Opacity = Theme.Spill };
        // Paper is as bright in one corner as in the other. Through all other holes light may fade.
        RenderOptions.SetBitmapScalingMode(this, grid.Weave == Weave.Panes ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.Linear);
        InvalidateVisual();
        Fitted?.Invoke();
        Shine();
    }

    protected override void OnRender(DrawingContext d)
    {
        if (Grid is not { } g) return;
        var slats = new Rect(0, 0, Units(g.Width), Units(g.Floor));
        var slots = new Rect(Units(g.Left), Units(g.Top), Units(g.Columns * g.Gap), Units(g.Rows * g.Pitch));

        d.DrawRectangle(_brushes["Room"], null, slats);
        d.PushClip(new RectangleGeometry(slats));
        d.DrawImage(_behind, slots);
        d.DrawRectangle(_slats, null, slats);
        if (g.Weave != Weave.Bars) d.DrawRectangle(_spill, null, slots);
        d.Pop();

        if (g.Floor >= g.Height) return;
        double pixel = Units(Math.Max(1, g.Pitch / 34));
        d.DrawRectangle(_brushes["RailShade"], null, new Rect(0, slats.Bottom, slats.Width, Units(g.Height - g.Floor)));
        d.DrawRectangle(_brushes["Edge"], null, new Rect(0, slats.Bottom, slats.Width, pixel));
        d.DrawRectangle(_brushes["Seam"], null, new Rect(0, slats.Bottom - 3 * pixel, slats.Width, 3 * pixel));
    }

    private double Units(double pixels) => pixels / _scale;

    // The number is light and not text, so programs that read the screen aloud need to be told.
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    public void Say(string text)
    {
        if (AutomationProperties.GetName(this) != text) AutomationProperties.SetName(this, text);
    }
}
