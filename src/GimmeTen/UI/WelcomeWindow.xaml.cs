using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using GimmeTen.Services;

namespace GimmeTen.UI;

/// <summary>Shown once: what the app does, and a short try so that the first real break is no surprise.</summary>
internal partial class WelcomeWindow : Window
{
    private const int High = 15; // slats

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly LightNumber _number = new() { Light = 1 };
    private double _last;

    public WelcomeWindow(Settings settings)
    {
        Look.Update();
        InitializeComponent();
        Blind.Height *= Look.Grow(this, Words);
        Heading.Text = $"{Texts.Squats(settings.Squats)} every {settings.IntervalMinutes} minutes";
        LaterButton.Content = $"No, see you in {settings.IntervalMinutes} minutes";
        _number.Number = settings.Squats;
        _number.Snap();
        Blind.Plan = (width, height) =>
        {
            int pitch = height / (High + 3);
            return new BlindGrid(width, height, pitch, (int)Math.Round(pitch * 8 / 7.0), (High + 2) * pitch);
        };
        Blind.Fitted += Draw;
        if (Motion.On) CompositionTarget.Rendering += OnFrame;
        Closed += (_, _) => CompositionTarget.Rendering -= OnFrame;
    }

    /// <summary>Start with Windows, and whether to try it now.</summary>
    public event Action<bool, bool>? Chosen;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.SetDwm(new WindowInteropHelper(this).Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, 1);
    }

    /// <summary>The number shows how it is done.</summary>
    private void OnFrame(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds, into = now % 4;
        _number.Depth = into < 2.6 ? 1.15 * (1 - Math.Cos(2 * Math.PI * into / 2.6)) / 2 : 0;
        _number.Step(now - _last);
        _last = now;
        Draw();
    }

    private void Draw()
    {
        if (Blind.Grid is not { } grid) return;
        Blind.Light.Clear();
        _number.Draw(Blind.Light, grid, grid.Columns / 2.0, High, grid.Columns);
        Blind.Shine();
    }

    private void Try_Click(object sender, RoutedEventArgs e) => Choose(true);
    private void Later_Click(object sender, RoutedEventArgs e) => Choose(false);

    private void Choose(bool tryNow)
    {
        Chosen?.Invoke(AutoStartSwitch.IsChecked == true, tryNow);
        Close();
    }
}
