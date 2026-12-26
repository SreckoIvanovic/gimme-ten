using System.Runtime.InteropServices;
using GimmeTen.Camera;

namespace GimmeTen.Tests;

/// <summary>Everything around the camera that works without one. No test may ever open a camera.</summary>
public class CameraTests
{
    // ---- recordings ----------------------------------------------------------------------------------------------

    [Fact]
    public void A_recording_survives_saving_and_loading_in_any_language()
    {
        var before = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("sr-Latn-BA"); // writes 1,5
            var recording = new HeadRecording(10, "2 m, daylight", [new(0.067, new FaceBox(1.5, 2, 80, 80.5), 1280, 720), new(0.133, null, 1280, 720, Light: 17.5), new(0.2, new FaceBox(400, 2, 80, 80), 1280, 720, 60, Who: 1)]);
            var text = new StringWriter();

            recording.Save(text);
            var loaded = HeadRecording.Load(new StringReader(text.ToString()));

            Assert.Equal((10, "2 m, daylight"), (loaded.Squats, loaded.Note));
            Assert.Equal(recording.Samples, loaded.Samples);
        }
        finally { Thread.CurrentThread.CurrentCulture = before; }
    }

    public static TheoryData<string> RecordingFiles => [.. Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Recordings"), "*.csv").Select(f => Path.GetFileName(f))];

    /// <summary>Recordings made with the camera check window, dropped into the Recordings folder.</summary>
    [Theory]
    [MemberData(nameof(RecordingFiles))]
    public void Recorded_squats_are_counted(string file)
    {
        using var reader = File.OpenText(Path.Combine(AppContext.BaseDirectory, "Recordings", file));
        var recording = HeadRecording.Load(reader);
        var counter = new SquatCounter();

        foreach (var s in recording.Samples) counter.Add(s.ToFrame());

        Assert.Equal(recording.Squats, counter.Count);
    }

    // ---- sources without a camera --------------------------------------------------------------------------------

    [Fact]
    public async Task The_recorded_source_plays_everything_in_order()
    {
        HeadSample[] samples = [.. Enumerable.Range(0, 20).Select(i => new HeadSample(i / 100.0, null, 1280, 720))];
        var seen = new List<HeadSample>();
        var done = new TaskCompletionSource();
        await using var source = new RecordedHeadSource(new HeadRecording(0, "", samples));
        source.Sampled += s => { seen.Add(s); if (seen.Count == samples.Length) done.SetResult(); };

        await source.StartAsync();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(samples, seen);
    }

    [Fact]
    public async Task Nothing_comes_after_the_source_is_closed()
    {
        int seen = 0;
        var source = HeadSources.Create(FakeCamera.Nobody);
        source.Sampled += _ => Interlocked.Increment(ref seen);
        await source.StartAsync();

        await source.DisposeAsync();
        int atClose = seen;
        await Task.Delay(200);

        Assert.Equal(atClose, seen);
    }

    [Theory]
    [InlineData(FakeCamera.Busy, CameraProblem.Busy)]
    [InlineData(FakeCamera.Denied, CameraProblem.Denied)]
    [InlineData(FakeCamera.Missing, CameraProblem.Missing)]
    public async Task Fake_cameras_fail_like_real_ones(FakeCamera kind, CameraProblem problem)
    {
        await using var source = HeadSources.Create(kind);

        var ex = await Assert.ThrowsAsync<CameraException>(source.StartAsync);

        Assert.Equal(problem, ex.Problem);
    }

    // ---- what Windows says ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0x80070005, CameraProblem.Denied)]
    [InlineData(0xC00DABE0, CameraProblem.Missing)]
    [InlineData(0xC00D3704, CameraProblem.Busy)]
    [InlineData(0xC00D3EA3, CameraProblem.Busy)]
    [InlineData(0x80004005, CameraProblem.Failed)]
    public void Windows_errors_are_understood(uint code, CameraProblem problem) =>
        Assert.Equal(problem, CameraHeadSource.Classify(new COMException("", unchecked((int)code))));

    [Fact]
    public void Access_denied_comes_as_its_own_exception() =>
        Assert.Equal(CameraProblem.Denied, CameraHeadSource.Classify(new UnauthorizedAccessException()));

    [Theory]
    [InlineData(@"\\?\USB#VID_1234&PID_5678&MI_00#6&1a2b3c4&0&0000#{e5323777-f976-4f5b-9b55-b94699c46e44}\GLOBAL", false)]
    [InlineData(@"\\?\SWD#VCAMDEVAPI#b1a1#{e5323777-f976-4f5b-9b55-b94699c46e44}\GLOBAL", true)]
    public void Virtual_cameras_are_recognized(string id, bool isVirtual) => Assert.Equal(isVirtual, CameraHeadSource.IsVirtual(id));
}
