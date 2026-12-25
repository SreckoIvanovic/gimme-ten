using System.Windows.Input;
using GimmeTen.Camera;
using GimmeTen.UI;
using static GimmeTen.Tests.Person;

namespace GimmeTen.Tests;

/// <summary>Draws every state of the app and checks that everything fits. See <see cref="Ui"/> for how to look at the pictures.</summary>
public class LookTests : TempFolder
{
    private static Stage Standing(int squats = 10) => new Stage(squats).Watch(new Person { Face = 90 }.Moves(3, _ => 0));
    private static Stage After(int count, int squats = 10) => new Stage(squats).Watch(new Person { Face = 90 }.Moves(2.5 + count * 3, Squats(start: 2, count: count)));

    /// <summary>Every state a break can be in.</summary>
    private static readonly Dictionary<string, Func<Stage>> States = new()
    {
        ["starting"] = () => new Stage().Wait(0.5),
        ["stand-up"] = () => new Stage().Nobody(3),
        ["step-back"] = () => new Stage().Watch(new Person { Face = 260, StandingAt = 400 }.Moves(5, _ => 0)),
        ["tilt-down"] = () => new Stage().Watch(new Person { Face = 110, StandingAt = 560 }.Moves(5, _ => 0)),
        ["tilt-up"] = () => new Stage().Watch(new Person { Face = 110, StandingAt = 58 }.Moves(5, _ => 0)),
        ["no-face"] = () => new Stage().Nobody(20),
        ["ready"] = () => Standing(),
        ["counting"] = () => After(4),
        ["down"] = () => After(4).Watch(new Person { Face = 90 }.Moves(1.6, Squats(start: 0.1))),
        ["deeper"] = () => After(4).Watch(new Person { Face = 90 }.Moves(3.6, Squats(depth: 1.15, start: 0.1, count: 1))),
        ["last-one"] = () => After(9),
        ["twenty"] = () => After(19, 20),
        ["busy"] = () => { var s = new Stage().Wait(1); s.Session.CameraFailed(CameraProblem.Busy); return s.Wait(28.5); },
        ["denied"] = () => { var s = new Stage().Wait(1); s.Session.CameraFailed(CameraProblem.Denied); return s.Wait(1); },
        ["done"] = () => After(10),
    };

    public static TheoryData<string> StateNames => [.. States.Keys];

    /// <summary>Real pixels and the scale that Windows suggests for them.</summary>
    public static TheoryData<int, int, double> Screens => new()
    {
        { 1920, 1080, 1.25 }, { 1366, 768, 1 }, { 1280, 720, 1 }, { 3840, 2160, 2 }, { 2560, 1600, 1.5 }, { 2256, 1504, 1.5 },
        { 1920, 1200, 1 }, { 3440, 1440, 1 }, { 1280, 1024, 1 }, { 1080, 1920, 1 }, { 800, 600, 1 },
    };

    /// <param name="frames">Enough for everything that moves to come to rest.</param>
    private static BreakView Show(Stage stage, bool showCamera, int width, int height, double scale, double skipping = 0, int frames = 90)
    {
        var view = new BreakView(stage.Session, 2, showCamera);
        Ui.Fit(view, width, height, scale);
        if (stage.Session.Phase != BreakPhase.Starting)
        {
            view.Show(Ui.Room(stage.Last));
            view.Show(stage.Last);
        }
        for (int i = 0; i < frames; i++)
        {
            view.Refresh(skipping);
            view.Blind.Refresh(1 / 60.0);
        }
        view.UpdateLayout();
        return view;
    }

    private static void Fits(BreakView view, string what)
    {
        if (view.Words.Visibility != System.Windows.Visibility.Visible) return;
        double pixels = view.Blind.PixelsPerUnit, bottom = (System.Windows.Controls.Canvas.GetTop(view.Words) + view.Words.DesiredSize.Height) * pixels;
        var room = view.Blind.Layout!.Words;
        Assert.True(bottom <= room.Y + room.Height + 1, $"{what}: the words end at {bottom:0}, but there is room until {room.Y + room.Height}");
    }

    [Theory]
    [MemberData(nameof(StateNames))]
    public Task Every_state_fits_on_the_screen(string state) => Ui.Run(() =>
    {
        foreach (bool camera in new[] { true, false })
        {
            var view = Show(States[state](), camera, 1920, 1080, 1.25, state == "stand-up" ? 0.6 : 0);
            Ui.Draw(view, $"break-{state}{(camera ? "" : "-alone")}", 1.25);
            Fits(view, state);
        }
    });

