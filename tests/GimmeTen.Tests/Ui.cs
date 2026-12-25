using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GimmeTen.Camera;
using GimmeTen.UI;

namespace GimmeTen.Tests;

/// <summary>
/// Draws the app into pictures, without a window and without a camera. Set GIMMETEN_PICTURES to a folder to look at them.
/// </summary>
internal static class Ui
{
    public static readonly string? Folder = Environment.GetEnvironmentVariable("GIMMETEN_PICTURES");

    private static readonly Lazy<Dispatcher> Thread = new(() =>
    {
        var ready = new TaskCompletionSource<Dispatcher>();
        var thread = new System.Threading.Thread(() =>
        {
            // Not the App itself: that one would start working, with an icon next to the clock and everything.
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Resources = new ResourceDictionary { Source = new Uri("/GimmeTen;component/UI/Styles.xaml", UriKind.Relative) }; // as in App.xaml
            Look.AskTime = () => new DateTime(2026, 12, 25, 9, 30, 0);
            Look.AskScreen = () => new Size(1536, 816); // a laptop, without its taskbar
            (Look.AskContrast, Look.AskTextScale, Motion.Ask) = (() => null, () => 1, () => true);
            ready.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.Result;
    });

    /// <summary>On a thread that can have a user interface.</summary>
    public static async Task Run(Action action)
    {
        await Thread.Value.InvokeAsync(action);
        while (Saving.TryTake(out var picture)) await picture;
    }

    // To write a picture takes much longer than to draw it.
    private static readonly System.Collections.Concurrent.ConcurrentBag<Task> Saving = [];
    private static readonly SemaphoreSlim AtOnce = new(6);

    /// <summary>As if somebody had chosen these in Windows.</summary>
    public static Task RunWith(ContrastTheme? theme, double textScale, Action action) => Run(() =>
    {
        (Look.AskContrast, Look.AskTextScale) = (() => theme, () => textScale);
        try { action(); }
        finally
        {
            (Look.AskContrast, Look.AskTextScale) = (() => null, () => 1);
            Look.Update();
        }
    });

    /// <summary>As if somebody had chosen this in the settings of the app.</summary>
    public static Task RunIn(Theme theme, Action action) => RunIn(Scenes.Blind, theme, 1, action);

    public static Task RunIn(Scene scene, Action action, double textScale = 1) => RunIn(scene, Themes.Shutter, textScale, action);

    private static Task RunIn(Scene scene, Theme theme, double textScale, Action action) => Run(() =>
    {
        (Look.AskScene, Look.AskTheme, Look.AskTextScale) = (() => scene, () => theme, () => textScale);
        Look.Update();
        try { action(); }
        finally
        {
            (Look.AskScene, Look.AskTheme, Look.AskTextScale) = (() => Scenes.Blind, () => Themes.Shutter, () => 1);
            Look.Update();
        }
    });

    public static CountBlind Blind(this BreakView view) => (CountBlind)view.Scene;

    /// <summary>Gives it the size it has on a screen like this.</summary>
    public static void Fit(FrameworkElement element, int width, int height, double scale)
    {
        var size = new Size(width / scale, height / scale);
        Measure(element, size, scale);
        element.Arrange(new Rect(size));
        element.UpdateLayout();
        Check(element);

        void Check(DependencyObject part) // some things are drawn for the pixels of the screen, so they have to know
        {
            if (part is Drawn { ActualWidth: > 0 } drawn) Assert.Equal(scale, drawn.PixelsPerUnit);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(part); i++) Check(VisualTreeHelper.GetChild(part, i));
        }
    }

    /// <summary>Finds out how large it wants to be on a screen of this scale.</summary>
    public static Size Measure(FrameworkElement element, Size room, double scale)
    {
        element.Measure(room); // now it has its parts. Without a window, WPF doesn't tell the scale to those that are added later
        VisualTreeHelper.SetRootDpi(element, new DpiScale(scale, scale));
        Again(element);
        element.Measure(room);
        return element.DesiredSize;

        static void Again(DependencyObject part) // what was measured for the scale of this computer is some pixels off
        {
            (part as UIElement)?.InvalidateMeasure();
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(part); i++) Again(VisualTreeHelper.GetChild(part, i));
        }
    }

    /// <summary>What a window shows, without the window.</summary>
    public static FrameworkElement Inside(Window window)
    {
        var content = (UIElement)window.Content;
        window.Content = null;
        var host = new AdornerDecorator { Width = window.Width, MaxHeight = window.MaxHeight, Child = new System.Windows.Controls.Border { Background = window.Background, Child = content }, UseLayoutRounding = window.UseLayoutRounding };
        foreach (var property in new[] { TextElement.FontFamilyProperty, TextElement.FontStretchProperty, TextElement.FontSizeProperty, TextElement.ForegroundProperty })
            host.SetValue(property, window.GetValue(property));
        return host;
    }

