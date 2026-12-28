using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GimmeTen.UI;
using static GimmeTen.Tests.Person;

namespace GimmeTen.Tests;

/// <summary>
/// The pictures for the Microsoft Store, store/screenshots. Everything in them is drawn by the app, only the desktop and the person are
/// stand-ins. tools/make_store_pictures.py puts them there.
/// </summary>
public class StorePictureTests : TempFolder
{
    private const int Width = 1920, Height = 1080;
    private const double Scale = 1.5;

    /// <summary>After some squats, standing or down in the next one.</summary>
    [Theory]
    [InlineData("1-blind", "Shutter", 7, true)]
    [InlineData("3-lift", "Lift", 3, false)]
    [InlineData("4-balloon", "Balloon", 5, true)]
    [InlineData("5-trellis", "Trellis", 8, false)]
    [InlineData("6-sun", "Sun", 0, false)]
    public Task A_break(string name, string look, int squats, bool isDown) => In(look, () =>
    {
        var stage = new Stage().Watch(new Person { Face = 90 }.Moves(3 + squats * 3, Squats(start: 2, count: squats)));
        if (isDown) stage.Watch(new Person { Face = 90 }.Moves(1.6, Squats(start: 0.1)));
        Assert.Equal(squats, stage.Session.Count);
        Save(LookTests.Show(stage, true, Width, Height, Scale), name);
    });

    [Fact]
    public Task Without_a_camera() => In("Riad", () => Save(LookTests.Show(LookTests.States["busy"](), false, Width, Height, Scale), "7-without-a-camera"));

    [Fact]
    public Task The_card() => In("Shutter", () => OnTheDesktop("2-card", "card", (inside, screen) =>
    {
        Canvas.SetLeft(inside, screen.Width - inside.ActualWidth);
        Canvas.SetTop(inside, screen.Height - 48 - inside.ActualHeight); // on the taskbar
        return inside;
    }));

    [Fact]
    public Task The_settings() => In("Shutter", () => OnTheDesktop("8-settings", "settings", (inside, screen) =>
    {
        // The title bar belongs to Windows, so there is none in a picture that the app draws.
        var title = new DockPanel { Height = 32, Background = Brushes.Black, LastChildFill = false };
        var name = new TextBlock { Text = "Gimme Ten settings", FontFamily = new FontFamily("Segoe UI"), FontSize = 12, Foreground = Brushes.White, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var close = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L10,10 M10,0 L0,10"), Stroke = Brushes.White, StrokeThickness = 1, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(close, Dock.Right);
        title.Children.Add(name);
        title.Children.Add(close);
        var window = new StackPanel { Width = inside.ActualWidth, Children = { title, inside } };
        Canvas.SetLeft(window, Math.Round((screen.Width - inside.ActualWidth) / 2));
        Canvas.SetTop(window, Math.Round((screen.Height - 48 - inside.ActualHeight - 32) / 2));
        return window;
    }));

    private static Task In(string look, Action draw) => Scenes.All.FirstOrDefault(s => s.Name == look) is { } scene
        ? Ui.RunIn(scene, draw)
        : Ui.RunIn(Themes.Named(look), draw);

    private void OnTheDesktop(string name, string window, Func<FrameworkElement, Canvas, FrameworkElement> place)
    {
        var screen = new Canvas { Width = Width / Scale, Height = Height / Scale, ClipToBounds = true };
        screen.Children.Add(new Image { Source = Ui.Desktop(Width, Height), Width = screen.Width, Height = screen.Height });
        var inside = LookTests.Windows(Folder, Scale).First(w => w.Name == window).Inside;
        screen.Children.Add(place(inside, screen));
        Ui.Fit(screen, Width, Height, Scale);
        Save(screen, name);
    }

    /// <summary>The Store takes nothing that is smaller, and nobody should see through it.</summary>
    private static void Save(FrameworkElement screen, string name)
    {
        var pixels = Ui.Draw(screen, $"store-{name}", Scale);
        Assert.Equal(Width * Height * 4, pixels.Length);
        // 254 is only rounded.
        for (int i = 3; i < pixels.Length; i += 4) if (pixels[i] < 254) Assert.Fail($"{name}: one can see through it at {i / 4 % Width}, {i / 4 / Width}");
    }
}
