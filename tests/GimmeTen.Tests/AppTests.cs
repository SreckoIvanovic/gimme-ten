using System.Diagnostics;

namespace GimmeTen.Tests;

// Whole breaks in the app itself, see HiddenApp. Each one takes its time, so each has a class of its own: those run at once.

public class WholeBreakTests : TempFolder
{
    [Fact]
    public async Task Three_squats_and_the_screen_is_free_again()
    {
        Write("settings.json", "{ \"RecordBreaks\": true }");
        using var app = new HiddenApp(Folder, "--demo", "--no-camera");

        Assert.Equal(0, await app.Ended());

        var end = await app.Wrote("Break ended: Completed, 3 squats");
        Assert.InRange(await app.Wrote("Camera off"), end, end.AddSeconds(1));
        Assert.DoesNotContain(app.Log, l => l.Text.Contains("error"));

        // Played back, what was kept of it gives the same squats.
        using var reader = File.OpenText(Assert.Single(Directory.GetFiles(Path.Combine(Folder, "recordings"))));
        var recording = HeadRecording.Load(reader);
        var counter = new SquatCounter();
        foreach (var s in recording.Samples) counter.Add(s.ToFrame());
        Assert.Equal((3, 3), (recording.Squats, counter.Count));
    }
}

public class TwoScreensTests : TempFolder
{
    [Fact]
    public Task All_screens_are_covered() => Task.WhenAll(
        AllAreCovered("Shutter"),  // in a window that moves
        AllAreCovered("Bridges")); // in one that can be seen through at first

    private async Task AllAreCovered(string look)
    {
        Write($@"{look}\settings.json", $$"""{ "Scene": "{{look}}", "Theme": "{{look}}" }""");
        using var app = new HiddenApp(Path.Combine(Folder, look), "--demo", "--no-camera", "--two-screens");

        await app.Wrote("Camera on");
        await Task.Delay(3000); // until everything has come all the way
        var covers = app.Windows("Gimme Ten").OrderBy(c => c.X).ToList();

        Assert.Equal(2, covers.Count);
        Assert.Equal(covers[0], covers[1] with { X = covers[0].X, Width = covers[0].Width }); // side by side
        Assert.Equal(covers[0].X + covers[0].Width, covers[1].X);
        await app.Wrote($"Covering {covers[0].Width}x{covers[0].Height} at 0,0 and {covers[1].Width}x{covers[1].Height} at {covers[1].X},0");

        Assert.Equal(0, await app.Ended());
        await app.Wrote("Break ended: Completed, 3 squats");
        Assert.DoesNotContain(app.Log, l => l.Text.Contains("error"));
    }
}

public class SilentCameraTests : TempFolder
{
    [Fact]
    public async Task The_camera_goes_off_as_soon_as_the_squats_are_on_their_honor()
    {
        using var app = new HiddenApp(Folder, "--demo", "--no-camera=silent");
        var begin = await app.Wrote("Break: 3 squats");

        // After ten seconds without a picture it is given up, and then there are eighteen more for the squats.
        Assert.InRange((await app.Wrote("Camera off") - begin).TotalSeconds, 9, 14);

        Assert.DoesNotContain(app.Log, l => l.Text.StartsWith("Break ended"));
    }
}

public class HangingAppTests : TempFolder
{
    [Fact]
    public async Task An_app_that_hangs_gives_the_screen_back()
    {
        using var app = new HiddenApp(Folder, "--demo", "--no-camera", "--hang");

        Assert.NotEqual(0, await app.Ended());

        var begin = await app.Wrote("Break: 3 squats");
        Assert.InRange((await app.Wrote("Watchdog: ") - begin).TotalSeconds, 14, 20);
    }
}

public class HangingAllDayTests : TempFolder
{
    [Fact]
    public async Task An_app_that_hangs_starts_again()
    {
        using var app = await HangInABreak(Folder);

        await app.Wrote("Started (pid ", times: 2);

        // The new one works: it still opens its settings for the next copy.
        await app.PressInSettings("Try 3 squats");
        await app.Wrote("Break: 3 squats", times: 2);
    }

    internal static int Starts(HiddenApp app) => app.Log.Count(l => l.Text.StartsWith("Started (pid "));

