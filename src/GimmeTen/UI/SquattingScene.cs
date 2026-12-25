using System.Diagnostics;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>A scene in a window of the app. It comes the way it does on the screen, and then shows what a squat does to it.</summary>
internal sealed class SquattingScene : Decorator
{
    private const double Waits = 1.4, Down = 2.6, Calms = 3; // seconds: before the squat, for it, and until everything has come to rest

    private readonly SceneView _view;
    private readonly Stopwatch _clock = new();
    private readonly int _done;
    private Moment _moment;
    private Action? _landed;
    private double _last, _since; // seconds since it is in

    /// <param name="squats">So many are in a break. This is somewhere in the middle, because most scenes begin with very little.</param>
    public SquattingScene(Scene scene, int squats)
    {
        _done = squats * 3 / 5;
        _moment = new(_done, squats, 0, Ready: true, Finished: false);
        Child = _view = SceneViews.New(scene, () => _moment, alone: true)!;
        _view.IsDecoration = true;
        _view.Fitted += () => { if (!_clock.IsRunning) _view.Settle(); };
        Unloaded += (_, _) => Stop();
    }

    /// <summary>Nothing can be seen of what is behind it.</summary>
    public bool IsIn => _view.IsIn;

    public bool Moves => _clock.IsRunning;

    /// <summary>In front of whatever is there now.</summary>
    /// <param name="landed">It is in.</param>
    public void Come(Action landed)
    {
        _view.Enter();
        _landed = landed;
        Squat();
    }

    /// <summary>Once, unless nothing should move on this computer.</summary>
    public void Squat()
    {
        if (!Motion.On) return;
        CompositionTarget.Rendering -= OnFrame;
        CompositionTarget.Rendering += OnFrame;
        (_last, _since) = (0, 0);
        _clock.Restart();
    }

    public void Stop()
    {
        if (!_clock.IsRunning) return;
        CompositionTarget.Rendering -= OnFrame;
        _clock.Reset();
        _moment = _moment with { Depth = 0 };
        _view.Settle();
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        Step(now - _last);
        _last = now;
    }

    /// <summary>Moves on, once per frame.</summary>
    internal void Step(double dt)
    {
        if (IsIn) _since += dt;
        if (IsIn && _landed != null)
        {
            _landed();
            _landed = null;
        }
        double part = (_since - Waits) / Down, depth = part is > 0 and < 1 ? Moment.DepthOf(part) : 0;
        _moment = _moment with { Depth = depth, Done = _done + (part > 0.5 && depth < 0.43 ? 1 : 0) };
        _view.Refresh(dt);
        if (_since > Waits + Down + Calms) Stop();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}
