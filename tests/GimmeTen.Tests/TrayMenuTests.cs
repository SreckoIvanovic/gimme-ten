using System.ComponentModel;
using System.Reflection;
using GimmeTen.Services;
using GimmeTen.UI;
using Forms = System.Windows.Forms;

namespace GimmeTen.Tests;

/// <summary>The menu next to the clock, opened without ever showing up on the screen.</summary>
public class TrayMenuTests
{
    private static TrayIcon Open(TrayIcon tray)
    {
        typeof(Forms.ToolStripDropDown).GetMethod("OnOpening", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(tray.Menu, [new CancelEventArgs()]);
        return tray;
    }

    private static Forms.ToolStripMenuItem[] Items(TrayIcon tray) => [.. tray.Menu.Items.OfType<Forms.ToolStripMenuItem>().Where(i => i.Available)];

    [Theory]
    [InlineData(true, "Quit until Windows starts again, Quit and stay off")]
    [InlineData(false, "Quit")]
    public Task Says_how_long_quitting_lasts(bool startsWithWindows, string expected) => Ui.Run(() =>
    {
        using var tray = Open(new TrayIcon(() => Task.FromResult(startsWithWindows)));

        Assert.Equal(expected, string.Join(", ", Items(tray).Select(i => i.Text!).Where(text => text.StartsWith("Quit"))));
    });

    [Fact]
    public Task Asks_again_every_time_it_opens() => Ui.Run(() =>
    {
        bool startsWithWindows = true;
        using var tray = Open(new TrayIcon(() => Task.FromResult(startsWithWindows)));
        startsWithWindows = false; // switched off in the settings, or in Task Manager

        Open(tray);

        Assert.Equal("Quit", Items(tray)[^1].Text);
    });

    [Theory]
    [InlineData("Quit until Windows starts again", "quit")]
    [InlineData("Quit and stay off", "stay off")]
    public Task Each_way_of_quitting_does_what_it_says(string item, string expected) => Ui.Run(() =>
    {
        var happened = new List<string>();
        using var tray = Open(new TrayIcon(() => Task.FromResult(true)));
        tray.QuitWanted += () => happened.Add("quit");
        tray.StayOffWanted += () => happened.Add("stay off");

        Items(tray).Single(i => i.Text == item).PerformClick();

        Assert.Equal([expected], happened);
    });

    [Fact]
    public Task Offers_not_to_wait_for_a_program_again() => Ui.Run(() =>
    {
        var never = new List<string>();
        using var tray = Open(new TrayIcon(() => Task.FromResult(true)));
        tray.NeverWaitWanted += what => never.Add(what.ToString());
        Forms.ToolStripMenuItem? Offered(Busy? what)
        {
            tray.Fill(new TrayState("The break is waiting", 0, false, true, false, what));
            return Items(tray).SingleOrDefault(i => i.Text == "Never wait for this again");
        }

        Assert.Null(Offered(null));
        Assert.Null(Offered(new Busy(null, "fills the screen")));
        var item = Offered(new Busy("OBS Studio", "is using the microphone"))!;
        item.PerformClick();

        Assert.Equal(["OBS Studio is using the microphone"], never);
        Assert.Equal("Never wait when OBS Studio is using the microphone", item.AccessibleName);
        Assert.Null(Offered(null));
    });

    [Theory]
    [MemberData(nameof(ThemeTests.Names), MemberType = typeof(ThemeTests))]
    public Task Has_the_colours_of_the_theme(string name) => Ui.RunIn(Themes.Named(name), () =>
    {
        using var tray = Open(new TrayIcon(() => Task.FromResult(true)));
        using var picture = Draw(tray.Menu, $"menu-{name}");

        System.Drawing.Color Of(Rgb c) => System.Drawing.Color.FromArgb(c.R, c.G, c.B);
        Assert.Equal(Of(Look.Theme.Slat), picture.GetPixel(picture.Width / 2, 3));
        Assert.All(Items(tray), i => Assert.Equal(Of(Look.Theme.Chalk), i.ForeColor));
    });

    private static System.Drawing.Bitmap Draw(Forms.ContextMenuStrip menu, string name)
    {
        menu.Size = menu.GetPreferredSize(System.Drawing.Size.Empty);
        var picture = new System.Drawing.Bitmap(menu.Width, menu.Height);
        menu.DrawToBitmap(picture, new System.Drawing.Rectangle(System.Drawing.Point.Empty, menu.Size));
        Ui.Save(picture, name);
        return picture;
    }

    /// <summary>Then it looks like every other menu, and Windows Forms sees to the colours.</summary>
    [Fact]
    public Task In_a_contrast_theme_Windows_draws_it() => Ui.RunWith(new(default, default, default, default), 1, () =>
    {
        using var tray = Open(new TrayIcon(() => Task.FromResult(true)));

        Assert.Equal(Forms.ToolStripRenderMode.ManagerRenderMode, tray.Menu.RenderMode);
        Assert.All(Items(tray), i => Assert.Equal(Forms.Control.DefaultForeColor, i.ForeColor));
    });

    [Theory]
    [InlineData(1)]
    [InlineData(2.25)]
    public Task Every_text_fits(double textScale) => Ui.RunWith(null, textScale, () =>
    {
        using var tray = Open(new TrayIcon(() => Task.FromResult(true)));
        Draw(tray.Menu, $"menu-{textScale * 100}").Dispose();

        Assert.InRange(tray.Menu.Font.Size, 9.7 * textScale, 9.8 * textScale);
        Assert.All(Items(tray), i => Assert.InRange(Forms.TextRenderer.MeasureText(i.Text, i.Font).Width, 1, i.ContentRectangle.Width));
    });
}
