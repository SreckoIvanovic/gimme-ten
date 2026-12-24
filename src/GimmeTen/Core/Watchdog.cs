using System.Diagnostics;

namespace GimmeTen;

/// <summary>
/// The screen must never stay covered by an app that hangs. While the cover is down, the UI thread reports here once a
/// second; if it stops doing so, or the break doesn't end, the app is killed and the cover goes with it.
/// </summary>
internal sealed class Watchdog(double hangSeconds, double maxSeconds, Action<string> kill)
{
    private const double Step = 0.5;

    private readonly object _gate = new();
    private Thread? _thread;
    private bool _armed;
    private double _now, _armedAt, _beatAt;

    /// <summary>The cover is about to come down.</summary>
    public void Arm()
    {
        lock (_gate)
        {
            (_armed, _armedAt, _beatAt) = (true, _now, _now);
            if (_thread != null) return;
            _thread = new Thread(Run) { IsBackground = true, Name = "Watchdog", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }
    }

    public void Beat() { lock (_gate) _beatAt = _now; }

    /// <summary>The cover is gone.</summary>
    public void Disarm() { lock (_gate) _armed = false; }

    private void Run()
    {
        var clock = Stopwatch.StartNew();
        double last = 0;
        while (true)
        {
            Thread.Sleep(TimeSpan.FromSeconds(Step));
            double now = clock.Elapsed.TotalSeconds;
            Advance(now - last);
            last = now;
        }
    }

    /// <summary>Its own clock, which leaves out the time when the whole computer slept and nobody could report.</summary>
    internal void Advance(double seconds)
    {
        string? reason = null;
        lock (_gate)
        {
            _now += Math.Min(seconds, Step * 2);
            if (!_armed) return;
            if (_now - _beatAt >= hangSeconds) reason = $"the app hangs, no sign of life for {_now - _beatAt:0} s";
            else if (_now - _armedAt >= maxSeconds) reason = $"the break did not end in {maxSeconds:0} s";
            if (reason != null) _armed = false;
        }
        if (reason != null) kill(reason);
    }
}
