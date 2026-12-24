using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using GimmeTen.Services;

namespace GimmeTen.UI;

/// <summary>Shown once: what the app does, and a short try so that the first real break is no surprise.</summary>
internal partial class WelcomeWindow : Window
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _last;

    public WelcomeWindow(Settings settings)
    {
        InitializeComponent();
        Heading.Text = $"{Texts.Squats(settings.Squats)} every {settings.IntervalMinutes} minutes";
        How.Text = "When it's time, the screen comes down like a blind. Stand up, step back and squat: it goes up again after the last one.";
        LaterButton.Content = $"No, see you in {settings.IntervalMinutes} minutes";
        Figure.Pose(0, true);
        if (SystemParameters.ClientAreaAnimation) CompositionTarget.Rendering += OnFrame;
        Closed += (_, _) => CompositionTarget.Rendering -= OnFrame;
    }

    /// <summary>Start with Windows, and whether to try it now.</summary>
    public event Action<bool, bool>? Chosen;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.SetDwm(new WindowInteropHelper(this).Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, 1);
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds, into = now % 4;
        double depth = into < 2.6 ? 1.15 * (1 - Math.Cos(2 * Math.PI * into / 2.6)) / 2 : 0;
        Figure.Ready = depth >= 1;
        Figure.Pose(depth, true);
        Figure.Step(now - _last);
        _last = now;
    }

    private void Try_Click(object sender, RoutedEventArgs e) => Choose(true);
    private void Later_Click(object sender, RoutedEventArgs e) => Choose(false);

    private void Choose(bool tryNow)
    {
        Chosen?.Invoke(AutoStartSwitch.IsChecked == true, tryNow);
        Close();
    }
}
