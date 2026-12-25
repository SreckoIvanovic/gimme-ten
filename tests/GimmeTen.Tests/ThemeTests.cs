using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GimmeTen.UI;

namespace GimmeTen.Tests;

/// <summary>Which theme is nice is a matter of taste. That it can be read is not.</summary>
public class ThemeTests : TempFolder
{
    public static TheoryData<string> Names => [.. Themes.All.Select(t => t.Name)];

    [Fact]
    public void Each_is_another_kind_of_blind()
    {
        Assert.Equal("Shutter", Themes.All[0].Name); // the usual one comes first
        Assert.Distinct(Themes.All.Select(t => t.Name.ToLowerInvariant()));
        Assert.Distinct(Themes.All.Select(t => t.About));
        Assert.Distinct(Themes.All.Select(t => t.Weave));
        Assert.DoesNotContain(Weave.Bars, Themes.All.Select(t => t.Weave)); // that one belongs to the contrast themes
    }

    [Theory]
    [InlineData("Neon", "Neon")]
    [InlineData("trellis", "Trellis")]
    [InlineData("", "Shutter")]
    [InlineData("From a newer version", "Shutter")]
    public void A_name_that_nobody_knows_means_the_usual_one(string name, string expected) => Assert.Equal(expected, Themes.Named(name).Name);

    /// <summary>4.5 to 1 is what the web guidelines ask for letters, 3 to 1 for everything else that has to be seen.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public Task Colours_can_be_told_from_what_is_behind_them(string name) => Ui.Run(() => HasContrast(Themes.Named(name)));

    internal static void HasContrast(Theme theme)
    {
        var brushes = Look.Brushes(theme);
        Rgb[] Of(string key) => brushes[key] is GradientBrush shade ? [.. shade.GradientStops.Select(s => Look.Of(s.Color))] : [Look.Of(((SolidColorBrush)brushes[key]).Color)];
        void Check(string front, Rgb colour, double atLeast, params string[] behind) => Assert.All(behind.SelectMany(Of), b =>
            Assert.True(DaylightTests.Contrast(colour, b) >= atLeast, $"{front} on {b}: {DaylightTests.Contrast(colour, b):0.0}"));

        string[] slats = ["Slat", "SlatShade", "Rail", "RailShade"];
        Check("Chalk", theme.Chalk, 7, [.. slats, "Room"]);
        Check("Haze", theme.Haze, 4.5, [.. slats, "Room"]);
        Check("Outline", theme.Outline, 3, [.. slats, "Room"]);
        Check("Chalk", theme.Chalk, 4.5, "Picked");
        foreach (var light in Enumerable.Range(0, 24 * 60).Select(m => theme.Sky.At(TimeOnly.MinValue.AddMinutes(m))))
        {
            Check("Light", light.Middle, 3, slats);
            Assert.True(DaylightTests.Contrast(theme.OnLight, light.Middle) >= 4.5, $"Letters on {light.Middle}: {DaylightTests.Contrast(theme.OnLight, light.Middle):0.0}");
        }
    }

    /// <summary>From two metres, or without glasses, the slots and the slats around them become one colour. The number has to stand out even then.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public async Task The_number_can_be_seen_from_afar(string name)
    {
        foreach (int hour in new[] { 2, 6, 9, 13, 19 })
            await Ui.RunIn(Themes.Named(name), () =>
            {
                var usual = Look.AskTime; // not earlier: before the first test it is still the real time
                Look.AskTime = () => new DateTime(2026, 12, 25, hour, 30, 0);
                try
                {
                    var view = LookTests.Show(LookTests.States["counting"](), true, 1280, 720, 1);
                    var (number, around) = Brightness(view.Blind(), Ui.Draw(view, $"theme-{name}-{hour:00}", 1), 1280);
                    double contrast = (Math.Max(number, around) + 0.05) / (Math.Min(number, around) + 0.05);
                    Assert.True(contrast >= 2, $"At {hour}:30 it is {contrast:0.00}");
                }
                finally { Look.AskTime = usual; }
            });
    }

