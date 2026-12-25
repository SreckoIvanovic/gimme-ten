using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using GimmeTen.Camera;
using GimmeTen.Services;

namespace GimmeTen.UI;

/// <summary>Every change counts at once; there is nothing to confirm.</summary>
internal partial class SettingsWindow : Window
{
    private static readonly CameraInfo Automatic = new("", "Automatic");

    private readonly SettingsStore _settings;
    private readonly StatsStore _stats;
    private bool _showing;

    public SettingsWindow(SettingsStore settings, StatsStore stats)
    {
        (_settings, _stats) = (settings, stats);
        Look.Update();
        InitializeComponent();
        TitleBar.Follow(this);
        Place();
        VersionText.Text = $"Gimme Ten {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)} - If something hurts, skip the break.";
        AddChoices(IntervalChoices, IntervalLabel, Settings.IntervalChoices, (s, v) => s.IntervalMinutes = v);
        AddChoices(SquatChoices, SquatsLabel, Settings.SquatChoices, (s, v) => s.Squats = v);
        CameraPicker.ItemsSource = new[] { Automatic };
        ShowValues(settings.Current);
        ShowStats();
        settings.Changed += ShowValues;
        Look.Updated += Place;
        Closed += (_, _) =>
        {
            settings.Changed -= ShowValues;
            Look.Updated -= Place;
        };
        Loaded += async (_, _) =>
        {
            AutoStartSwitch.IsChecked = await AutoStart.IsOnAsync();
            await ListCamerasAsync();
        };
        Activated += (_, _) => ShowStats();
    }

    /// <summary>"Try 3 squats".</summary>
    public event Action? TryWanted;

    /// <summary>The themes are on the right if there is room. With a contrast theme they would change nothing, so they aren't there.</summary>
    private void Place()
    {
        bool offered = Look.Contrast == null, beside = offered && (Rows.Width + ThemePicker.WidthBeside) * Look.TextScale <= Look.AskScreen().Width;
        ThemePicker.Visibility = offered ? Visibility.Visible : Visibility.Collapsed;
        ThemePicker.Beside = beside;
        Grid.SetColumn(ThemePicker, beside ? 1 : 0);
        Grid.SetRow(ThemePicker, beside ? 0 : 1);
        Grid.SetRowSpan(ThemePicker, beside ? 3 : 1);
        All.Width = beside ? Rows.Width + ThemePicker.WidthBeside : Rows.Width;
        Look.Grow(this, All);
    }

    private void AddChoices(Panel row, TextBlock label, int[] values, Action<Settings, int> set)
    {
        foreach (int value in values)
        {
            var choice = new RadioButton { Content = value.ToString(), Tag = value, GroupName = row.Name, Style = (Style)FindResource("Choice") };
            AutomationProperties.SetName(choice, $"{label.Text}: {value}");
            choice.Checked += (_, _) => { if (!_showing) _settings.Change(s => set(s, value)); };
            row.Children.Add(choice);
        }
    }

    private void ShowValues(Settings s)
    {
        _showing = true;
        // A value written into the file by hand may be none of these; then none is marked.
        foreach (RadioButton c in IntervalChoices.Children) c.IsChecked = (int)c.Tag == s.IntervalMinutes;
        foreach (RadioButton c in SquatChoices.Children) c.IsChecked = (int)c.Tag == s.Squats;
        PostponeSwitch.IsChecked = s.AllowPostpone;
        BusySwitch.IsChecked = s.WaitWhileBusy;
        Exceptions.ItemsSource = s.WaitWhileBusy ? s.NeverWaitWhen : null;
        SoundSwitch.IsChecked = s.Sound;
        ShowCameraSwitch.IsChecked = s.ShowCamera;
        CameraPicker.SelectedItem = CameraPicker.Items.Cast<CameraInfo>().FirstOrDefault(c => c.Id == s.Camera, Automatic);
        ThemePicker.Show(Choice.In(s), s.Squats);
        _showing = false;
    }

    private void ShowStats()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        TodayText.Text = Texts.Today(_stats.Sum(today, 1));
        var week = _stats.Sum(today, 7);
        WeekText.Text = $"{week.Squats} squats in the last 7 days";
    }

    /// <summary>Only asks Windows for the names. No camera is turned on.</summary>
    private async Task ListCamerasAsync()
    {
        try
        {
            var cameras = await CameraHeadSource.ListAsync();
            _showing = true;
            CameraPicker.ItemsSource = new[] { Automatic }.Concat(cameras).ToArray();
            ShowValues(_settings.Current);
        }
        catch (Exception ex) { Log.Write("Cameras: " + ex.Message); }
        finally { _showing = false; }
    }

    // Each one only changes its own value: the others may have been edited in the file meanwhile.
    private void Postpone_Click(object sender, RoutedEventArgs e) => _settings.Change(s => s.AllowPostpone = PostponeSwitch.IsChecked == true);
    private void Busy_Click(object sender, RoutedEventArgs e) => _settings.Change(s => s.WaitWhileBusy = BusySwitch.IsChecked == true);
    private void ShowCamera_Click(object sender, RoutedEventArgs e) => _settings.Change(s => s.ShowCamera = ShowCameraSwitch.IsChecked == true);
    private void Sound_Click(object sender, RoutedEventArgs e) => _settings.Change(s => s.Sound = SoundSwitch.IsChecked == true);

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not string what) return;
        _settings.Change(s => s.NeverWaitWhen = [.. s.NeverWaitWhen.Where(w => w != what)]);
        BusySwitch.Focus(); // the button is gone, and the keyboard shouldn't start over at the top
    }

    private async void AutoStart_Click(object sender, RoutedEventArgs e) => AutoStartSwitch.IsChecked = await AutoStart.SetAsync(AutoStartSwitch.IsChecked == true);

    private void Camera_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_showing && CameraPicker.SelectedItem is CameraInfo camera) _settings.Change(s => s.Camera = camera.Id);
    }

    private void Theme_Picked(Choice choice) => _settings.Change(choice.PutIn);

    private void Try_Click(object sender, RoutedEventArgs e) => TryWanted?.Invoke();
}
