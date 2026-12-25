using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using GimmeTen.Services;
using GimmeTen.UI;
using Microsoft.Win32;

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

    /// <summary>What the mouse and the space bar do.</summary>
    private static void Click(ButtonBase button) =>
        typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(button, null);

    /// <summary>What a screen reader does, and Windows when it is told to by voice.</summary>
    private static void Turn(ToggleButton toggle) =>
        ((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(toggle).GetPattern(PatternInterface.Toggle)).Toggle();

    [Theory]
    [InlineData("PostponeSwitch", nameof(Settings.AllowPostpone), false)]
    [InlineData("PostponeSwitch", nameof(Settings.AllowPostpone), true)]
    [InlineData("BusySwitch", nameof(Settings.WaitWhileBusy), false)]
    [InlineData("BusySwitch", nameof(Settings.WaitWhileBusy), true)]
    [InlineData("ShowCameraSwitch", nameof(Settings.ShowCamera), false)]
    [InlineData("ShowCameraSwitch", nameof(Settings.ShowCamera), true)]
    [InlineData("SoundSwitch", nameof(Settings.Sound), false)]
    [InlineData("SoundSwitch", nameof(Settings.Sound), true)]
    public Task A_switch_changes_its_own_value_and_no_other(string name, string value, bool byVoice) => Ui.Run(() =>
    {
        void Press(CheckBox c) { if (byVoice) Turn(c); else Click(c); }
        string[] switches = [nameof(Settings.AllowPostpone), nameof(Settings.WaitWhileBusy), nameof(Settings.ShowCamera), nameof(Settings.Sound)];
        bool IsOn(string v) => (bool)typeof(Settings).GetProperty(v)!.GetValue(Store().Current)!;
        var window = Open(Store());
        // Meanwhile somebody edits the file: everything off.
        Store().Change(s => s.AllowPostpone = s.WaitWhileBusy = s.ShowCamera = s.Sound = false);

        var control = (CheckBox)window.FindName(name);
        Press(control); // off, as far as the window knows
        Assert.DoesNotContain(switches, IsOn);
        Press(control);

        Assert.Equal([value], switches.Where(IsOn));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task It_starts_with_Windows_when_the_switch_says_so(bool byVoice) => Ui.Run(() =>
    {
        string path = $@"Software\GimmeTen-test-{Guid.NewGuid():n}";
        AutoStart.User = Registry.CurrentUser.CreateSubKey(path);
        try
        {
            var control = (CheckBox)Open(Store()).FindName("AutoStartSwitch");
            foreach (bool on in new[] { true, false, true })
            {
                if (byVoice) Turn(control); else Click(control);
                Assert.Equal(on, AutoStart.Read(AutoStart.User, Environment.ProcessPath));
                Assert.Equal(on, control.IsChecked);
            }
        }
        finally
        {
            AutoStart.User.Dispose();
            AutoStart.User = Registry.CurrentUser;
            Registry.CurrentUser.DeleteSubKeyTree(path);
        }
    });

    private static IEnumerable<AutomationPeer> Below(AutomationPeer peer) => (peer.GetChildren() ?? []).SelectMany(p => Below(p).Prepend(p));

    /// <summary>What a screen reader finds in there first. A window does the same with what is in it.</summary>
    private static IEnumerable<AutomationPeer> First(DependencyObject part) =>
        part is UIElement element && UIElementAutomationPeer.CreatePeerForElement(element) is { } peer ? [peer]
        : Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(part)).SelectMany(i => First(VisualTreeHelper.GetChild(part, i)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task A_screen_reader_finds_nothing_without_a_name(bool welcome) => Ui.Run(() =>
    {
        var settings = Store();
        settings.Change(s => s.NeverWaitWhen = [Obs]);
        new StatsStore(Path.Combine(Folder, "stats.json")).Record(BreakOutcome.Completed, 10, DateTime.Now);
        var content = Ui.Inside(welcome ? new WelcomeWindow(settings.Current) : Open(settings));
        Ui.Fit(content, 1200, 900, 1);

        var parts = First(content).SelectMany(p => Below(p).Prepend(p)).ToArray();
        Assert.Contains(parts, p => p.GetAutomationControlType() == AutomationControlType.Button);
        var nameless = parts.Where(p => string.IsNullOrWhiteSpace(p.GetName())).Select(p => p.GetAutomationControlType()).ToHashSet();
        nameless.Remove(AutomationControlType.ScrollBar);
        nameless.Remove(AutomationControlType.Pane); // what can be scrolled
        Assert.Empty(nameless);
    });

    /// <summary>On a small screen or with larger letters there is no room for everything. Then the picture gives way first.</summary>
    /// <param name="wide">The screen without the taskbar, like the height.</param>
    [Theory]
    [InlineData(1536, 816, 1, 204, 204)]
    [InlineData(1093, 566, 1, 90, 160)] // a laptop with 1366 x 768 at 125%
    [InlineData(1024, 720, 1.5, 0, 0)]
    [InlineData(1536, 816, 2.25, 0, 0)]
    public Task What_can_be_chosen_in_the_first_window_can_always_be_seen(double wide, double high, double text, double pictureFrom, double pictureTo) => Ui.RunWith(null, text, () =>
    {
        var usual = Look.AskScreen;
        Look.AskScreen = () => new Size(wide, high);
        try
        {
            var content = Ui.Inside(new WelcomeWindow(new Settings()));
            var size = Ui.Measure(content, new Size(double.PositiveInfinity, double.PositiveInfinity), 1);
            Ui.Fit(content, (int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height), 1);
            Ui.Draw(content, $"first-{wide}x{high}-{text * 100}", 1);

            Assert.InRange(content.ActualHeight, 100, high);
            Assert.InRange(content.ActualWidth, 100, wide);
            var room = new Rect(content.RenderSize);
            foreach (string name in new[] { "AutoStartSwitch", "TryButton", "LaterButton" })
            {
                var control = All<ButtonBase>(content).Single(b => b.Name == name);
                Assert.True(room.Contains(control.TransformToAncestor(content).TransformBounds(new Rect(control.RenderSize))), name);
            }
            Assert.InRange(All<SquattingBlind>(content).Single().ActualHeight, pictureFrom, pictureTo);
            // Only the largest letters need more room than there is without the picture.
            Assert.Equal(text > 2, All<ScrollViewer>(content).First().ScrollableHeight > 0);
        }
        finally { Look.AskScreen = usual; }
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