    /// <summary>How bright the slats with the number are, all in all, and how bright those are that are far from every light.</summary>
    private static (double Number, double Around) Brightness(Blind blind, byte[] pixels, int width)
    {
        var (grid, light) = (blind.Grid!, blind.Light);
        int parts = light.Columns / grid.Columns;
        double At(int row, int column) => row < 0 || column < 0 || row >= grid.Rows || column >= grid.Columns ? 0 : Enumerable.Range(column * parts, parts).Min(c => light[row, c]);
        double most = Enumerable.Range(0, grid.Rows).Max(r => Enumerable.Range(grid.Columns / 2, grid.Columns / 2).Max(c => At(r, c)));
        List<double> number = [], around = [];
        for (int r = 1; r < grid.Rows; r++)
            for (int c = grid.Columns / 2; c < grid.Columns - 1; c++)
            {
                bool lit = At(r, c) > 0.95 * most;
                if (!lit && Enumerable.Range(-3, 7).Any(y => Enumerable.Range(-3, 7).Any(x => At(r + y, c + x) > 0))) continue;
                for (int y = grid.Top + r * grid.Pitch; y < grid.Top + (r + 1) * grid.Pitch; y++)
                    for (int x = grid.Left + c * grid.Gap; x < grid.Left + (c + 1) * grid.Gap; x++)
                    {
                        int i = (y * width + x) * 4;
                        (lit ? number : around).Add(new Rgb(pixels[i + 2], pixels[i + 1], pixels[i]).Luminance);
                    }
            }
        return (number.Average(), around.Average());
    }

    [Theory]
    [MemberData(nameof(Names))]
    public Task Everything_fits_and_the_slats_are_sharp(string name) => Ui.RunIn(Themes.Named(name), () =>
    {
        foreach (string state in new[] { "ready", "down", "done" })
        {
            var view = LookTests.Show(LookTests.States[state](), true, 1920, 1080, 1.25);
            Ui.Draw(view, $"theme-{name}-{state}", 1.25);
            LookTests.Fits(view, state);
        }
        foreach (var (window, inside) in LookTests.Windows(Folder, 1.5))
        {
            Ui.Draw(inside, $"theme-{name}-{window}", 1.5);
            Assert.InRange(inside.ActualHeight, 100, 640);
        }
        foreach (var (width, height, scale) in new[] { (1920, 1080, 1.25), (1366, 768, 1), (2560, 1600, 1.5) }) LookTests.IsSharp(width, height, scale);
    });

    /// <summary>In the settings and in the README all of them hang next to each other.</summary>
    [Fact]
    public async Task A_sample_looks_like_the_real_one()
    {
        foreach (var (i, theme) in Themes.All.Index())
        {
            byte[] sample = [], real = [];
            await Ui.Run(() => sample = Draw(new() { Theme = theme }, $"sample-{theme.Name}"));
            await Ui.RunIn(theme, () => real = Draw(new(), $"sample-{theme.Name}-real"));
            Assert.True(sample.SequenceEqual(real), theme.Name);

            byte[] Draw(SquattingBlind blind, string name)
            {
                (blind.Number, blind.Slats, blind.Above, blind.Below) = (i + 1, 14, 1, 1);
                Ui.Fit(blind, 400, 480, 1);
                return Ui.Draw(blind, name, 1);
            }
        }
    }

    // ---- choosing one --------------------------------------------------------------------------------------------

    private static RadioButton[] Samples(SettingsWindow window) => [.. window.ThemePicker.Samples.Children.Cast<RadioButton>()];
    private static string Chosen(SettingsWindow window) => Samples(window).Single(s => s.IsChecked == true).Tag is Choice choice ? choice.Name : "";

    [Fact]
    public Task Choosing_one_changes_everything_at_once() => Ui.Run(() =>
    {
        string file = Path.Combine(Folder, "settings.json");
        var settings = new SettingsStore(file);
        // The same three lines as in App.xaml.cs.
        Look.AskScene = () => Scenes.Named(settings.Current.Scene);
        Look.AskTheme = () => Themes.Named(settings.Current.Theme);
        settings.Changed += _ => Look.Update();
        try
        {
            var window = new SettingsWindow(settings, new StatsStore(Path.Combine(Folder, "stats.json")));
            Assert.Equal("Shutter", Chosen(window));

            foreach (string name in new[] { "Neon", "Lift", "Balloon", "Shutter", "Bridges", "Riad" })
            {
                var choice = Choice.All.Single(c => c.Name == name);
                Samples(window).Single(s => ReferenceEquals(s.Tag, choice)).IsChecked = true;

                Assert.Equal(name, Chosen(window));
                Assert.Same(choice.Scene, Look.Scene);
                Assert.Equal(Look.Of((choice.Theme ?? choice.Scene.Theme!).Chalk), ((SolidColorBrush)window.Foreground).Color);
                Assert.Equal(choice.About, window.ThemePicker.About.Text);
                var shown = Assert.Single(window.ThemePicker.Opening.Children.Cast<FrameworkElement>());
                Assert.Equal(choice.About, System.Windows.Automation.AutomationProperties.GetName(shown));
                Assert.Same(choice, Choice.In(new SettingsStore(file).Current)); // also after a restart
            }
        }
        finally
        {
            (Look.AskScene, Look.AskTheme) = (() => Scenes.Blind, () => Themes.Shutter);
            Look.Update();
        }
    });

