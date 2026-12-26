using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;
using GimmeTen.Camera;
using GimmeTen.Services;
using GimmeTen.UI;

namespace GimmeTen;

public partial class App : Application
{
    private const double DemoSeconds = 90;

    private AppOptions _options = new();
    private SettingsStore _settings = null!;
    private StatsStore _stats = null!;
    private Sounds _sounds = null!;
    private BreakRecordings _recordings = null!;
    private AppController? _controller;
    private SettingsWindow? _settingsWindow;
    private Mutex? _single;
    private EventWaitHandle? _showSettings;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _options = AppOptions.Parse(e.Args);
        if (_options.Unknown.Count > 0)
        {
            // Better not to start at all than to turn a camera on because of a typo in "--no-camera".
            Console.Error.WriteLine("Unknown: " + string.Join(" ", _options.Unknown));
            Shutdown(2);
            return;
        }

        Motion.ForcedOff = _options.NoAnimations;
        Screens.Halved = _options.TwoScreens;
        string folder = _options.DataFolder ?? DefaultFolder();
        if (!_options.Demo && !_options.CameraCheck && !IsOnlyOne()) { Shutdown(); return; }

        Log.Start(folder);
        Log.Write($"Started (pid {Environment.ProcessId}){string.Concat(e.Args.Select(a => " " + a))}");
        DispatcherUnhandledException += (_, ex) => { Log.Write("UI error: " + ex.Exception); ex.Handled = true; };
        // The icon next to the clock is from Windows Forms, which shows a window of its own when something goes wrong in there.
        System.Windows.Forms.Application.ThreadException += (_, ex) => Dispatcher.BeginInvoke(() => ExceptionDispatchInfo.Throw(ex.Exception));
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => Log.Write("Fatal: " + ex.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, ex) => { Log.Write("Task error: " + ex.Exception); ex.SetObserved(); };

        _settings = new SettingsStore(Path.Combine(folder, "settings.json"), Log.Write);
        _stats = new StatsStore(Path.Combine(folder, "stats.json"), Log.Write);
        _sounds = new Sounds(() => _settings.Current.Sound && !_options.Mute);
        string recordings = Path.Combine(folder, "recordings");
        _recordings = new BreakRecordings(recordings);
        Look.AskScene = () => Scenes.Named(_settings.Current.Scene);
        Look.AskTheme = () => Themes.Named(_settings.Current.Theme);
        var chosen = (_settings.Current.Scene, _settings.Current.Theme);
        _settings.Changed += s =>
        {
            if (chosen == (s.Scene, s.Theme)) return;
            chosen = (s.Scene, s.Theme);
            UpdateLook();
        };

