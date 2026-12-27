using Microsoft.Win32;

namespace GimmeTen.Services;

/// <summary>Whether someone is at the computer.</summary>
internal sealed class ActivityMonitor : IDisposable
{
    private readonly ScreenPower _screen = new();
    private volatile bool _locked;

    public ActivityMonitor()
    {
        SystemEvents.SessionSwitch += OnSession;
        SystemEvents.PowerModeChanged += OnPower;
        _screen.TurnedOff += () => Left?.Invoke();
    }

    /// <summary>The screen is being locked or went dark, or the computer is going to sleep.</summary>
    public event Action? Left;

    public Activity Look(bool busy, bool watching) => new(NativeMethods.Uptime, NativeMethods.Idle, _locked || _screen.IsOff, busy, watching);

    private void OnSession(object sender, SessionSwitchEventArgs e)
    {
        switch (e.Reason)
        {
            case SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect:
                _locked = true;
                Left?.Invoke();
                break;
            case SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect:
                _locked = false;
                break;
        }
    }

    private void OnPower(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend) Left?.Invoke();
    }

    public void Dispose()
    {
        SystemEvents.SessionSwitch -= OnSession;
        SystemEvents.PowerModeChanged -= OnPower;
        _screen.Dispose();
    }
}
