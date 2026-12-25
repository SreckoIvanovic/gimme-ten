using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using GimmeTen.Camera;
using GimmeTen.Services;

namespace GimmeTen.UI;

/// <summary>Every change counts at once; there is nothing to confirm.</summary>
internal partial class SettingsWindow : Window
{
    private static readonly CameraInfo Automatic = new("", "Automatic");

    /// <summary>Tests have their own.</summary>
    internal static Func<DateTime> AskNow { get; set; } = () => DateTime.Now;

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
        // Each one only changes its own value: the others may have been edited in the file meanwhile.
        WhenTurned(PostponeSwitch, on => _settings.Change(s => s.AllowPostpone = on));
        WhenTurned(BusySwitch, on => _settings.Change(s => s.WaitWhileBusy = on));
        WhenTurned(ShowCameraSwitch, on => _settings.Change(s => s.ShowCamera = on));
        WhenTurned(SoundSwitch, on => _settings.Change(s => s.Sound = on));
        WhenTurned(AutoStartSwitch, async on => ShowAutoStart(await AutoStart.SetAsync(on)));
        CameraPicker.ItemsSource = new[] { Automatic };
        ShowValues(settings.Current);
        ShowStats();
        Recent.DayChanged += ShowDay;
        settings.Changed += ShowValues;
        Look.Updated += Place;
        Closed += (_, _) =>
        {
            settings.Changed -= ShowValues;
            Look.Updated -= Place;
        };
        Loaded += async (_, _) => await ListCamerasAsync();
        Activated += async (_, _) =>
        {
            ShowStats();
            ShowAutoStart(await AutoStart.IsOnAsync()); // it may have been changed in Task Manager
        };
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
        Grid.SetRow(ThemePicker, beside ? 1 : 2);
        Grid.SetRowSpan(ThemePicker, beside ? 3 : 1);
        Grid.SetColumnSpan(Head, beside ? 2 : 1);
        DockPanel.SetDock(Overview, beside ? Dock.Right : Dock.Bottom);
        Overview.Margin = new Thickness(0, beside ? 0 : 10, 0, 0);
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

    /// <summary>Not its click: a screen reader or a voice turns a switch without one.</summary>
    private void WhenTurned(ToggleButton toggle, Action<bool> act)
    {
        void Turned(object sender, RoutedEventArgs e) { if (!_showing) act(toggle.IsChecked == true); }
        toggle.Checked += Turned;
        toggle.Unchecked += Turned;
    }

    private void ShowAutoStart(bool on)
    {
        _showing = true;
        AutoStartSwitch.IsChecked = on;
        _showing = false;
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
        var weeks = new Weeks(_stats, DateOnly.FromDateTime(AskNow()), CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
        TodayText.Text = Texts.Today(weeks[weeks.Today]);
        Recent.Weeks = weeks;
        WeekSums.Children.Clear();
        for (int week = 0; week < Weeks.Count; week++)
        {
            var sum = new TextBlock { Style = (Style)FindResource("Small"), TextWrapping = TextWrapping.NoWrap };
            var number = new Run(weeks.Squats(week).ToString(CultureInfo.InvariantCulture));
            number.SetResourceReference(TextElement.ForegroundProperty, "Chalk");
            sum.Inlines.AddRange(new Inline[] { new Run(weeks.Name(week) + "  "), number });
            WeekSums.Children.Add(sum);
        }
        Overview.Visibility = WeeksText.Visibility = weeks.IsEmpty ? Visibility.Collapsed : Visibility.Visible;
        ShowDay();
    }

    /// <summary>What happened on the day that is pointed at. Otherwise what the lights mean.</summary>
    private void ShowDay() => WeeksText.Text = Recent.About ?? Texts.PerLight(Recent.Weeks!.PerLight);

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

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not string what) return;
        _settings.Change(s => s.NeverWaitWhen = [.. s.NeverWaitWhen.Where(w => w != what)]);
        BusySwitch.Focus(); // the button is gone, and the keyboard shouldn't start over at the top
    }

    private void Camera_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_showing && CameraPicker.SelectedItem is CameraInfo camera) _settings.Change(s => s.Camera = camera.Id);
    }

    private void Theme_Picked(Choice choice) => _settings.Change(choice.PutIn);

    private void Try_Click(object sender, RoutedEventArgs e) => TryWanted?.Invoke();
}
