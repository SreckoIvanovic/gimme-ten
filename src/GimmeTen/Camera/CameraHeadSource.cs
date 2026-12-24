using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using GimmeTen.Services;
using Windows.Devices.Enumeration;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.FaceAnalysis;
using Windows.Media.MediaProperties;

namespace GimmeTen.Camera;

public sealed record CameraInfo(string Id, string Name)
{
    public override string ToString() => Name; // what the list and screen readers show
}

/// <summary>
/// The real camera. Every picture is looked at in memory by the face detector that comes with Windows and then dropped.
/// </summary>
internal sealed class CameraHeadSource(IReadOnlyList<string> preferred) : IHeadSource
{
    private const double SecondsBetweenDetections = 1 / 15.0;
    private const int PictureBuffers = 4; // the screen may still be copying the last one

    private sealed record Candidate(string Id, string Name, MediaFrameSourceGroup Group, string SourceId, int Rank);

    private readonly SemaphoreSlim _gate = new(1, 1); // starting and stopping never overlap
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly byte[][] _pictures = new byte[PictureBuffers][];
    private volatile bool _stopping;
    private MediaCapture? _capture;
    private MediaFrameReader? _reader;
    private FaceDetector? _detector;
    private byte[] _gray = [];
    private int _picture, _detecting;
    private double _nextDetection, _lastFaceAt;
    private FaceBox? _lastFace;

    public event Action<HeadSample>? Sampled;
    public event Action<CameraPicture>? PictureReady;
    public event Action<CameraProblem>? Failed;

    public string CameraId { get; private set; } = "";

    public static async Task<IReadOnlyList<CameraInfo>> ListAsync() =>
        [.. (await FindAsync([])).Select(c => new CameraInfo(c.Id, c.Name))];

    // Off the UI thread: opening a camera takes a second or two, just when the cover is moving.
    public Task StartAsync() => Task.Run(async () =>
    {
        await _gate.WaitAsync();
        try { await OpenFirstWorkingAsync(); }
        finally
        {
            if (_stopping) await CloseAsync();
            _gate.Release();
        }
    });

    /// <summary>Turns the camera off. If it is still starting, waits for that and then turns it off.</summary>
    public async ValueTask DisposeAsync()
    {
        _stopping = true;
        await _gate.WaitAsync().ConfigureAwait(false);
        try { await CloseAsync().ConfigureAwait(false); }
        finally { _gate.Release(); }
    }

    private async Task OpenFirstWorkingAsync()
    {
        if (!FaceDetector.IsSupported) throw new CameraException(CameraProblem.Failed, "this Windows has no face detector");
        _detector = await FaceDetector.CreateAsync();

        var cameras = await FindAsync(preferred);
        if (cameras.Count == 0) throw new CameraException(CameraProblem.Missing, "no camera found");

        CameraException? first = null;
        foreach (var camera in cameras)
        {
            // While another app has the camera, Windows may still let us watch the same picture without changing anything.
            foreach (var mode in new[] { MediaCaptureSharingMode.ExclusiveControl, MediaCaptureSharingMode.SharedReadOnly })
            {
                if (_stopping) return;
                try
                {
                    await OpenAsync(camera, mode);
                    CameraId = camera.Id;
                    Log.Write($"Camera on: {camera.Name} ({mode})");
                    return;
                }
                catch (CameraException ex)
                {
                    Log.Write($"Camera {camera.Name} ({mode}): {ex.Problem}, {ex.Message}");
                    await CloseAsync();
                    first ??= ex;
                    if (ex.Problem == CameraProblem.Denied) throw;
                    if (ex.Problem != CameraProblem.Busy) break;
                }
            }
        }
        throw first!;
    }

