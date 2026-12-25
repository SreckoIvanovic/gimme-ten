using Windows.Security.Authorization.AppCapabilityAccess;

namespace GimmeTen.Services;

/// <summary>
/// Whether Windows lets the app use the camera. For an app from the Store, Windows may ask the person, and it does so when the camera
/// is opened for the first time. That would be in the middle of a break, so the app asks for the question before that. None of this
/// turns the camera on.
/// </summary>
internal static class CameraAccess
{
    /// <summary>Does nothing where there is nothing to ask: outside of the Store, one switch in Windows counts for all apps.</summary>
    /// <param name="ask">False: only writes into the log how things are.</param>
    public static async Task CheckAsync(bool ask)
    {
        if (!NativeMethods.IsPackaged()) return;
        try
        {
            var camera = AppCapability.Create("webcam");
            var access = camera.CheckAccess();
            Log.Write($"The camera is {access}");
            if (ask && access == AppCapabilityAccessStatus.UserPromptRequired) Log.Write($"Asked for the camera, now it is {await camera.RequestAccessAsync()}");
        }
        catch (Exception ex) { Log.Write("Camera access: " + ex.Message); }
    }
}
