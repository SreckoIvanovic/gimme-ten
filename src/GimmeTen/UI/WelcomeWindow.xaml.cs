using System.Windows;

namespace GimmeTen.UI;

/// <summary>Shown once: what the app does, and a short try so that the first real break is no surprise.</summary>
internal partial class WelcomeWindow : Window
{
    public WelcomeWindow(Settings settings)
    {
        Look.Update();
        InitializeComponent();
        TitleBar.Follow(this);
        All.PictureHeight *= Look.Grow(this, Words);
        Choices.LayoutTransform = Words.LayoutTransform;
        Heading.Text = $"{Texts.Squats(settings.Squats)} every {settings.IntervalMinutes} minutes";
        LaterButton.Content = $"No, see you in {settings.IntervalMinutes} minutes";
        Blind.Number = settings.Squats;
        Loaded += (_, _) => Blind.Squat(); // to show how it is done
    }

    /// <summary>Start with Windows, and whether to try it now.</summary>
    public event Action<bool, bool>? Chosen;

    private void Try_Click(object sender, RoutedEventArgs e) => Choose(true);
    private void Later_Click(object sender, RoutedEventArgs e) => Choose(false);

    private void Choose(bool tryNow)
    {
        Chosen?.Invoke(AutoStartSwitch.IsChecked == true, tryNow);
        Close();
    }
}
