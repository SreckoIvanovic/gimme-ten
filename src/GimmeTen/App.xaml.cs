using System.Windows;
using GimmeTen.Camera;
using GimmeTen.Services;
using GimmeTen.UI;

namespace GimmeTen;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var options = AppOptions.Parse(e.Args);
        if (options.Unknown.Count > 0)
        {
            Shutdown(2);
            return;
        }

        string folder = options.DataFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GimmeTen");
        Log.Start(folder);
        var settings = new SettingsStore(Path.Combine(folder, "settings.json"), Log.Write);
        var sounds = new Sounds(() => settings.Current.Sound && !options.Mute);

        if (options.CameraCheck)
        {
            var window = new CameraCheckWindow(() => HeadSources.Create(options.NoCamera, settings.Current.Camera), Path.Combine(folder, "recordings"), sounds);
            window.Closed += (_, _) => Shutdown();
            window.Show();
            return;
        }
        if (options.Demo)
        {
            var plan = new BreakPlan(3, 2, settings.Current.ShowCamera && options.NoCamera == null, () => HeadSources.Create(options.NoCamera, settings.Current.Camera)) { MaxSeconds = 90, Hang = options.Hang };
            var delay = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            delay.Tick += (_, _) =>
            {
                delay.Stop();
                var run = new BreakController(plan, sounds);
                run.Ended += async _ => { await run.CameraOff; Shutdown(); };
                run.Start();
            };
            delay.Start();
            return;
        }
        Shutdown();
    }
}
