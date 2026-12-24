namespace GimmeTen.Camera;

internal static class HeadSources
{
    /// <summary>The only place that decides whether the real camera is used.</summary>
    /// <param name="cameras">Ids of cameras in the order in which they should be tried; others come after them.</param>
    public static IHeadSource Create(FakeCamera? fake, params string[] cameras) => fake switch
    {
        null => new CameraHeadSource(cameras),
        FakeCamera.Squats => new RecordedHeadSource(RecordedHeadSource.Demo()),
        FakeCamera.Nobody => new RecordedHeadSource(new HeadRecording(0, "nobody there",
            [.. Enumerable.Range(0, 15 * 600).Select(i => new HeadSample(i / 15.0, null, 1280, 720))])),
        _ => new BrokenHeadSource(fake.Value),
    };
}
