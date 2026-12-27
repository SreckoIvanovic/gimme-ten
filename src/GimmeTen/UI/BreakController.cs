using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using GimmeTen.Camera;
using GimmeTen.Services;

namespace GimmeTen.UI;

/// <summary>What a break needs to know beforehand.</summary>
/// <param name="DoneToday">Breaks done today before this one, or null when this one doesn't count.</param>
internal sealed record BreakPlan(int Squats, int? DoneToday, bool ShowCamera, Func<IHeadSource> Camera)
{
    public double MaxSeconds { get; init; } = BreakSession.MaxSeconds;
    /// <summary>For trying out the watchdog: stop responding after a few seconds.</summary>
    public bool Hang { get; init; }
    /// <summary>For trying out what happens when something goes wrong: after a few seconds, every frame does.</summary>
    public bool Fail { get; init; }
    /// <summary>Gets what the camera saw, as numbers. Null: nobody wants to know.</summary>
    public Action<HeadRecording>? Record { get; init; }
}

/// <param name="Camera">Id of the camera that saw it, empty without one.</param>
internal sealed record BreakResult(BreakOutcome Outcome, int Squats, string Camera);

/// <summary>
/// Runs one break: covers every screen, turns the camera on, takes the keyboard, and undoes all of it again however the
/// break ends.
/// </summary>
internal sealed class BreakController
{
    private const double HangSeconds = 10;
    private const double StopsTyping = 3; // seconds, plenty for anyone to notice the cover
    private const double Pretends = 5;    // seconds until Hang and Fail begin

    private static readonly Process App = Process.GetCurrentProcess();
    private static readonly Watchdog Dog = new(HangSeconds, BreakSession.MaxSeconds + 30, reason =>
    {
        Log.Write("Watchdog: " + reason + ". Closing the app.");
        try { Closing?.Invoke(); }
        finally { App.Kill(); }
    });

    private readonly BreakPlan _plan;
    private readonly Sounds _sounds;
    private readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
    private readonly BreakSession _session;
    private readonly SquatNotes _notes;
    private readonly List<HeadSample> _seen = [];
    private readonly IHeadSource _camera;
    private readonly HoldToSkip _skip = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly List<CoverWindow> _covers = [];
    private readonly List<IScene> _others = [];         // on all covers but the first. That one has the view
    private readonly IntPtr _before;
    private BreakView _view = null!;
    private CameraPicture? _picture;
    private Task _cameraOff = Task.CompletedTask;
    private double _last, _nextFocus;
    private bool _focused, _cameraReleased, _uncovered, _ended;
    private BreakHint _hint;
    private int _counted; // by the camera

    public BreakController(BreakPlan plan, Sounds sounds)
    {
        (_plan, _sounds) = (plan, sounds);
        var counter = new SquatCounter();
        _session = new BreakSession(plan.Squats, plan.MaxSeconds, counter);
        _notes = new SquatNotes(counter);
        _camera = plan.Camera();
        _before = NativeMethods.GetForegroundWindow();
        _session.BecameReady += sounds.Ready;
        _session.Counted += n =>
        {
            _counted = n;
            Note($"squat {n}, {_notes.Counted()}");
            if (n < _session.Target) sounds.Count(n, _session.Target);
        };
        _session.Finished += OnFinished;
    }

    /// <summary>The watchdog is about to end this process. Raised on its thread, because the one of the windows is what hangs.</summary>
    public static event Action? Closing;

    /// <summary>The cover is gone, the camera is off or about to be.</summary>
    public event Action<BreakResult>? Ended;

    /// <summary>Completes when the camera is really off.</summary>
    public Task CameraOff => _cameraOff;

    public void Start()
    {
        Log.Write($"Break: {_plan.Squats} squats");
        _ui.UnhandledException += OnError;
        Dog.Arm();
        GoFirst(true);
        NativeMethods.KeepScreenOn(true);
        CoverScreens();
        Log.Write("Scene: " + Look.Scene.Name);
        if (Look.Scene.Theme == null) Log.Write("Theme: " + (Look.Contrast == null ? Look.Theme.Name : "contrast"));
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnScreensChanged;
        CompositionTarget.Rendering += OnRendering;
        _timer.Tick += (_, _) => Frame(); // keeps going when nothing is being drawn
        _timer.Start();
        _ = StartCameraAsync();
    }

