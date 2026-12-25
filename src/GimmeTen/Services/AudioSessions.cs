using System.Runtime.InteropServices;

namespace GimmeTen.Services;

/// <summary>
/// Which programs are recording from a microphone or playing sound right now. This asks Windows for its lists of audio sessions,
/// like the volume mixer does. The microphone itself is never opened.
/// </summary>
internal static class AudioSessions
{
    private const int Render = 0, Capture = 1; // eRender: speakers, eCapture: microphones
    private const uint ActiveDevices = 1;   // DEVICE_STATE_ACTIVE
    private const uint InProcess = 1;       // CLSCTX_INPROC_SERVER
    private const int Active = 1;           // AudioSessionStateActive

    /// <summary>Process ids. An app that is only open but not recording is not among them.</summary>
    public static IReadOnlyCollection<int> Recording() => Users(Capture);

    /// <summary>Process ids.</summary>
    public static IReadOnlyCollection<int> Playing() => Users(Render);

    private static IReadOnlyCollection<int> Users(int direction)
    {
        using var enumerator = new Com<IMMDeviceEnumerator>(new MMDeviceEnumerator());
        using var devices = new Com<IMMDeviceCollection>(enumerator.Object.EnumAudioEndpoints(direction, ActiveDevices));
        return Each((int)devices.Object.GetCount(), (d, users) =>
        {
            using var device = new Com<IMMDevice>(devices.Object.Item((uint)d));
            using var manager = new Com<IAudioSessionManager2>(device.Object.Activate(typeof(IAudioSessionManager2).GUID, InProcess, IntPtr.Zero));
            using var sessions = new Com<IAudioSessionEnumerator>(manager.Object.GetSessionEnumerator());
            for (int s = 0; s < sessions.Object.GetCount(); s++)
            {
                using var session = new Com<IAudioSessionControl2>(sessions.Object.GetSession(s));
                if (session.Object.GetState() == Active) users.Add((int)session.Object.GetProcessId());
            }
        });
    }

    /// <summary>One device that can't answer, maybe because it is just being unplugged, doesn't hide what the others say.</summary>
    internal static IReadOnlyCollection<int> Each(int devices, Action<int, HashSet<int>> ask)
    {
        var users = new HashSet<int>();
        Exception? problem = null;
        for (int d = 0; d < devices; d++)
        {
            try { ask(d, users); }
            catch (Exception ex) { problem = ex; }
        }
        return users.Count == 0 && problem != null ? throw problem : users;
    }

    /// <summary>Lets go of a Windows object right away: this is asked every few seconds, all day.</summary>
    private readonly struct Com<T>(object o) : IDisposable where T : class
    {
        public T Object { get; } = (T)o;
        public void Dispose() => Marshal.ReleaseComObject(Object);
    }

    // ---- mmdeviceapi.h and audiopolicy.h. The order of the methods matters, the ones not used here are only named. ----

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [return: MarshalAs(UnmanagedType.IUnknown)] object EnumAudioEndpoints(int dataFlow, uint stateMask);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        uint GetCount();
        [return: MarshalAs(UnmanagedType.IUnknown)] object Item(uint index);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [return: MarshalAs(UnmanagedType.IUnknown)] object Activate(in Guid iid, uint context, IntPtr parameters);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        void GetAudioSessionControl();
        void GetSimpleAudioVolume();
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetSessionEnumerator();
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        int GetCount();
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetSession(int index);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        int GetState();
        void GetDisplayName();
        void SetDisplayName();
        void GetIconPath();
        void SetIconPath();
        void GetGroupingParam();
        void SetGroupingParam();
        void RegisterAudioSessionNotification();
        void UnregisterAudioSessionNotification();
        void GetSessionIdentifier();
        void GetSessionInstanceIdentifier();
        uint GetProcessId();
    }
}
