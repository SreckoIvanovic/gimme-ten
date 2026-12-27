using System.Runtime.InteropServices;

namespace GimmeTen.Services;

/// <summary>
/// Whether the screen is on. Newer laptops go to sleep without telling the apps, and those just run on for a while. That the
/// screen went dark is all they hear of it.
/// </summary>
internal sealed class ScreenPower : IDisposable
{
    private const uint DEVICE_NOTIFY_CALLBACK = 2, PBT_POWERSETTINGCHANGE = 0x8013;
    internal static readonly Guid SessionDisplayStatus = new("2b84c20e-ad23-4ddf-93db-05ffbd7efca5");

    private delegate uint Callback(IntPtr context, uint type, IntPtr setting);
    [StructLayout(LayoutKind.Sequential)] private struct Subscriber { public Callback Callback; public IntPtr Context; }
    /// <summary>0 = off, 1 = on, 2 = dimmed.</summary>
    [StructLayout(LayoutKind.Sequential)] internal struct PowerSetting { public Guid Id; public uint Length, Value; }
    [DllImport("powrprof.dll")] private static extern uint PowerSettingRegisterNotification(in Guid setting, uint flags, in Subscriber subscriber, out IntPtr registration);
    [DllImport("powrprof.dll")] private static extern uint PowerSettingUnregisterNotification(IntPtr registration);

    private const long On = -1, Unknown = -2;
    private static readonly TimeSpan Moment = TimeSpan.FromSeconds(1);

    private readonly Callback _callback; // Windows keeps only its address
    private readonly IntPtr _registration;
    private long _offSince = Unknown; // on the clock of NativeMethods.Uptime; changes on a thread of Windows

    public ScreenPower()
    {
        _callback = OnChange;
        uint error = PowerSettingRegisterNotification(SessionDisplayStatus, DEVICE_NOTIFY_CALLBACK, new Subscriber { Callback = _callback }, out _registration);
        if (error != 0) Log.Write($"Windows won't say when the screen is off: error {error}");
    }

    /// <summary>Raised on a thread of Windows.</summary>
    public event Action? TurnedOff;

    /// <summary>Windows says it once at the beginning, and then after every change.</summary>
    internal bool IsKnown => Interlocked.Read(ref _offSince) != Unknown;

    public bool IsOff => Interlocked.Read(ref _offSince) is >= 0 and var since && StaysOff(TimeSpan.FromTicks(since), NativeMethods.Uptime - NativeMethods.Idle);

    /// <summary>A touch turns it on again. That counts even if Windows didn't get around to saying so, or there would be no more breaks.</summary>
    internal static bool StaysOff(TimeSpan since, TimeSpan touched) => touched <= since + Moment;

    internal uint OnChange(IntPtr context, uint type, IntPtr setting)
    {
        if (type != PBT_POWERSETTINGCHANGE) return 0;
        var now = Marshal.PtrToStructure<PowerSetting>(setting);
        if (now.Id != SessionDisplayStatus) return 0;
        bool off = now.Value == 0, wasOff = Interlocked.Exchange(ref _offSince, off ? NativeMethods.Uptime.Ticks : On) >= 0;
        if (off == wasOff) return 0;
        Log.Write(off ? "The screen is off" : "The screen is on again");
        if (off) TurnedOff?.Invoke();
        return 0;
    }

    public void Dispose()
    {
        if (_registration != IntPtr.Zero) PowerSettingUnregisterNotification(_registration);
    }
}
