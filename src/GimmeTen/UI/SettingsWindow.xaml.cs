using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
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
        Look.Grow(this, Rows);
        VersionText.Text = $"Gimme Ten {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)} - If something hurts, skip the break.";
        AddChoices(IntervalChoices, IntervalLabel, Settings.IntervalChoices, (s, v) => s.IntervalMinutes = v);
        AddChoices(SquatChoices, SquatsLabel, Settings.SquatChoices, (s, v) => s.Squats = v);
        CameraPicker.ItemsSource = new[] { Automatic };
        ShowValues(settings.Current);
        ShowStats();
        settings.Changed += ShowValues;
        Closed += (_, _) => settings.Changed -= ShowValues;
        Loaded += async (_, _) =>
        {
            AutoStartSwitch.IsChecked = await AutoStart.IsOnAsync();
            await ListCamerasAsync();
        };
        Activated += (_, _) => ShowStats();
    }

    /// <summary>"Try 3 squats".</summary>
    public event Action? TryWanted;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.SetDwm(new WindowInteropHelper(this).Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, 1);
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
        SoundSwitch.IsChecked = s.Sound;
        ShowCameraSwitch.IsChecked = s.ShowCamera;
        CameraPicker.SelectedItem = CameraPicker.Items.Cast<CameraInfo>().FirstOrDefault(c => c.Id == s.Camera, Automatic);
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

    private void Switch_Click(object sender, RoutedEventArgs e) => _settings.Change(s =>
    {
        s.AllowPostpone = PostponeSwitch.IsChecked == true;
        s.WaitWhileBusy = BusySwitch.IsChecked == true;
        s.Sound = SoundSwitch.IsChecked == true;
        s.ShowCamera = ShowCameraSwitch.IsChecked == true;
    });

    private async void AutoStart_Click(object sender, RoutedEventArgs e) => AutoStartSwitch.IsChecked = await AutoStart.SetAsync(AutoStartSwitch.IsChecked == true);

    private void Camera_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_showing && CameraPicker.SelectedItem is CameraInfo camera) _settings.Change(s => s.Camera = camera.Id);
    }

    private void Try_Click(object sender, RoutedEventArgs e) => TryWanted?.Invoke();
}