    [Theory]
    [MemberData(nameof(Screens))]
    public Task Every_screen_has_room_for_everything(int width, int height, double scale) => Ui.Run(() =>
    {
        foreach (var (name, state) in States)
            foreach (bool camera in new[] { true, false })
            {
                bool draw = Ui.Folder != null && (name is "no-face" or "counting");
                var view = Show(state(), camera, width, height, scale, frames: draw ? 90 : 1);
                if (draw) Ui.Draw(view, $"screen-{width}x{height}-{name}{(camera ? "" : "-alone")}", scale);
                Fits(view, $"{name}, {width} x {height}");
            }
    });

    /// <summary>The slats repeat one small picture. On every scale it has to fall exactly on the pixels, or they get blurred.</summary>
    [Theory]
    [MemberData(nameof(Screens))]
    public Task All_slats_are_equally_sharp(int width, int height, double scale) => Ui.Run(() =>
    {
        var blind = new Blind { Plan = (w, h) => BlindLayout.For(w, h).Grid };
        Ui.Fit(blind, width, height, scale);
        var pixels = Ui.Draw(blind, $"slats-{width}x{height}", scale);
        var grid = blind.Grid!;
        var room = Look.Colour("Room");
        var one = grid.Paint(new Rgb(0x1C, 0x29, 0x2E));

        for (int y = 0; y < grid.Floor - 3 * Math.Max(1, grid.Pitch / 34); y++)
            for (int x = 0; x < width; x += 1 + x % 3)
            {
                int i = ((y - grid.Top) % grid.Pitch * grid.Gap + (x - grid.Left) % grid.Gap) * 4, at = (y * width + x) * 4;
                double expected = one[i + 1] + room.G * (255 - one[i + 3]) / 255.0;
                if (Math.Abs(pixels[at + 1] - expected) > 2) Assert.Fail($"{x}, {y}: {pixels[at + 1]} instead of {expected:0}");
            }
    });

    /// <summary>Like a real one: it comes down with open slots, closes when it stands on the ground, and opens again before it goes up.</summary>
    [Fact]
    public Task The_slots_close_at_the_start_and_open_at_the_end() => Ui.Run(() =>
    {
        double Lit(CountBlind blind) => Enumerable.Range(0, blind.Light.Rows * blind.Light.Columns).Count(i => blind.Light[i / blind.Light.Columns, i % blind.Light.Columns] > 0.2)
            / (double)(blind.Light.Rows * blind.Light.Columns);
        void Film(BreakView view, string name, double seconds)
        {
            for (int i = 0; i <= seconds * 60; i++)
            {
                view.Refresh(0);
                view.Blind.Refresh(1 / 60.0);
                if (i % 6 == 0) Ui.Draw(view, $"film-{name}-{i / 6:00}", 1);
            }
        }

        var start = new BreakView(new Stage().Session, 2, true);
        start.Blind.Hang();
        Ui.Fit(start, 960, 540, 1);
        start.Blind.Refresh(1 / 60.0);
        Assert.Equal(1, Lit(start.Blind));
        start.Blind.IsDown = true;
        Film(start, "start", 0.6);
        Assert.InRange(Lit(start.Blind), 0.02, 0.4);

        var stage = After(9);
        var end = Show(stage, true, 960, 540, 1);
        Assert.InRange(Lit(end.Blind), 0.02, 0.4);
        stage.Watch(new Person { Face = 90 }.Moves(3, Squats(start: 0, count: 1)));
        Assert.True(stage.Session.IsFinished);
        Film(end, "end", 0.9);
        Assert.Equal(1, Lit(end.Blind));
    });

    /// <summary>Nothing disappears or changes at the moment when somebody has held Esc for long enough.</summary>
    [Theory]
    [InlineData("busy")]
    [InlineData("counting")]
    [InlineData("no-face")]
    public Task A_skipped_break_goes_up_as_it_is(string state) => Ui.Run(() =>
    {
        var stage = States[state]();
        var view = Show(stage, true, 960, 540, 1, skipping: 1);
        var before = Ui.Draw(view, $"skip-{state}-before", 1);

        stage.Session.Skip();
        for (int i = 0; i < 30; i++)
        {
            view.Refresh(1);
            view.Blind.Refresh(1 / 60.0);
        }

        Assert.Equal(BreakPhase.Over, stage.Session.Phase);
        Assert.Equal(before, Ui.Draw(view, $"skip-{state}-after", 1));
    });

    [Fact]
    public Task The_other_screens_show_the_number() => Ui.Run(() =>
    {
        var blind = new CountBlind(After(4).Session, alone: true);
        Ui.Fit(blind, 1920, 1080, 1);
        for (int i = 0; i < 60; i++) blind.Refresh(1 / 60.0);
        Ui.Draw(blind, "other-screen", 1);

        Assert.Equal("4 of 10", System.Windows.Automation.AutomationProperties.GetName(blind));
    });

