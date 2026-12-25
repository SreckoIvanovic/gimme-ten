using Windows.Security.Authorization.AppCapabilityAccess;

namespace GimmeTen.Services;

/// <summary>
/// Whether Windows lets the app use the camera. Windows 11 asks the person about every app from the Store, in the middle of the screen
/// and as soon as the app opens the camera. That would be in the middle of a break, so the app has it asked before the first one. None
/// of this turns the camera on.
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