    /// <summary>For the people all of them are themes, so no two may have the same name.</summary>
    [Fact]
    public void Each_choice_is_something_else()
    {
        Assert.Equal(Themes.All.Count + Scenes.All.Count - 1, Choice.All.Count);
        Assert.Distinct(Choice.All.Select(c => c.Name.ToLowerInvariant()));
        Assert.Same(Choice.All[0], Choice.In(new Settings()));
        Assert.All(Choice.All, choice =>
        {
            var settings = new Settings { Scene = "Lift", Theme = "Reed" };
            choice.PutIn(settings);
            Assert.Same(choice, Choice.In(settings));
        });
    }

    /// <summary>It shows what would be chosen, and not what is in use.</summary>
    [Fact]
    public async Task A_sample_stays_the_same_whatever_is_chosen()
    {
        var seen = new Dictionary<string, byte[]>();
        foreach (var choice in new[] { Choice.All[0], Choice.All[7], Choice.All[^1] })
            await Ui.Run(() =>
            {
                var window = Settings();
                var inside = Fitted(window);
                window.ThemePicker.Show(choice, 10);
                inside.UpdateLayout();
                foreach (var sample in Samples(window))
                {
                    string name = ((Choice)sample.Tag).Name;
                    var pixels = Ui.Draw((FrameworkElement)sample.Content, $"small-{name}", 1);
                    Assert.True(pixels.Where((_, i) => i % 4 != 3).Distinct().Count() > 8, $"{name}: there is nothing to see");
                    if (!seen.TryAdd(name, pixels)) Assert.True(seen[name].SequenceEqual(pixels), $"{name} looks different while {choice.Name} is in use");
                }
            });
        Assert.Equal(Choice.All.Count, seen.Count);
    }

    /// <summary>Otherwise the picture above it would get smaller and larger again with every choice.</summary>
    [Fact]
    public Task What_it_says_about_one_fits_into_one_line() => Ui.Run(() =>
    {
        var window = Settings();
        var inside = Fitted(window);
        Assert.Single(Choice.All.Select(choice =>
        {
            window.ThemePicker.Show(choice, 10);
            inside.UpdateLayout();
            return window.ThemePicker.Label.ActualHeight;
        }).Distinct());
    });

    [Theory]
    [InlineData(1, true)]
    [InlineData(1.5, true)]
    [InlineData(2.25, false)]
    public Task The_samples_are_next_to_the_list_or_in_it(double text, bool beside) => Ui.RunWith(null, text, () =>
    {
        var window = Settings();
        var inside = Fitted(window);
        Ui.Draw(inside, $"text-{text * 100}-settings-all", 1);

        Assert.Equal(beside, window.ThemePicker.Beside);
        Assert.InRange(inside.ActualWidth, 546 * text - 1, 1536);
        var picker = new Rect(window.ThemePicker.TranslatePoint(new Point(), window.All), window.ThemePicker.RenderSize);
        Assert.Equal(beside ? 548 : 0, picker.X, 0.5);
        double below = window.Head.ActualHeight + window.Head.Margin.Bottom; // what was done is above both
        Assert.Equal(beside ? below : below + window.Rows.ActualHeight, picker.Y, 0.5);
        Assert.All(Samples(window), s =>
        {
            var sample = new Rect(s.TranslatePoint(new Point(), window.All), s.RenderSize);
            Assert.True(picker.Contains(sample), $"{((Choice)s.Tag).Name}: {sample} in {picker}");
            Assert.True(((FrameworkElement)s.Content).ActualWidth < s.ActualWidth, "There is no room between two samples");
        });
    });

    /// <summary>It has only four colours, so all themes would look the same.</summary>
    [Fact]
    public Task In_a_contrast_theme_there_is_nothing_to_choose() => Ui.RunWith(new(Colors.Black, Colors.White, Colors.Cyan, Colors.Black), 1, () =>
    {
        var window = Settings();

        Assert.Equal(Visibility.Collapsed, window.ThemePicker.Visibility);
        Assert.Equal(window.Rows.Width, window.All.Width);
    });

    /// <summary>What is in it, as if it was scrolled all the way down.</summary>
    private static FrameworkElement Fitted(SettingsWindow window)
    {
        var inside = Ui.Inside(window);
        inside.MaxHeight = double.PositiveInfinity;
        var size = Ui.Measure(inside, new Size(1536, double.PositiveInfinity), 1);
        Ui.Fit(inside, (int)size.Width, (int)size.Height, 1);
        return inside;
    }

    private SettingsWindow Settings() => new(new SettingsStore(Path.Combine(Folder, "settings.json")), new StatsStore(Path.Combine(Folder, "stats.json")));
}
