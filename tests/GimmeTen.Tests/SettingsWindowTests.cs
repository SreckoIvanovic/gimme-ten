using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using GimmeTen.UI;

namespace GimmeTen.Tests;

public class SettingsWindowTests : TempFolder
{
    private const string Obs = "OBS Studio is using the microphone", Game = "Elden Ring fills the screen";

    private SettingsStore Store() => new(Path.Combine(Folder, "settings.json"));
    private SettingsWindow Open(SettingsStore settings) => new(settings, new StatsStore(Path.Combine(Folder, "stats.json")));

    private static IEnumerable<T> All<T>(DependencyObject part) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(part); i++)
        {
            var child = VisualTreeHelper.GetChild(part, i);
            if (child is T found) yield return found;
            foreach (var below in All<T>(child)) yield return below;
        }
    }

    private static void Click(ButtonBase button)
    {
        if (button is ToggleButton toggle) toggle.IsChecked = toggle.IsChecked != true;
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
    }

    [Theory]
    [InlineData("PostponeSwitch", nameof(Settings.AllowPostpone))]
    [InlineData("BusySwitch", nameof(Settings.WaitWhileBusy))]
    [InlineData("ShowCameraSwitch", nameof(Settings.ShowCamera))]
    [InlineData("SoundSwitch", nameof(Settings.Sound))]
    public Task A_switch_changes_its_own_value_and_no_other(string name, string value) => Ui.Run(() =>
    {
        string[] switches = [nameof(Settings.AllowPostpone), nameof(Settings.WaitWhileBusy), nameof(Settings.ShowCamera), nameof(Settings.Sound)];
        bool IsOn(string v) => (bool)typeof(Settings).GetProperty(v)!.GetValue(Store().Current)!;
        var window = Open(Store());
        // Meanwhile somebody edits the file: everything off.
        Store().Change(s => s.AllowPostpone = s.WaitWhileBusy = s.ShowCamera = s.Sound = false);

        var control = (CheckBox)window.FindName(name);
        Click(control); // off, as far as the window knows
        Assert.DoesNotContain(switches, IsOn);
        Click(control);

        Assert.Equal([value], switches.Where(IsOn));
    });

    [Fact]
    public Task What_breaks_never_wait_for_can_be_taken_back() => Ui.Run(() =>
    {
        var settings = Store();
        settings.Change(s => s.NeverWaitWhen = [Obs, Game]);
        var window = Open(settings);
        var content = Ui.Inside(window);
        void Lay() { Ui.Measure(content, new Size(2000, 2000), 1); content.Arrange(new Rect(content.DesiredSize)); content.UpdateLayout(); }
        string[] Rows() { Lay(); return [.. All<TextBlock>(content).Select(t => t.Text).Where(t => t.StartsWith("But not when"))]; }

        Assert.Equal([$"But not when {Obs}", $"But not when {Game}"], Rows());
        Ui.Draw(content, "settings-exceptions", 1);

        Click(All<Button>(content).First(b => b.Content is "Remove"));
        Assert.Equal([Game], Store().Current.NeverWaitWhen);
        Assert.Equal([$"But not when {Game}"], Rows());

        settings.Change(s => s.WaitWhileBusy = false); // then there is nothing to except
        Assert.Empty(Rows());
    });
}
