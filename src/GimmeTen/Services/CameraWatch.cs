using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GimmeTen.Services;

/// <summary>
/// Which programs are getting pictures from a camera right now. Windows tells by itself whenever that changes. The camera
/// is never opened for this.
/// </summary>
internal sealed class CameraWatch
{
    private const uint MediaFoundationVersion = 0x00020070, NoSockets = 1;
    private static readonly TimeSpan AskAgainAfter = TimeSpan.FromMinutes(1);

    private readonly Reports _reports = new();
    private IMFSensorActivityMonitor? _monitor;
    private bool _tried;
    private long _asked;

    /// <summary>Process ids. For background threads, one at a time: the first call wakes up the media part of Windows.</summary>
    public IReadOnlyCollection<int> Users()
    {
        if (!_tried)
        {
            _tried = true; // where it doesn't work, it never will: some editions of Windows come without the media part
            Marshal.ThrowExceptionForHR(MFStartup(MediaFoundationVersion, NoSockets));
            var monitor = MFCreateSensorActivityMonitor(_reports);
            monitor.Start();
            (_monitor, _asked) = (monitor, Stopwatch.GetTimestamp());
        }
        else if (_monitor != null && _reports.Users.Length > 0 && Stopwatch.GetElapsedTime(_asked) > AskAgainAfter)
        {
            // Starting over brings a fresh report. One that got lost would otherwise hold back breaks forever.
            _asked = Stopwatch.GetTimestamp();
            int[] users = _reports.Users;
            _monitor.Stop();
            _monitor.Start();
            return users;
        }
        return _reports.Users;
    }

    /// <summary>Every report is complete: all cameras in use, and all programs that use them.</summary>
    private sealed class Reports : IMFSensorActivitiesReportCallback
    {
        private volatile int[] _users = [];
        public int[] Users => _users;

        public void OnActivitiesReport(IMFSensorActivitiesReport report)
        {
            var users = new HashSet<int>();
            for (uint c = 0; c < report.GetCount(); c++)
            {
                var camera = report.GetActivityReport(c);
                for (uint p = 0; p < camera.GetProcessCount(); p++)
                {
                    // Programs that only look which cameras there are, like Discord when it starts, get no pictures.
                    var program = camera.GetProcessActivity(p);
                    if (program.GetStreamingState()) users.Add((int)program.GetProcessId());
                }
            }
            _users = [.. users];
        }
    }

    // ---- mfidl.h. The order of the methods matters, the ones not used here are only named. ---------------------------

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