    /// <summary>
    /// Whatever else keeps the computer busy, somebody stands in front of a covered screen now. Without this, the cover can take
    /// ten seconds to come, and the watchdog thinks that the app hangs.
    /// </summary>
    private void GoFirst(bool yes)
    {
        try { App.PriorityClass = yes ? ProcessPriorityClass.AboveNormal : ProcessPriorityClass.Normal; }
        catch (Exception ex) { Log.Write("Priority: " + ex.Message); }
    }

    /// <summary>The computer is being locked, put to sleep or shut down, or its screen went dark.</summary>
    public void Interrupt()
    {
        _session.Interrupt();
        foreach (var cover in _covers) cover.CloseNow();
        Finish();
    }

    /// <summary>Something went wrong, here or anywhere else in the app. Nobody has to sit in front of a covered screen because of that.</summary>
    private void OnError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        Log.Write("The break can't go on: " + e.Exception.Message);
        Interrupt();
    }

    // ---- camera --------------------------------------------------------------------------------------------------

    private async Task StartCameraAsync()
    {
        _camera.Sampled += s => _ui.BeginInvoke(() => See(s));
        _camera.Failed += p => _ui.BeginInvoke(() => _session.CameraFailed(p));
        _camera.PictureReady += p =>
        {
            // Pictures that come while the last one still waits for the screen are skipped.
            if (Interlocked.Exchange(ref _picture, p) == null)
                _ui.BeginInvoke(DispatcherPriority.Render, () => { if (Interlocked.Exchange(ref _picture, null) is { } last) _view.Show(last); });
        };
        try { await _camera.StartAsync(); }
        catch (CameraException ex) { _session.CameraFailed(ex.Problem); }
        catch (Exception ex)
        {
            Log.Write("Camera: " + ex);
            _session.CameraFailed(CameraProblem.Failed);
        }
    }

    private void See(HeadSample sample)
    {
        if (!_session.NeedsCamera) return;
        if (_plan.Record != null) _seen.Add(sample);
        _session.See(sample);
        if (_notes.See(sample) is { } note) Note(note);
        if (_session.NeedsCamera) _view.Show(sample);
    }

    private void Note(string what) => Log.Write(FormattableString.Invariant($"{_last:0.0} s: {what}"));

    private void ReleaseCamera()
    {
        if (_cameraReleased) return;
        _cameraReleased = true;
        _cameraOff = Task.Run(async () =>
        {
            try { await _camera.DisposeAsync(); }
            catch (Exception ex) { Log.Write("Turning the camera off: " + ex.Message); }
        });
    }

    // ---- covers --------------------------------------------------------------------------------------------------

    private void CoverScreens()
    {
        var screens = Screens.All;
        bool animations = Motion.On;
        Log.Write("Covering " + string.Join(" and ", screens.Select(s => $"{s.Width}x{s.Height} at {s.X},{s.Y}")));
        foreach (var screen in screens)
        {
            IScene scene;
            if (_covers.Count == 0)
            {
                _view = new BreakView(_session, _plan.DoneToday, _plan.ShowCamera);
                _view.CountdownWanted += _session.UseCountdown;
                _view.CameraSettingsWanted += OpenCameraSettings;
                scene = _view.Scene;
            }
            else _others.Add(scene = SceneViews.New(_session, alone: true));
            bool moves = animations && (scene.MovesItself || Screens.IsFreeAbove(screen, screens));
            if (moves) scene.Enter();
            var cover = new CoverWindow(screen, _covers.Count == 0 ? _view : (FrameworkElement)scene, scene, moves);
            _covers.Add(cover);
            cover.Come();
        }
        _focused = false;
    }

    /// <summary>A screen was plugged in, taken away or changed its size in the middle of a break.</summary>
    private void OnScreensChanged(object? sender, EventArgs e) => _ui.BeginInvoke(() =>
    {
        if (_ended || _session.Phase == BreakPhase.Over) return;
        Log.Write("The screens changed");
        var old = _covers.ToArray();
        _covers.Clear();
        _others.Clear();
        CoverScreens();
        foreach (var cover in old) cover.CloseNow();
    });

    private void OnRendering(object? sender, EventArgs e) => Frame();

    private void Frame()
    {
        if (_ended) return;
        double now = _clock.Elapsed.TotalSeconds, dt = now - _last;
        if (dt < 0.001) return;
        _last = now;
        Dog.Beat();
        if (_plan.Hang && now > Pretends) Thread.Sleep(Timeout.Infinite);
        if (_plan.Fail && now > Pretends) throw new InvalidOperationException("pretending that something is wrong");

        if (_skip.Update(NativeMethods.EscIsDown || _view.SkipIsHeld, dt)) _session.Skip();
        _session.Tick(now, NativeMethods.Idle.TotalSeconds);
        if (!_session.NeedsCamera) ReleaseCamera(); // also when the rest of the squats is on their honor
        if (_session.Hint != _hint) Note($"{_hint = _session.Hint}"); // where people get stuck
        _view.Refresh(_skip.Progress, dt);
        foreach (var scene in _others) scene.Refresh(dt);
        _covers[0].TakesKeys = now > StopsTyping;

        if (_session.Phase == BreakPhase.Over) Uncover();
        else if (!_focused && now >= _nextFocus) TakeKeyboard(now);
        foreach (var cover in _covers) cover.Step(Math.Min(dt, 1.0 / 30), stay: !_uncovered); // a slow frame must not make it jump
        if (_covers.All(c => c.Gone)) Finish();
    }

    /// <summary>
    /// Whatever is being typed must not go on into the app underneath. Only until it works once: who then switches away
    /// on purpose may do so.
    /// </summary>
    private void TakeKeyboard(double now)
    {
        _focused = NativeMethods.TakeForeground(_covers[0].Handle);
        if (_focused)
        {
            _covers[0].Focus();
            Log.Write($"Keyboard taken after {now:0.00} s");
        }
        else _nextFocus = now + (now < 2 ? 0.05 : 1);
    }

    // ---- the end -------------------------------------------------------------------------------------------------

    private void OnFinished(BreakOutcome outcome)
    {
        Log.Write($"Break ended: {outcome}, {_session.Count} squats");
        ReleaseCamera();
        if (_notes.Summary is { } seen) Log.Write("Seen: " + seen);
        if (outcome is BreakOutcome.Completed or BreakOutcome.OnHonor) _sounds.Done();
    }

    private void Uncover()
    {
        foreach (var cover in _covers) cover.Leave();
        // The app underneath must not get the Esc that ended the break, so the keyboard goes back when it is let go.
        if (_uncovered || NativeMethods.EscIsDown) return;
        _uncovered = true;
        // Back to whatever the person was doing, unless they switched to something else meanwhile.
        if (NativeMethods.GetForegroundWindow() == _covers[0].Handle && NativeMethods.IsWindow(_before)) NativeMethods.SetForegroundWindow(_before);
    }

    private void OpenCameraSettings()
    {
        _session.Interrupt(); // the settings would open underneath the cover
        try { Process.Start(new ProcessStartInfo("ms-settings:privacy-webcam") { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { Log.Write("Camera settings: " + ex.Message); }
    }

    private void Finish()
    {
        if (_ended) return;
        _ended = true;
        _ui.UnhandledException -= OnError;
        CompositionTarget.Rendering -= OnRendering;
        _timer.Stop();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnScreensChanged;
        ReleaseCamera();
        NativeMethods.KeepScreenOn(false);
        GoFirst(false);
        Dog.Disarm();
        if (_seen.Count > 0) _plan.Record!(new HeadRecording(_counted, $"a break: {_session.Outcome}", _seen));
        Ended?.Invoke(new BreakResult(_session.Outcome ?? BreakOutcome.Interrupted, _session.Count, _camera.CameraId));
    }
}
