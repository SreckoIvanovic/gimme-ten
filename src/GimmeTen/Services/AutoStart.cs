using Microsoft.Win32;

namespace GimmeTen.Services;

/// <summary>
/// Start with Windows. Windows itself keeps this setting (it can be changed in Task Manager too), so it is always asked
/// and never remembered here.
/// </summary>
internal static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string Name = "GimmeTen";
    private const string TaskId = "GimmeTenStartup"; // must match the TaskId in the Store manifest

    /// <summary>Tests have a key of their own.</summary>
    internal static RegistryKey User { get; set; } = Registry.CurrentUser;

    public static async Task<bool> IsOnAsync()
    {
        try
        {
            if (NativeMethods.IsPackaged())
            {
                var task = await Windows.ApplicationModel.StartupTask.GetAsync(TaskId);
                return task.State is Windows.ApplicationModel.StartupTaskState.Enabled or Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
            }
            return Read(User, Environment.ProcessPath);
        }
        catch (Exception ex)
        {
            Log.Write("Start with Windows: " + ex.Message);
            return false;
        }
    }

    /// <param name="user">HKEY_CURRENT_USER, or something that stands in for it in a test.</param>
    internal static bool Read(RegistryKey user, string? program)
    {
        using var run = user.OpenSubKey(RunKey);
        using var approved = user.OpenSubKey(ApprovedKey);
        return IsOn(run?.GetValue(Name) as string, approved?.GetValue(Name) as byte[], program);
    }

    internal static void Write(RegistryKey user, string? program, bool on)
    {
        using var run = user.CreateSubKey(RunKey);
        if (on) run.SetValue(Name, $"\"{program}\""); else run.DeleteValue(Name, false);
        using var approved = user.OpenSubKey(ApprovedKey, writable: true);
        approved?.DeleteValue(Name, false);
    }

    /// <param name="approved">Task Manager's own list: an odd first byte means switched off there.</param>
    internal static bool IsOn(string? command, byte[]? approved, string? program) =>
        command != null && program != null && command.Trim('"').Equals(program, StringComparison.OrdinalIgnoreCase)
        && (approved is not { Length: > 0 } || (approved[0] & 1) == 0);

    /// <returns>Whether it is on afterwards: Windows can refuse if it was switched off in Task Manager.</returns>
    public static async Task<bool> SetAsync(bool on)
    {
        try
        {
            if (NativeMethods.IsPackaged())
            {
                var task = await Windows.ApplicationModel.StartupTask.GetAsync(TaskId);
                if (on) await task.RequestEnableAsync(); else task.Disable();
            }
            else Write(User, Environment.ProcessPath, on);
        }
        catch (Exception ex) { Log.Write("Start with Windows: " + ex.Message); }
        bool now = await IsOnAsync();
        Log.Write($"Start with Windows: {(now ? "on" : "off")}");
        return now;
    }
}
