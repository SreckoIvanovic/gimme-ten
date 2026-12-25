using System.Runtime.InteropServices;

namespace GimmeTen.Services;

/// <summary>
/// Which programs are getting pictures from a camera right now. Windows tells by itself whenever that changes. The camera
/// is never opened for this.
/// </summary>
internal sealed class CameraWatch(Func<Action<int[]>, CameraWatch.IMonitor> create, TimeProvider? time = null)
{
    /// <summary>What reports to us. Windows, or something that stands in for it in a test.</summary>
    internal interface IMonitor
    {
        void Start();
        void Stop();
    }

    private static readonly TimeSpan AskAgainAfter = TimeSpan.FromMinutes(1), TryAgainAfter = TimeSpan.FromMinutes(10);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private volatile int[] _users = [];
    private IMonitor? _monitor;
    private long? _asked;

    public CameraWatch() : this(report => new WindowsMonitor(report)) { }

    /// <summary>Process ids. For background threads, one at a time: the first call wakes up the media part of Windows.</summary>
    public IReadOnlyCollection<int> Users()
    {
        var since = _asked is { } asked ? _time.GetElapsedTime(asked) : TimeSpan.MaxValue;
        if (_monitor == null)
        {
            // Some editions of Windows come without the media part. Others are only not ready yet, right after they have started.
            if (since < TryAgainAfter) return [];
            _asked = _time.GetTimestamp();
            var monitor = create(users => _users = users);
            monitor.Start();
            _monitor = monitor;
        }
        else if (_users.Length > 0 && since >= AskAgainAfter)
        {
            // Starting over brings a fresh report. One that got lost would otherwise hold back breaks forever.
            int[] users = _users;
            _asked = _time.GetTimestamp();
            try
            {
                _monitor.Stop();
                _monitor.Start();
            }
            catch
            {
                (_monitor, _users, _asked) = (null, [], null); // this one says nothing any more. The next look begins with a new one
                throw;
            }
            return users;
        }
        return _users;
    }

    private sealed class WindowsMonitor : IMonitor
    {
        private readonly IMFSensorActivityMonitor _monitor;

        public WindowsMonitor(Action<int[]> report)
        {
            Marshal.ThrowExceptionForHR(MFStartup(MediaFoundationVersion, NoSockets));
            _monitor = MFCreateSensorActivityMonitor(new Reports(report));
        }

        public void Start() => _monitor.Start();
        public void Stop() => _monitor.Stop();
    }

    /// <summary>Every report is complete: all cameras in use, and all programs that use them.</summary>
    private sealed class Reports(Action<int[]> report) : IMFSensorActivitiesReportCallback
    {
        public void OnActivitiesReport(IMFSensorActivitiesReport activities)
        {
            var users = new HashSet<int>();
            for (uint c = 0; c < activities.GetCount(); c++)
            {
                var camera = activities.GetActivityReport(c);
                for (uint p = 0; p < camera.GetProcessCount(); p++)
                {
                    // Programs that only look which cameras there are, like Discord when it starts, get no pictures.
                    var program = camera.GetProcessActivity(p);
                    if (program.GetStreamingState()) users.Add((int)program.GetProcessId());
                }
            }
            report([.. users]);
        }
    }

    // ---- mfidl.h. The order of the methods matters, the ones not used here are only named. ---------------------------

    private const uint MediaFoundationVersion = 0x00020070, NoSockets = 1;
    [DllImport("mfplat.dll")] private static extern int MFStartup(uint version, uint flags);
    [DllImport("mfsensorgroup.dll", PreserveSig = false)]
    private static extern IMFSensorActivityMonitor MFCreateSensorActivityMonitor(IMFSensorActivitiesReportCallback callback);

    [ComImport, Guid("D0CEF145-B3F4-4340-A2E5-7A5080CA05CB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFSensorActivityMonitor
    {
        void Start();
        void Stop();
    }

    [ComImport, Guid("DE5072EE-DBE3-46DC-8A87-B6F631194751"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFSensorActivitiesReportCallback
    {
        void OnActivitiesReport(IMFSensorActivitiesReport report);
    }

    [ComImport, Guid("683F7A5E-4A19-43CD-B1A9-DBF4AB3F7777"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFSensorActivitiesReport
    {
        uint GetCount();
        IMFSensorActivityReport GetActivityReport(uint index);
    }

    [ComImport, Guid("3E8C4BE1-A8C2-4528-90DE-2851BDE5FEAD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFSensorActivityReport
    {
        void GetFriendlyName();
        void GetSymbolicLink();
        uint GetProcessCount();
        IMFSensorProcessActivity GetProcessActivity(uint index);
    }

    [ComImport, Guid("39DC7F4A-B141-4719-813C-A7F46162A2B8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFSensorProcessActivity
    {
        uint GetProcessId();
        [return: MarshalAs(UnmanagedType.Bool)] bool GetStreamingState();
    }
}