    /// <summary>The pixels as blue, green, red and opacity. Saved as a file too, if somebody wants to see it.</summary>
    public static byte[] Draw(FrameworkElement element, string name, double scale)
    {
        element.UpdateLayout();
        int width = (int)Math.Round(element.ActualWidth * scale), height = (int)Math.Round(element.ActualHeight * scale);
        var picture = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(element);
        var pixels = new byte[width * height * 4];
        picture.CopyPixels(pixels, width * 4, 0);
        if (Folder != null)
        {
            Directory.CreateDirectory(Folder);
            var copy = BitmapSource.Create(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null, pixels, width * 4);
            copy.Freeze();
            AtOnce.Wait();
            Saving.Add(Task.Run(() =>
            {
                try
                {
                    var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(copy) } };
                    using var file = File.Create(Path.Combine(Folder, name + ".png"));
                    png.Save(file);
                }
                finally { AtOnce.Release(); }
            }));
        }
        return pixels;
    }

    public static void Save(System.Drawing.Bitmap icon, string name)
    {
        if (Folder == null) return;
        Directory.CreateDirectory(Folder);
        icon.Save(Path.Combine(Folder, name + ".png"));
    }

    /// <summary>A stand-in for whatever is on the screen before a break.</summary>
    public static ImageSource Desktop(int width, int height)
    {
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
            Brush Paint(string colour) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour));
            double u = height / 720.0;
            void Box(string colour, double x, double y, double w, double h, double r = 0) => d.DrawRoundedRectangle(Paint(colour), null, new Rect(x * u, y * u, w * u, h * u), r * u, r * u);
            d.DrawRectangle(new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#8FA9B8"), (Color)ColorConverter.ConvertFromString("#D9CDBB"), 60), null, new Rect(0, 0, width, height));
            Box("#30000000", 146, 46, 900, 580, 10);                                                    // a window with a document
            Box("#FBFAF7", 140, 40, 900, 580, 8);
            Box("#E9E6DF", 140, 40, 900, 34, 8);
            foreach (int i in new[] { 0, 1, 2 }) Box("#C9C4B9", 984 - i * 26, 52, 10, 10, 2);
            Box("#4A4F52", 230, 112, 330, 20, 3);
            var lines = new Random(4);
            for (int i = 0; i < 17; i++) if (i % 6 != 5) Box("#BDB9B0", 230, 158 + i * 26, i % 6 == 4 ? 260 : 640 + lines.Next(80), 8, 2);
            Box("#EFECE6", 0, 672, width / u, 48);                                                       // the taskbar
            for (int i = 0; i < 6; i++) Box(new[] { "#3C6E8F", "#B5803C", "#5C8A64", "#8D5B7A", "#4A4F52", "#A85B4A" }[i], width / u / 2 - 150 + i * 50, 684, 24, 24, 6);
        }
        var picture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        return picture;
    }

    /// <summary>A stand-in for the camera picture: a drawn person whose head is where the numbers say.</summary>
    public static CameraPicture Room(HeadSample sample)
    {
        int w = sample.FrameWidth, h = sample.FrameHeight;
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
            Brush Paint(string colour) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour));
            d.DrawRectangle(new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#5E5B55"), (Color)ColorConverter.ConvertFromString("#857E72"), 20), null, new Rect(0, 0, w, h));
            d.DrawRectangle(Paint("#A8A18E"), null, new Rect(w * 0.70, h * 0.08, w * 0.19, h * 0.58));                         // a window
            d.DrawRectangle(Paint("#6B665D"), null, new Rect(w * 0.79, h * 0.08, w * 0.008, h * 0.58));
            d.DrawRectangle(Paint("#4C423A"), null, new Rect(0, h * 0.9, w, h * 0.1));                                         // the floor
            d.DrawRoundedRectangle(Paint("#6A4A3C"), null, new Rect(w * 0.10, h * 0.74, w * 0.09, h * 0.17), 8, 8);            // a pot
            foreach (var (x, y, angle) in new[] { (0.115, 0.60, -24.0), (0.145, 0.54, 0.0), (0.175, 0.60, 24.0) })
            {
                d.PushTransform(new RotateTransform(angle, w * x, h * 0.74));
                d.DrawEllipse(Paint("#4B5F4A"), null, new Point(w * x, h * y), w * 0.018, h * 0.16);
                d.Pop();
            }
            if (sample.Face is { } f)
            {
                double u = f.Height, x = f.CenterX, y = f.CenterY;
                d.DrawRoundedRectangle(Paint("#2C3338"), null, new Rect(x - 0.95 * u, y + 3.3 * u, 1.9 * u, 9 * u), 0.3 * u, 0.3 * u);   // trousers
                d.DrawRoundedRectangle(Paint("#4B6470"), null, new Rect(x - 1.45 * u, y + 0.98 * u, 2.9 * u, 1.7 * u), 0.75 * u, 0.75 * u); // shoulders
                d.DrawRoundedRectangle(Paint("#B98F74"), null, new Rect(x - 1.42 * u, y + 2.0 * u, 0.44 * u, 2.1 * u), 0.2 * u, 0.2 * u);   // arms
                d.DrawRoundedRectangle(Paint("#B98F74"), null, new Rect(x + 0.98 * u, y + 2.0 * u, 0.44 * u, 2.1 * u), 0.2 * u, 0.2 * u);
                d.DrawRoundedRectangle(Paint("#4B6470"), null, new Rect(x - 1.0 * u, y + 1.0 * u, 2.0 * u, 2.7 * u), 0.3 * u, 0.3 * u);     // shirt
                d.DrawRoundedRectangle(Paint("#B98F74"), null, new Rect(x - 0.24 * u, y + 0.4 * u, 0.48 * u, 0.8 * u), 0.2 * u, 0.2 * u);   // neck
                d.DrawEllipse(Paint("#352A24"), null, new Point(x, y - 0.22 * u), 0.52 * u, 0.56 * u);                                     // hair
                d.DrawEllipse(Paint("#CBA287"), null, new Point(x, y + 0.08 * u), 0.44 * u, 0.56 * u);                                     // face
            }
        }
        var picture = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        var pixels = new byte[w * h * 4];
        picture.CopyPixels(pixels, w * 4, 0);
        return new CameraPicture(pixels, w, h);
    }
}
