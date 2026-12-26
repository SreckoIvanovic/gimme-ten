using GimmeTen.Services;
using static GimmeTen.Tests.Person;

namespace GimmeTen.Tests;

public class SquatNotesTests : TempFolder
{
    private static List<string> Notes(int squats, IEnumerable<HeadSample> samples, out string? summary)
    {
        var counter = new SquatCounter();
        var session = new BreakSession(squats, counter: counter);
        var notes = new SquatNotes(counter);
        var all = new List<string>();
        session.Counted += n => all.Add($"squat {n}, {notes.Counted()}");
        foreach (var s in samples)
        {
            session.Tick(s.Seconds);
            session.See(s);
            if (notes.See(s) is { } note) all.Add(note);
        }
        summary = notes.Summary;
        return all;
    }

    private static List<string> Notes(IEnumerable<HeadFrame> frames, int height = 720) => Notes(10, frames.Select(f =>
        new HeadSample(f.Seconds, f.CenterY is { } y && y + f.FaceHeight / 2 < height ? new FaceBox(600, y - f.FaceHeight / 2, f.FaceHeight, f.FaceHeight) : null, 1280, height)), out _);

    [Fact]
    public void Say_how_deep_every_squat_was_and_how_much_room_it_had() => Assert.Collection(
        Notes(new Person().Moves(8, Squats(depth: 2.2, count: 2))),
        n => Assert.Matches(@"^stands still, the face is (9|10)\d pixels high, room for 5\.\d$", n),
        n => Assert.Matches(@"^squat 1, 2\.[012] deep, the face (0\.9|1\.[01]) times as big, room for 5\.\d$", n),
        n => Assert.Matches(@"^squat 2, 2\.[012] deep, the face (0\.9|1\.[01]) times as big, room for 5\.\d$", n));

    // The first one counts as soon as it is clear where the person stands. How deep it was is only known then too.
    [Theory]
    [InlineData(1, 2.0)] // stands still after it
    [InlineData(3, 0.0)] // goes on with the next one
    public void Say_it_about_the_first_one_too_when_nobody_waits_for_it(int squats, double rest)
    {
        static double Near(double t) => 1 - Ease((t - 0.2) / 1.7);
        var down = Squats(seconds: 2.2, start: 1.3, count: squats, rest: rest);

        var notes = Notes(new Person { Face = 90 }.Moves(10, t => 2.6 * Near(t) + down(t), t => 1 + 1.9 * Near(t)));

        string squat = @" 2\.[0-3] deep, the face (0\.9|1\.[01]) times as big, room for 5\.\d";
        string[] expected = [@"stands still, the face is 26\d pixels high, room for 1\.\d", "moved, so it starts over", "squat 1," + squat,
            @"started at once, the face is (8|9)\d pixels high, room for 5\.\d", .. Enumerable.Range(2, squats - 1).Select(i => $"squat {i}," + squat)];
        Assert.Matches($"^{string.Join('\n', expected)}$", string.Join('\n', notes));
    }

    [Fact]
    public void Say_why_one_did_not_count()
    {
        void Say(string expected, List<string> notes) =>
            Assert.True(notes.Any(n => System.Text.RegularExpressions.Regex.IsMatch(n, $"^{expected}$")), string.Join('\n', notes));

        Say(@"not a squat: 1\.[12] deep, the face (0\.9|1\.[01]) times as big, room for 5\.\d", Notes(new Person().Moves(8, Squats(depth: 1.2, count: 1))));
        Say(@"not a squat: 1\.[56] deep, the face 1\.[789] times as big, room for 4\.9", Notes(new Person().Moves(8, Squats(depth: 1.6, count: 1), t => 1 + Squats(depth: 0.8, count: 1)(t))));
        Say(@"out of sight for [12]\.\d s, room for 1\.\d", Notes(new Person().Moves(8, Squats(depth: 2.8, count: 1)), 380)); // it ends below the picture
        Say("moved, so it starts over", Notes(new Person().Moves(8, _ => 0, t => 1 + Ease(t - 3))));
    }

    [Fact]
    public void Say_nothing_about_someone_who_just_stands_there() =>
        Assert.Single(Notes(new Person { Noise = 0.15 }.Moves(60, t => 0.3 * Math.Sin(t))));

    [Fact]
    public void Say_nothing_at_all_without_pictures()
    {
        Assert.Empty(Notes(10, [], out string? summary));
        Assert.Null(summary);
    }

    [Fact]
    public void Say_how_light_it_was()
    {
        Notes(3, [new(0, null, 1280, 720, 30), new(0.1, null, 1280, 720), new(0.2, new FaceBox(600, 200, 90, 90), 1280, 720, 50)], out string? summary);

        Assert.Equal("a face in 33% of 3 pictures, 3 of them a second, 40 of 255 bright", summary);
    }

    /// <summary>Real people. A squat that was counted is not called anything else as well.</summary>
    [Theory]
    [InlineData("real-2m-5.csv", "a face in 95% of 205 pictures, 10 of them a second")]
    [InlineData("real-2m-10.csv", "a face in 83% of 274 pictures, 8 of them a second")]
    [InlineData("real-1.5m-10.csv", "a face in 86% of 346 pictures, 8 of them a second")]
    [InlineData("real-1m-10.csv", "a face in 93% of 928 pictures, 13 of them a second")]
    public void Say_the_same_about_real_squats_as_the_counter(string file, string expected)
    {
        using var reader = File.OpenText(Path.Combine(AppContext.BaseDirectory, "Recordings", file));
        var recording = HeadRecording.Load(reader);

        var notes = Notes(recording.Squats, recording.Samples, out string? summary);

        var squats = notes.Where(n => n.StartsWith("squat ")).ToArray();
        Assert.Equal(recording.Squats, squats.Length);
        Assert.DoesNotContain(notes[notes.IndexOf(squats[0])..], n => n.StartsWith("not a squat") || n.StartsWith("a squat"));
        Assert.Equal(expected, summary);
    }

    // ---- recordings ----------------------------------------------------------------------------------------------

    [Fact]
    public void Only_the_last_breaks_are_kept_and_other_recordings_stay()
    {
        var recordings = new BreakRecordings(Folder);
        Write("2026-12-25_014500_squats-10_2-m.csv", "from the camera check window");
        var first = new DateTime(2026, 12, 25, 16, 44, 0);

        for (int i = 0; i < BreakRecordings.Kept + 3; i++) recordings.Save(new HeadRecording(i, "", []), first.AddHours(i));

        var files = Directory.GetFiles(Folder).Select(Path.GetFileName).Order().ToArray();
        Assert.Equal(BreakRecordings.Kept + 1, files.Length);
        Assert.Equal("2026-12-25_014500_squats-10_2-m.csv", files[0]);
        Assert.Equal("break_2026-12-25_194400_squats-3.csv", files[1]);
        Assert.Equal("break_2026-12-26_144400_squats-22.csv", files[^1]);
    }
}
