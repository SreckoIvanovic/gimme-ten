using GimmeTen.Services;

namespace GimmeTen.Camera;

/// <summary>Plays recorded numbers instead of a camera, at the speed they were recorded.</summary>
internal sealed class RecordedHeadSource(HeadRecording recording) : IHeadSource
{
    private readonly CancellationTokenSource _stop = new();
    private Task _playing = Task.CompletedTask;

    public event Action<HeadSample>? Sampled;
    public event Action<CameraPicture>? PictureReady { add { } remove { } }
    public event Action<CameraProblem>? Failed { add { } remove { } }

    public string CameraId => "";

    public Task StartAsync()
    {
        Log.Write("Camera on: only recorded numbers");
        _playing = Task.Run(PlayAsync);
        return Task.CompletedTask;
    }

    private async Task PlayAsync()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var sample in recording.Samples)
        {
            double wait = sample.Seconds - clock.Elapsed.TotalSeconds;
            if (wait > 0) await Task.Delay(TimeSpan.FromSeconds(wait), _stop.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (_stop.IsCancellationRequested) return;
            Sampled?.Invoke(sample);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        await _playing.ConfigureAwait(false);
        Log.Write("Camera off");
    }

    /// <summary>The recording that comes with the app: someone sits, gets up, steps back and starts squatting.</summary>
    public static HeadRecording Demo()
    {
        using var stream = typeof(RecordedHeadSource).Assembly.GetManifestResourceStream("GimmeTen.demo-squats.csv")!;
        using var reader = new StreamReader(stream);
        return HeadRecording.Load(reader);
    }
}

/// <summary>A camera that fails in a chosen way, for seeing what the app does then.</summary>
internal sealed class BrokenHeadSource(FakeCamera kind) : IHeadSource
{
    public event Action<HeadSample>? Sampled { add { } remove { } }
    public event Action<CameraPicture>? PictureReady { add { } remove { } }
    public event Action<CameraProblem>? Failed { add { } remove { } }

    public string CameraId => "";

    public Task StartAsync()
    {
        switch (kind)
        {
            case FakeCamera.Busy: throw new CameraException(CameraProblem.Busy, "pretending that another app has the camera");
            case FakeCamera.Denied: throw new CameraException(CameraProblem.Denied, "pretending that the camera is not allowed");
            case FakeCamera.Missing: throw new CameraException(CameraProblem.Missing, "pretending that there is no camera");
        }
        Log.Write("Camera on: one that never sends a picture");
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        if (kind == FakeCamera.Silent) Log.Write("Camera off");
        return ValueTask.CompletedTask;
    }
}