    [Fact]
    public Task The_windows() => Ui.Run(() =>
    {
        var settings = new SettingsStore(Path.Combine(Folder, "settings.json"), _ => { });
        var stats = new StatsStore(Path.Combine(Folder, "stats.json"), _ => { });
        for (int i = 0; i < 11; i++) stats.Record(BreakOutcome.Completed, 10, DateTime.Now.AddDays(-i / 3));
        foreach (double scale in new[] { 1, 1.5 })
        {
            foreach (var (name, window) in new (string, System.Windows.Window)[]
            {
                ("card", new WarningCard(10, canPostpone: true)), ("card-last", new WarningCard(10, canPostpone: false)),
                ("settings", new SettingsWindow(settings, stats)), ("welcome", new WelcomeWindow(settings.Current)),
                ("camera-check", new CameraCheckWindow(() => throw new InvalidOperationException("Tests never open a camera"), Folder, new Services.Sounds(() => false))),
            })
            {
                if (window is WarningCard card) { card.Slide.Y = 0; card.Update(TimeSpan.FromSeconds(21)); }
                var inside = Ui.Inside(window);
                System.Windows.Media.VisualTreeHelper.SetRootDpi(inside, new System.Windows.DpiScale(scale, scale));
                inside.Measure(new System.Windows.Size(window.Width, double.PositiveInfinity));
                double high = window is WarningCard ? window.Height : inside.DesiredSize.Height;
                Ui.Fit(inside, (int)(window.Width * scale), (int)Math.Round(high * scale), scale);
                Ui.Draw(inside, $"{name}-{scale * 100}", scale);
                // The smallest common screen, 1366 x 768 at 100% or 1920 x 1080 at 150%, without the taskbar and the title bar.
                Assert.InRange(high, 100, 640);
            }
        }
    });

    /// <summary>4.5 to 1 is what the web guidelines ask for letters, 3 to 1 for everything else that has to be seen.</summary>
    [Theory]
    [InlineData("Chalk", 7)]
    [InlineData("Haze", 4.5)]
    [InlineData("Outline", 3)]
    public Task Colours_can_be_told_from_what_is_behind_them(string key, double atLeast) => Ui.Run(() =>
    {
        static Rgb Of(System.Windows.Media.Color c) => new(c.R, c.G, c.B);
        var behind = new[] { "SlatShade", "RailShade" }.SelectMany(k => ((System.Windows.Media.LinearGradientBrush)Look.Named(k)).GradientStops.Select(s => Of(s.Color)))
            .Concat(new[] { "Room", "Slat", "Rail" }.Select(k => Of(Look.Colour(k))));

        Assert.All(behind, b => Assert.True(DaylightTests.Contrast(Of(Look.Colour(key)), b) >= atLeast, $"{key} on {b}: {DaylightTests.Contrast(Of(Look.Colour(key)), b):0.0}"));
    });

    /// <summary>What somebody is typing when the cover comes down must not press a button. Later the keyboard may, for those who have no mouse.</summary>
    [Fact]
    public Task Keys_press_no_button_at_first() => Ui.Run(() =>
    {
        var cover = new CoverWindow(new System.Windows.Int32Rect(0, 0, 100, 100), new System.Windows.Controls.Border(), slides: false);
        using var source = new System.Windows.Interop.HwndSource(0, 0, 0, 0, 0, "", IntPtr.Zero);
        bool Swallows(Key key)
        {
            var e = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            cover.RaiseEvent(e);
            return e.Handled;
        }

        Assert.All(new[] { Key.Tab, Key.Space, Key.Enter }, key => Assert.True(Swallows(key)));
        cover.TakesKeys = true;
        Assert.All(new[] { Key.Tab, Key.Space, Key.Enter }, key => Assert.False(Swallows(key)));
    });

    /// <summary>The blind in the icon next to the clock is as far down as the break is near.</summary>
    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(32)]
    public void The_icon_next_to_the_clock(int size)
    {
        int Lit(double part, bool paused = false)
        {
            using var icon = TrayIcon.DrawBitmap(part, paused, light: false, size);
            Ui.Save(icon, $"tray-{size}-{(paused ? "paused" : part * 100)}");
            return Enumerable.Range(0, size * size).Count(i => icon.GetPixel(i % size, i / size).A == 255);
        }

        int[] lit = [.. new[] { 1, 0.75, 0.5, 0.25, 0 }.Select(part => Lit(part))];

        Assert.Equal(lit.Order(), lit);
        Assert.True(lit[^1] > 3 * lit[0], string.Join(", ", lit));
        Assert.NotEqual(lit[0], Lit(1, paused: true));
    }
}
