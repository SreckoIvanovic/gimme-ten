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

public class FailingAppTests : TempFolder
{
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
