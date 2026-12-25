using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>
/// For choosing what covers the screen, like in a shop that sells blinds: one of them hangs in the window, and there are samples
/// of all. The scenes that aren't a blind are among them.
/// </summary>
internal partial class ThemePicker : UserControl
{
    public const double WidthBeside = 322;

    private readonly Stopwatch _clock = new();
    private Slide? _slide; // of the blind that is coming down
    private double _last;
    private bool _showing;
    private Choice? _shown;
    private int _squats;

    public ThemePicker()
    {
        InitializeComponent();
        foreach (var choice in Choice.All)
        {
            var sample = new RadioButton { Content = Sample(choice), Tag = choice, GroupName = "Theme", Style = (Style)FindResource("Sample") };
            AutomationProperties.SetName(sample, $"Theme: {choice.Name}");
            AutomationProperties.SetHelpText(sample, choice.About);
            sample.Checked += (_, _) => { if (!_showing) Picked?.Invoke(choice); };
            Samples.Children.Add(sample);
        }
        Loaded += (_, _) => Squat();
        Unloaded += (_, _) => Land();
    }

    /// <summary>Somebody has chosen another one.</summary>
    public event Action<Choice>? Picked;

    /// <summary>Next to the list of settings. As a part of that list there is only room for the samples.</summary>
    public bool Beside
    {
        get => Opening.Visibility == Visibility.Visible;
        set
        {
            Opening.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            Label.Style = (Style)FindResource(value ? "RailBar" : "Row");
            Margin = new Thickness(value ? 2 : 0, 0, 0, value ? 0 : 2);
        }
    }

    private FrameworkElement? Front => Opening.Children.Count == 0 ? null : (FrameworkElement)Opening.Children[^1];

    /// <summary>This one is in use now. It comes in front of the last one, the way it does on the screen.</summary>
    /// <param name="squats">How many there are in a break.</param>
    public void Show(Choice choice, int squats)
    {
        _showing = true;
        foreach (RadioButton sample in Samples.Children) sample.IsChecked = (Choice)sample.Tag == choice;
        _showing = false;
        About.Text = choice.About;
        bool same = choice == _shown;
        if (same && squats == _squats) return;
        (_shown, _squats) = (choice, squats);
        if (same && Front is SquattingBlind hanging)
        {
            hanging.Number = squats;
            return;
        }

        Land();
        FrameworkElement next = choice.Theme is { } theme
            ? new SquattingBlind { Theme = theme, Number = squats, Slats = 20, Above = 6, Below = 0 }
            : new SquattingScene(choice.Scene, squats);
        AutomationProperties.SetName(next, choice.About);
        Opening.Children.Add(next);
        if (same || Opening.Children.Count == 1 || !IsLoaded || !Beside || !Motion.On)
        {
            Land();
            return;
        }
        if (next is SquattingScene scene)
        {
            scene.Come(Land);
            return;
        }
        _slide = new Slide(Opening.ActualHeight);
        next.RenderTransform = new TranslateTransform(0, _slide.Y);
        _clock.Restart();
        _last = 0;
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        _slide!.Step(Math.Min(now - _last, 1.0 / 30));
        _last = now;
        ((TranslateTransform)Front!.RenderTransform).Y = _slide.Y;
        if (!_slide.IsDown) return;
        Land();
        Squat();
    }

    /// <summary>Shows how it is done.</summary>
    private void Squat()
    {
        if (Front is SquattingBlind blind) blind.Squat(times: 1);
        else if (Front is SquattingScene scene) scene.Squat();
    }

    /// <summary>The front one is where it belongs. Nothing can be seen any more of those behind it.</summary>
    private void Land()
    {
        CompositionTarget.Rendering -= OnFrame;
        if (Front is not { } front) return;
        if (front is SquattingScene { IsIn: false } scene) scene.Stop();
        front.RenderTransform = Transform.Identity;
        Opening.Children.RemoveRange(0, Opening.Children.Count - 1);
    }

    /// <summary>A piece of a blind with light behind one half of it, or a whole scene.</summary>
    private static Drawn Sample(Choice choice)
    {
        const double pitch = 14, gap = 16;
        var size = new Size(4 * gap - 2, 3 * pitch);
        Drawn sample;
        if (SceneViews.New(choice.Scene, () => new Moment(6, 10, 0, Ready: true, Finished: false), alone: true) is { } scene)
        {
            scene.Fitted += scene.Settle;
            sample = scene;
        }
        else
        {
            var blind = new Blind { Theme = choice.Theme! };
            blind.Plan = (width, height) => new BlindGrid(width, height, (int)Math.Round(pitch * blind.PixelsPerUnit), (int)Math.Round(gap * blind.PixelsPerUnit), height);
            blind.Fitted += () => blind.Light.Fill(new Cells(0, 0, blind.Light.Rows, 2), 1);
            sample = blind;
        }
        (sample.Width, sample.Height, sample.Clip, sample.IsDecoration) = (size.Width, size.Height, new RectangleGeometry(new Rect(size), 4, 4), true);
        return sample;
    }
}
