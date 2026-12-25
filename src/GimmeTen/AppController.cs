using System.Windows;
using System.Windows.Threading;
using GimmeTen.Camera;
using GimmeTen.Services;
using GimmeTen.UI;

namespace GimmeTen;

/// <summary>The app as it runs all day: looks at the clock once a second and starts breaks.</summary>
internal sealed class AppController : IDisposable
{
    private const int LooksBetweenBusy = 3; // seconds; asking who uses the microphone is cheap, but not free
    private const int TrySquats = 3;

    private readonly AppOptions _options;
    private readonly SettingsStore _settings;
    private readonly StatsStore _stats;
    private readonly Sounds _sounds;
    private readonly BreakRecordings _recordings;
    private readonly BreakScheduler _scheduler;
    private readonly ActivityMonitor _activity = new();
    private readonly BusyDetector _busy;
    private readonly Videos _videos = new();
    private readonly TrayIcon _tray = new(AutoStart.IsOnAsync);
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
    private readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
    private BreakController? _break;
    private WarningCard? _card;
    private Busy? _reason;
    private (SchedulerState State, Busy? Reason, bool Away) _logged;
    private int _looks;
    private bool _watches;

    public AppController(AppOptions options, SettingsStore settings, StatsStore stats, Sounds sounds, BreakRecordings recordings)
    {
        (_options, _settings, _stats, _sounds, _recordings) = (options, settings, stats, sounds, recordings);
        _busy = new BusyDetector(what => _settings.Current.NeverWaitWhen.Contains(what));
        _scheduler = new BreakScheduler(TimeSpan.FromMinutes(settings.Current.IntervalMinutes), settings.Current.AllowPostpone);
        settings.Changed += s =>
        {
            _scheduler.SetInterval(TimeSpan.FromMinutes(s.IntervalMinutes));
            _scheduler.AllowPostpone = s.AllowPostpone;
            ShowState();
        };
        _activity.Left += () => _ui.BeginInvoke(DispatcherPriority.Send, () => _break?.Interrupt());

        _tray.StartWanted += StartNow;
        _tray.PostponeWanted += Postpone;
        _tray.NeverWaitWanted += what =>
        {
            Log.Write($"Never waiting any more when {what}");
            _settings.Change(s => s.NeverWaitWhen = [.. s.NeverWaitWhen, what.ToString()]);
            _ = _busy.Look(); // not only in three seconds
        };
        _tray.PauseHourWanted += () => PauseUntil(DateTimeOffset.Now.AddHours(1));
        _tray.PauseUntilTomorrowWanted += () => PauseUntil(Tomorrow(DateTime.Now));
        _tray.ResumeWanted += () => PauseUntil(null);
        _tray.QuitWanted += () => Application.Current.Shutdown();
        _tray.StayOffWanted += async () =>
        {
            await AutoStart.SetAsync(false);
            Application.Current.Shutdown();
        };
    }

    public bool OnBreak => _break != null;
    public TrayIcon Tray => _tray;

    public void Start()
    {
        if (_settings.Current.PausedUntil is { } until && until > DateTimeOffset.Now) _scheduler.Pause(until - DateTimeOffset.Now, NativeMethods.Uptime);
        _timer.Tick += (_, _) => Look();
        _timer.Start();
        ShowState();
    }

    /// <summary>Five in the morning: who works past midnight means after sleeping, not in ten minutes.</summary>
    internal static DateTime Tomorrow(DateTime now) => now.Hour < 5 ? now.Date.AddHours(5) : now.Date.AddDays(1).AddHours(5);

    private void Look()
    {
        if (_break == null && _scheduler.State == SchedulerState.OnBreak) _scheduler.BreakEnded(); // it couldn't even begin
        bool wait = _settings.Current.WaitWhileBusy;
        if (_looks++ % LooksBetweenBusy == 0 && _break == null) _busy.Look();
        _reason = wait ? _busy.Reason : null;
        var now = _activity.Look(_reason != null, _busy.Watching);
        bool watches = now is { Watching: true, Busy: false } && now.Idle >= BreakScheduler.NaturalBreak;
        if (watches && !_watches) Log.Write("Nobody touches anything, but a video is playing");
        _watches = watches;
        switch (_scheduler.Look(now))
        {
            case SchedulerAction.ShowCard:
                _card = new WarningCard(_settings.Current.Squats, _scheduler.CanPostpone);
                _card.StartWanted += StartNow;
                _card.PostponeWanted += Postpone;
                _card.Show();
                break;
            case SchedulerAction.HideCard: HideCard(); break;
            case SchedulerAction.StartBreak: RunBreak(_settings.Current.Squats, count: true); break;
        }
        _card?.Update(_scheduler.Left);
        ShowState();
        var state = (_scheduler.State, WaitsFor, _scheduler.IsAway);
        if (state == _logged) return;
        _logged = state;
        Log.Write(state.IsAway ? "Nobody is here, so the time starts over" : state.State == SchedulerState.Card ? "A card announces the break" : Status);
    }

