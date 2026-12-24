namespace GimmeTen.Camera;

public enum CameraProblem
{
    /// <summary>There is no camera.</summary>
    Missing,
    /// <summary>Windows doesn't let the app use it.</summary>
    Denied,
    /// <summary>Another app is using it.</summary>
    Busy,
    /// <summary>Anything else: it doesn't start, or it stopped sending pictures.</summary>
    Failed,
}

public sealed class CameraException(CameraProblem problem, string message, Exception? inner = null) : Exception(message, inner)
{
    public CameraProblem Problem { get; } = problem;
}

/// <summary>A camera picture on its way to the screen: 4 bytes per pixel (blue, green, red, unused). Never saved.</summary>
public sealed record CameraPicture(byte[] Pixels, int Width, int Height);

/// <summary>
/// Watches the head. The real one is the camera; the others play recorded numbers.
/// Events come on a background thread. After DisposeAsync the camera is off, also when it was still starting.
/// </summary>
public interface IHeadSource : IAsyncDisposable
{
    event Action<HeadSample>? Sampled;
    event Action<CameraPicture>? PictureReady;
    /// <summary>It was working and stopped.</summary>
    event Action<CameraProblem>? Failed;

    /// <summary>For settings: the camera that was opened, empty when there is none.</summary>
    string CameraId { get; }

    /// <exception cref="CameraException">The camera could not be started.</exception>
    Task StartAsync();
}
