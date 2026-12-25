using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>For choosing a theme, like in a shop that sells blinds: one of them hangs in the window, and there are samples of all.</summary>
internal partial class ThemePicker : UserControl
{
    public const double WidthBeside = 322;

    private readonly Stopwatch _clock = new();
    private Slide? _slide; // of the blind that is coming down
    private double _last;
    private bool _showing;

    public ThemePicker()
    {
        InitializeComponent();
        foreach (var theme in Themes.All)
        {
            var sample = new RadioButton { Content = Sample(theme), Tag = theme, GroupName = "Theme", Style = (Style)FindResource("Sample") };
            AutomationProperties.SetName(sample, $"Theme: {theme.Name}");
            AutomationProperties.SetHelpText(sample, theme.About);
            sample.Checked += (_, _) => { if (!_showing) Picked?.Invoke(theme); };
            Samples.Children.Add(sample);
        }
        Loaded += (_, _) => Front?.Squat(times: 1);
        Unloaded += (_, _) => Land();
    }

    /// <summary>Somebody has chosen another one.</summary>
    public event Action<Theme>? Picked;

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

    private SquattingBlind? Front => Opening.Children.Count == 0 ? null : (SquattingBlind)Opening.Children[^1];

    /// <summary>This theme is in use now. Its blind comes down in front of the last one.</summary>
    /// <param name="squats">The number on it.</param>
    public void Show(Theme theme, int squats)
    {
        _showing = true;
        foreach (RadioButton sample in Samples.Children) sample.IsChecked = (Theme)sample.Tag == theme;
        _showing = false;
        About.Text = theme.About;
        if (Front is { } front && front.Theme == theme)
        {
            front.Number = squats;
            return;
        }

        Land();
        var blind = new SquattingBlind { Theme = theme, Number = squats, Slats = 20, Above = 6, Below = 0 };
        AutomationProperties.SetName(blind, theme.About);
        Opening.Children.Add(blind);
        if (Opening.Children.Count == 1 || !IsLoaded || !Beside || !Motion.On)
        {
            Land();
            return;
        }
        _slide = new Slide(Opening.ActualHeight);
        blind.RenderTransform = new TranslateTransform(0, _slide.Y);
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
        Front.Squat(times: 1);
    }

    /// <summary>The front one is down. Nothing can be seen any more of those behind it.</summary>
    private void Land()
    {
        CompositionTarget.Rendering -= OnFrame;
        if (Front is not { } front) return;
        front.RenderTransform = Transform.Identity;
        Opening.Children.RemoveRange(0, Opening.Children.Count - 1);
    }

    /// <summary>A piece of a blind with light behind one half of it.</summary>
    private static Blind Sample(Theme theme)
    {
        const double pitch = 14, gap = 16;
        var size = new Size(4 * gap - 2, 3 * pitch);
        var blind = new Blind { Theme = theme, Width = size.Width, Height = size.Height, Clip = new RectangleGeometry(new Rect(size), 4, 4) };
        blind.Plan = (width, height) => new BlindGrid(width, height, (int)Math.Round(pitch * blind.PixelsPerUnit), (int)Math.Round(gap * blind.PixelsPerUnit), height);
        blind.Fitted += () => blind.Light.Fill(new Cells(0, 0, blind.Light.Rows, 2), 1);
        return blind;
    }
}