    /// <summary>What holds back the break, if anything does.</summary>
    private Busy? WaitsFor => _scheduler.State == SchedulerState.Waiting ? _reason : null;

    private string Status => Texts.Status(_scheduler.State, _scheduler.Left, _reason?.ToString(), DateTime.Now + _scheduler.PauseLeft, DateTime.Now);

    private void ShowState()
    {
        var s = _scheduler;
        bool onBreak = s.State == SchedulerState.OnBreak;
        _tray.Show(new TrayState(Status, onBreak ? 0 : s.Left / s.Interval, s.State == SchedulerState.Paused, !onBreak, s.CanPostpone, WaitsFor));
    }

    // ---- what the person does ------------------------------------------------------------------------------------

    public void StartNow()
    {
        if (_scheduler.StartNow()) RunBreak(_settings.Current.Squats, count: true);
    }

    /// <summary>A short one for getting to know the app. It doesn't go into the statistics.</summary>
    public void TryOut()
    {
        if (_scheduler.StartNow()) RunBreak(TrySquats, count: false);
    }

    private void Postpone()
    {
        if (!_scheduler.Postpone()) return;
        Log.Write("Postponed");
        HideCard();
        ShowState();
    }

    private void PauseUntil(DateTimeOffset? until)
    {
        _settings.Change(s => s.PausedUntil = until);
        _scheduler.Pause(until is { } u ? u - DateTimeOffset.Now : TimeSpan.Zero, NativeMethods.Uptime);
        HideCard();
        ShowState();
    }

    private void HideCard()
    {
        _card?.Leave();
        _card = null;
    }

    // ---- breaks --------------------------------------------------------------------------------------------------

    private void RunBreak(int squats, bool count)
    {
        HideCard();
        var settings = _settings.Current;
        int today = _stats.Sum(DateOnly.FromDateTime(DateTime.Now), 1).Breaks;
        bool real = _options.NoCamera == null;
        var plan = new BreakPlan(squats, count ? today : null, settings.ShowCamera && real,
            () => HeadSources.Create(_options.NoCamera, settings.Camera, settings.LastGoodCamera))
        {
            Hang = _options.Hang,
            Fail = _options.Fail,
            Record = settings.RecordBreaks ? _recordings.Save : null,
        };
        var run = _break = new BreakController(plan, _sounds);
        run.Ended += async result =>
        {
            _break = null;
            _scheduler.BreakEnded();
            if (count) _stats.Record(result.Outcome, result.Squats, DateTime.Now);
            if (result.Outcome is BreakOutcome.Interrupted or BreakOutcome.TimedOut) _videos.LeavePaused(); // nobody is there to watch
            else _ = _videos.GoOn();
            if (result.Outcome == BreakOutcome.Completed && result.Camera.Length > 0 && result.Camera != _settings.Current.LastGoodCamera)
                _settings.Change(s => s.LastGoodCamera = result.Camera);
            ShowState();
            UI.Look.Update(); // Windows may have got other colours meanwhile, and the settings may be open
            await run.CameraOff;
            if (_break == null) NativeMethods.GiveMemoryBack();
        };
        if (_busy.Watching && !_options.Mute) _ = _videos.Pause(); // music alone goes on
        run.Start();
        ShowState();
    }

    public void Dispose()
    {
        _timer.Stop();
        var camera = _break?.CameraOff;
        if (_break is { } running) { running.Interrupt(); camera = running.CameraOff; }
        camera?.Wait(TimeSpan.FromSeconds(3));
        _card?.Close();
        _activity.Dispose();
        _tray.Dispose();
    }
}