    /// <summary>As it runs all day, and not only for one break.</summary>
    internal static async Task<HiddenApp> HangInABreak(string folder, params string[] switches)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "settings.json"), "{ \"Welcomed\": true }");
        var app = new HiddenApp(folder, ["--no-camera", "--hang", .. switches]);
        try
        {
            await app.Wrote("Started (pid "); // or the other copy could be the first one
            await app.PressInSettings("Try 3 squats");
            Assert.NotEqual(0, await app.Ended());
            return app;
        }
        catch { app.Dispose(); throw; }
    }
}

public class HangingAgainTests : TempFolder
{
    [Fact]
    public async Task An_app_that_hangs_a_second_time_stays_away()
    {
        using var app = await HangingAllDayTests.HangInABreak(Folder, "--again");

        await Task.Delay(3000);

        Assert.Equal(1, HangingAllDayTests.Starts(app));
    }
}

public class StartingAgainTests : TempFolder
{
    /// <summary>Windows says that a process is gone a moment before it has closed what belonged to it.</summary>
    [Fact]
    public async Task The_new_one_waits_until_the_last_one_has_let_go_of_everything()
    {
        using var dies = new ManualResetEventSlim();
        var last = new Thread(() => { using var running = new Mutex(true, App.NameFor(Folder) + ".Running"); dies.Wait(); });
        last.Start();
        try
        {
            using var app = new HiddenApp(Folder, "--no-camera", "--again");
            await Task.Delay(3000);
            Assert.Empty(app.Log);

            dies.Set();

            await app.Wrote("Started (pid ");
        }
        finally { dies.Set(); }
    }
}

public class SigningOutTests : TempFolder
{
    [Fact]
    public async Task In_the_middle_of_a_break_the_camera_goes_off_first()
    {
        Write("settings.json", "{ \"Welcomed\": true }");
        using var app = new HiddenApp(Folder, "--no-camera");
        await app.Wrote("Started (pid ");
        await app.PressInSettings("Try 3 squats");
        await app.Wrote("Camera on");
        await Task.Delay(2000);

        await app.SignOut();

        Assert.Equal(0, await app.Ended(10));
        Assert.True(await app.Wrote("Break ended: Interrupted") <= await app.Wrote("Camera off"));
        await app.Wrote("Exit (code 0)");
        Assert.DoesNotContain(app.Log, l => l.Text.Contains("error"));
    }

    [Fact]
    public async Task The_first_window_comes_again_next_time()
    {
        using var app = new HiddenApp(Folder, "--no-camera");
        await app.Wrote("Started (pid ");
        for (int i = 0; i < 100 && app.Windows("Gimme Ten").Count == 0; i++) await Task.Delay(100);

        await app.SignOut();

        Assert.Equal(0, await app.Ended(10));
        await app.Wrote("Exit (code 0)");
        Assert.DoesNotContain(app.Log, l => l.Text.Contains("error"));
        Assert.False(new SettingsStore(Path.Combine(Folder, "settings.json")).Current.Welcomed);
    }
}

public class FailingAppTests : TempFolder
{
    [Fact]
    public async Task During_a_break_it_goes_before_other_programs_and_afterwards_it_does_not()
    {
        Write("settings.json", "{ \"Welcomed\": true }");
        using var app = new HiddenApp(Folder, "--no-camera", "--fail"); // that ends the break after five seconds
        await app.Wrote("Started (pid ");
        Assert.Equal(ProcessPriorityClass.Normal, app.Priority);

        await app.PressInSettings("Try 3 squats");
        await app.Wrote("Camera on");
        Assert.Equal(ProcessPriorityClass.AboveNormal, app.Priority);

        await app.Wrote("Break ended: Interrupted");
        for (int i = 0; i < 50 && app.Priority != ProcessPriorityClass.Normal; i++) await Task.Delay(100);
        Assert.Equal(ProcessPriorityClass.Normal, app.Priority);
    }

    [Fact]
    public async Task An_app_in_which_something_goes_wrong_gives_the_screen_back()
    {
        using var app = new HiddenApp(Folder, "--demo", "--no-camera", "--fail");

        Assert.Equal(0, await app.Ended());

        var begin = await app.Wrote("Break: 3 squats");
        Assert.InRange((await app.Wrote("Break ended: Interrupted") - begin).TotalSeconds, 4.5, 7);
        await app.Wrote("Camera off");
        Assert.Single(app.Log, l => l.Text.StartsWith("UI error"));
    }
}