    private async Task OpenAsync(Candidate camera, MediaCaptureSharingMode mode)
    {
        try
        {
            _capture = new MediaCapture();
            _capture.Failed += OnCaptureFailed;
            await _capture.InitializeAsync(new MediaCaptureInitializationSettings
            {
                SourceGroup = camera.Group,
                SharingMode = mode,
                MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                StreamingCaptureMode = StreamingCaptureMode.Video, // never the microphone
            });

            var source = _capture.FrameSources[camera.SourceId];
            if (mode == MediaCaptureSharingMode.ExclusiveControl && BestFormat(source) is { } format) await source.SetFormatAsync(format);

            _reader = await _capture.CreateFrameReaderAsync(source, MediaEncodingSubtypes.Bgra8);
            _reader.AcquisitionMode = MediaFrameReaderAcquisitionMode.Realtime; // late frames are dropped, not queued
            _reader.FrameArrived += OnFrame;
            var status = await _reader.StartAsync();
            if (status != MediaFrameReaderStartStatus.Success)
            {
                bool taken = status is MediaFrameReaderStartStatus.ExclusiveControlNotAvailable or MediaFrameReaderStartStatus.DeviceNotAvailable;
                throw new CameraException(taken ? CameraProblem.Busy : CameraProblem.Failed, "reader: " + status);
            }
        }
        catch (Exception ex) when (ex is not CameraException)
        {
            throw new CameraException(Classify(ex), $"0x{ex.HResult:X8} {ex.Message.Trim()}", ex);
        }
    }

