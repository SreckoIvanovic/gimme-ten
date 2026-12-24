using System.Diagnostics;
using Microsoft.Win32;

namespace GimmeTen.Services;

/// <summary>One app in the list Windows keeps of who used the camera or the microphone.</summary>
/// <param name="App">Package family name, or the path of the program with # instead of \.</param>
internal readonly record struct DeviceUse(string App, bool Packaged, long Started, long Stopped);

/// <summary>Calls, films, games and presentations: no time for squats. Only looks at who uses a device, never at the device.</summary>
internal sealed class BusyDetector
{
    private const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
    // Parts of Windows that fill the screen and belong to no app.
    private static readonly string[] Shell =
        ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "ForegroundStaging", "MultitaskingViewFrame"];

    private readonly string _self = (Environment.ProcessPath ?? "").Replace('\\', '#');

    /// <summary>What is going on, in words for the menu, or null.</summary>
    public string? Reason()
    {
        try { return Call() ?? Fullscreen(); }
        catch (Exception ex)
        {
            Log.Write("Busy: " + ex.Message);
            return null;
        }
    }

    private string? Call()
    {
        var boot = DateTime.Now - NativeMethods.Uptime;
        foreach (string device in new[] { "microphone", "webcam" })
            if (Using(ReadUses(device), _self, boot.ToFileTime(), IsRunning) is { } app)
                return $"{app} is using the {(device == "webcam" ? "camera" : "microphone")}";
        return null;
    }

    /// <summary>The first app that has the device right now, other than this one.</summary>
    /// <param name="boot">Entries from before the computer was started are leftovers of apps that crashed.</param>
    internal static string? Using(IEnumerable<DeviceUse> uses, string self, long boot, Func<string, bool> isRunning)
    {
        foreach (var use in uses)
        {
            if (use.Started == 0 || use.Stopped != 0 || use.Started < boot) continue;
            if (use.Packaged) return use.App.Split('_')[0].Split('.')[^1];
            string name = Path.GetFileNameWithoutExtension(use.App.Replace('#', '\\'));
            if (use.App.Equals(self, StringComparison.OrdinalIgnoreCase) || !isRunning(name)) continue;
            return name.Length > 0 ? char.ToUpperInvariant(name[0]) + name[1..] : name;
        }
        return null;
    }

    private static IEnumerable<DeviceUse> ReadUses(string device)
    {
        using var root = Registry.CurrentUser.OpenSubKey(Store + device);
        if (root == null) yield break;
        foreach (string name in root.GetSubKeyNames())
        {
            using var key = root.OpenSubKey(name);
            if (key == null) continue;
            if (name != "NonPackaged") { yield return Read(key, name, true); continue; }
            foreach (string program in key.GetSubKeyNames())
            {
                using var entry = key.OpenSubKey(program);
                if (entry != null) yield return Read(entry, program, false);
            }
        }
    }

    // The Store build of this app is in the list under its package, which never matches the path of the program. Breaks
    // are not looked for during a break, and that is the only time it uses the camera.
    private static DeviceUse Read(RegistryKey key, string app, bool packaged) =>
        new(app, packaged, key.GetValue("LastUsedTimeStart") as long? ?? 0, key.GetValue("LastUsedTimeStop") as long? ?? 0);

    private static bool IsRunning(string name)
    {
        var found = Process.GetProcessesByName(name);
        foreach (var p in found) p.Dispose();
        return found.Length > 0;
    }

    private static string? Fullscreen()
    {
        const string reason = "something fills the screen";
        if (NativeMethods.NotificationState is 3 or 4) return reason;
        var window = NativeMethods.GetForegroundWindow();
        if (window == IntPtr.Zero || Shell.Contains(NativeMethods.ClassName(window))) return null;
        NativeMethods.GetWindowThreadProcessId(window, out uint process);
        return process != Environment.ProcessId && NativeMethods.IsFullscreen(window) ? reason : null;
    }
}