        if (_options.CameraCheck) CheckCamera(recordings);
        else if (_options.Demo) RunDemo();
        else RunAllDay();
    }

    // The Store (MSIX) build keeps its files in the package's own LocalState folder, a real path that people can open.
    // Writes to %APPDATA% would be redirected by the package, so the files would not be where they seem to be.
    private static string DefaultFolder() => NativeMethods.IsPackaged()
        ? global::Windows.Storage.ApplicationData.Current.LocalFolder.Path
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GimmeTen");

    private void RunAllDay()
    {
        _controller = new AppController(_options, _settings, _stats, _sounds, _recordings);
        _controller.Tray.SettingsWanted += ShowSettings;
        ThreadPool.RegisterWaitForSingleObject(_showSettings!, (_, _) => Dispatcher.BeginInvoke(ShowSettings), null, Timeout.Infinite, executeOnlyOnce: false);
        _controller.Start();
        // Otherwise an app that hung once would be gone until the next sign-in. But if it hangs again, it had better stay away.
        if (!_options.Again) BreakController.Closing += StartAgain;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, _) => Dispatcher.BeginInvoke(UpdateLook); // maybe a contrast theme
        _ = CameraAccess.CheckAsync(ask: false);
        if (!_settings.Current.Welcomed) Welcome();
    }

    private static void StartAgain()
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!);
        foreach (string arg in Environment.GetCommandLineArgs().Skip(1).Append("--again")) start.ArgumentList.Add(arg);
        Process.Start(start)?.Dispose();
    }

    /// <summary>An open window follows at once, but a break ends in the colours it began with.</summary>
    private void UpdateLook()
    {
        if (_controller is not { OnBreak: true }) Look.Update();
    }

    private void Welcome()
    {
        var window = new WelcomeWindow(_settings.Current);
        bool tryNow = false;
        window.Chosen += async (autoStart, now) =>
        {
            tryNow = now;
            _settings.Change(s => s.Welcomed = true);
            await AutoStart.SetAsync(autoStart);
        };
        // Not right away: when the whole app is being closed, nothing that waits here happens any more, and that's how it should be. A
        // question that disappears together with the app counts as a no.
        window.Closed += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Background, async () =>
        {
            GiveMemoryBack();
            await CameraAccess.CheckAsync(ask: true); // now, and not in the middle of the first break
            if (tryNow) _controller!.TryOut();
        });
        window.Show();
        window.Activate();
    }

    private void ShowSettings()
    {
        if (_controller!.OnBreak) return;
        if (_settingsWindow == null)
        {
            _settingsWindow = new SettingsWindow(_settings, _stats);
            _settingsWindow.TryWanted += _controller.TryOut;
            _settingsWindow.Closed += (_, _) => { _settingsWindow = null; GiveMemoryBack(); };
            _settingsWindow.Show();
        }
        if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    /// <summary>From now on there is only the icon next to the clock.</summary>
    private void GiveMemoryBack() => Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
    {
        if (!_controller!.OnBreak && _settingsWindow == null) NativeMethods.GiveMemoryBack();
    });

    /// <summary>One break, for trying things out. It has its own rules: three squats and gone after 90 seconds.</summary>
    private void RunDemo()
    {
        var settings = _settings.Current;
        var plan = new BreakPlan(3, 2, settings.ShowCamera && _options.NoCamera == null, () => HeadSources.Create(_options.NoCamera, settings.Camera, settings.LastGoodCamera))
        {
            MaxSeconds = DemoSeconds,
            Hang = _options.Hang,
            Fail = _options.Fail,
            Record = settings.RecordBreaks ? _recordings.Save : null,
        };
        var delay = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        delay.Tick += (_, _) =>
        {
            delay.Stop();
            var run = new BreakController(plan, _sounds);
            var activity = new ActivityMonitor();
            activity.Left += () => Dispatcher.BeginInvoke(DispatcherPriority.Send, run.Interrupt);
            run.Ended += async _ => { activity.Dispose(); await run.CameraOff; Shutdown(); };
            run.Start();
        };
        delay.Start();
    }

    private void CheckCamera(string recordings)
    {
        var window = new CameraCheckWindow(() => HeadSources.Create(_options.NoCamera, _settings.Current.Camera), recordings, _sounds);
        window.Closed += async (_, _) => { await window.CameraOff; Shutdown(); };
        window.Show();
    }

    /// <summary>Starting the app a second time opens the settings of the one that is already running.</summary>
    private bool IsOnlyOne()
    {
        string name = NameFor(_options.DataFolder);
        _single = new Mutex(true, name + ".Running", out bool isFirst);
        _showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".ShowSettings");
        if (isFirst) return true;
        if (!_options.Again) { _showSettings.Set(); return false; }

        // The last one hung and is just being closed. It is not enough to wait for the end of its process: Windows says that it's gone a
        // moment before everything that belonged to it is.
        try { return _single.WaitOne(TimeSpan.FromSeconds(10)); }
        catch (AbandonedMutexException) { return true; }
    }

    /// <summary>For Windows, to tell this app from others, and copies with their own folder from each other.</summary>
    internal static string NameFor(string? folder) =>
        "GimmeTen" + (folder == null ? "" : "." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(folder)))[..12]);

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        base.OnSessionEnding(e);
        _controller?.Dispose();
        _controller = null;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        Log.Write($"Exit (code {e.ApplicationExitCode})");
        base.OnExit(e);
    }
}