    private async Task CloseAsync()
    {
        var (reader, capture) = (_reader, _capture);
        (_reader, _capture) = (null, null);
        if (reader != null)
        {
            reader.FrameArrived -= OnFrame;
            try { await reader.StopAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false); }
            catch (Exception ex) { Log.Write("Stopping the camera: " + ex.Message); }
            reader.Dispose();
        }
        if (capture != null)
        {
            capture.Failed -= OnCaptureFailed;
            capture.Dispose();
            Log.Write("Camera off");
        }
    }

    internal static CameraProblem Classify(Exception ex) => (uint)ex.HResult switch
    {
        0x80070005 => CameraProblem.Denied,   // access denied
        0xC00DABE0 => CameraProblem.Missing,  // no capture devices are available
        0xC00D3704 => CameraProblem.Busy,     // MF_E_HW_MFT_FAILED_START_STREAMING: what Windows says when it is taken
        0xC00D3EA3 => CameraProblem.Busy,     // MF_E_VIDEO_RECORDING_DEVICE_PREEMPTED
        0x80070020 => CameraProblem.Busy,     // sharing violation
        0x800700AA => CameraProblem.Busy,     // the requested resource is in use
        _ => CameraProblem.Failed,
    };

    private void OnCaptureFailed(MediaCapture sender, MediaCaptureFailedEventArgs e)
    {
        if (_stopping) return;
        Log.Write($"Camera stopped: 0x{e.Code:X8} {e.Message}");
        Failed?.Invoke(e.Code == 0xC00D3EA3 ? CameraProblem.Busy : CameraProblem.Failed);
    }

    // ---- choosing ------------------------------------------------------------------------------------------------

    private static async Task<IReadOnlyList<Candidate>> FindAsync(IReadOnlyList<string> preferred)
    {
        var found = new List<Candidate>();
        foreach (var group in await MediaFrameSourceGroup.FindAllAsync())
        {
            // Color only: the infrared camera for Windows Hello is of no use here.
            var info = group.SourceInfos.Where(i => i.SourceKind == MediaFrameSourceKind.Color)
                .OrderBy(i => i.MediaStreamType == MediaStreamType.VideoPreview ? 0 : 1).FirstOrDefault();
            if (info == null) continue;

            int chosen = Enumerable.Range(0, preferred.Count).FirstOrDefault(i => preferred[i] == group.Id, -1);
            int rank = chosen >= 0 ? chosen
                : IsVirtual(group.Id) ? 300
                : info.DeviceInformation?.EnclosureLocation?.Panel == Panel.Front ? 100
                : 200;
            found.Add(new Candidate(group.Id, group.DisplayName, group, info.Id, rank));
        }
        return [.. found.OrderBy(c => c.Rank)];
    }

    /// <summary>Cameras made by software (OBS and the like) show anything but the person in front of the screen.</summary>
    internal static bool IsVirtual(string id) =>
        id.Contains("VCAMDEVAPI", StringComparison.OrdinalIgnoreCase) || id.Contains(@"\ROOT#", StringComparison.OrdinalIgnoreCase);

    /// <summary>The one closest to 1280x720 that sends at least 15 pictures per second.</summary>
    private static MediaFrameFormat? BestFormat(MediaFrameSource source) => source.SupportedFormats
        .Where(f => f.VideoFormat != null && FramesPerSecond(f) >= 14.9)
        .OrderBy(f => Math.Abs((long)f.VideoFormat.Width - 1280) + Math.Abs((long)f.VideoFormat.Height - 720))
        .ThenBy(f => Math.Abs(FramesPerSecond(f) - 30))
        .ThenBy(f => f.Subtype.Equals("NV12", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
        .FirstOrDefault();

    private static double FramesPerSecond(MediaFrameFormat f) => f.FrameRate.Denominator == 0 ? 0 : (double)f.FrameRate.Numerator / f.FrameRate.Denominator;

    // ---- frames, on a background thread --------------------------------------------------------------------------

    private void OnFrame(MediaFrameReader sender, MediaFrameArrivedEventArgs e)
    {
        if (_stopping) return;
        try
        {
            using var frame = sender.TryAcquireLatestFrame();
            using var original = frame?.VideoMediaFrame?.SoftwareBitmap;
            if (original == null) return;
            double now = _clock.Elapsed.TotalSeconds;

            using var converted = original.BitmapPixelFormat == BitmapPixelFormat.Bgra8 ? null
                : SoftwareBitmap.Convert(original, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
            var bitmap = converted ?? original;
            int width = bitmap.PixelWidth, height = bitmap.PixelHeight, bytes = width * height * 4;

            _picture = (_picture + 1) % PictureBuffers;
            if (_pictures[_picture]?.Length != bytes) _pictures[_picture] = new byte[bytes];
            byte[] pixels = _pictures[_picture];
            bitmap.CopyToBuffer(pixels.AsBuffer());
            PictureReady?.Invoke(new CameraPicture(pixels, width, height));

            if (now < _nextDetection || Interlocked.Exchange(ref _detecting, 1) == 1) return;
            _nextDetection = now + SecondsBetweenDetections;
            ToGray(pixels, width * height);
            _ = DetectAsync(now, width, height);
        }
        catch (Exception ex) { Log.Write("Camera frame: " + ex.Message); }
    }

    private void ToGray(byte[] pixels, int count)
    {
        if (_gray.Length != count) _gray = new byte[count];
        for (int i = 0, p = 0; i < count; i++, p += 4)
            _gray[i] = (byte)((pixels[p] * 29 + pixels[p + 1] * 150 + pixels[p + 2] * 77) >> 8);
    }

    private async Task DetectAsync(double seconds, int width, int height)
    {
        try
        {
            using var picture = SoftwareBitmap.CreateCopyFromBuffer(_gray.AsBuffer(), BitmapPixelFormat.Gray8, width, height);
            var faces = await _detector!.DetectFacesAsync(picture);
            var face = FacePicker.Pick([.. faces.Select(f => new FaceBox(f.FaceBox.X, f.FaceBox.Y, f.FaceBox.Width, f.FaceBox.Height))],
                _lastFace, seconds - _lastFaceAt);
            if (face != null) (_lastFace, _lastFaceAt) = (face, seconds);
            if (!_stopping) Sampled?.Invoke(new HeadSample(seconds, face, width, height));
        }
        catch (Exception ex) { Log.Write("Face detection: " + ex.Message); }
        finally { Volatile.Write(ref _detecting, 0); }
    }
}
