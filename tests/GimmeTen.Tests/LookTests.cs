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

    /// <summary>Four squats, and then more than half a minute of others in which the face is gone.</summary>
    private static Stage Losing(double standingAt)
    {
        var (person, deep) = (new Person { Face = 90, StandingAt = standingAt }, Squats(depth: 2.8, start: 2));
        return new Stage().Watch(person.Moves(14, Squats(start: 2, count: 4))).Watch(person.Moves(35.6, deep).Select(f => deep(f.Seconds) > 0.4 ? new HeadFrame(f.Seconds, null) : f));
    }

    /// <summary>Every state a break can be in.</summary>
    internal static readonly Dictionary<string, Func<Stage>> States = new()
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
        ["look-up"] = () => Losing(standingAt: 200),
        ["too-deep"] = () => Losing(standingAt: 420),
        ["last-one"] = () => After(9),
        ["twenty"] = () => After(19, 20),
        ["busy"] = () => { var s = new Stage().Wait(1); s.Session.CameraFailed(CameraProblem.Busy); return s.Wait(28.5); },
        ["denied"] = () => { var s = new Stage().Wait(1); s.Session.CameraFailed(CameraProblem.Denied); return s.Wait(1); },
        ["done"] = () => After(10),
    };

    public static TheoryData<string> StateNames => [.. States.Keys];

    /// <summary>The contrast themes that come with Windows 11.</summary>
    private static readonly Dictionary<string, ContrastTheme> ContrastThemes = new()
    {
        ["Aquatic"] = Theme("#202020", "#FFFFFF", "#8EE3F0", "#263B50"),
        ["Desert"] = Theme("#FFFAEF", "#3D3D3D", "#903909", "#FFF5E3"),
        ["Dusk"] = Theme("#2D3236", "#FFFFFF", "#A1BFDE", "#212D3B"),
        ["Night sky"] = Theme("#000000", "#FFFFFF", "#D6B4FD", "#2B2B2B"),
    };

    public static TheoryData<string> ContrastThemeNames => [.. ContrastThemes.Keys];

    private static ContrastTheme Theme(string back, string text, string picked, string onPicked)
    {
        static System.Windows.Media.Color Of(string colour) => (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colour);
        return new(Of(back), Of(text), Of(picked), Of(onPicked));
    }

    /// <summary>Real pixels and the scale that Windows suggests for them.</summary>
    internal static readonly (int Width, int Height, double Scale)[] Sizes =
    [
        (1920, 1080, 1.25), (1366, 768, 1), (1280, 720, 1), (3840, 2160, 2), (2560, 1600, 1.5), (2256, 1504, 1.5),
        (1920, 1200, 1), (3440, 1440, 1), (1280, 1024, 1), (1080, 1920, 1), (800, 600, 1),
    ];

    public static TheoryData<int, int, double> Screens
    {
        get
        {
            var screens = new TheoryData<int, int, double>();
            foreach (var (width, height, scale) in Sizes) screens.Add(width, height, scale);
            return screens;
        }
    }

    /// <param name="frames">Enough for everything that moves to come to rest.</param>
    internal static BreakView Show(Stage stage, bool showCamera, int width, int height, double scale, double skipping = 0, int frames = 90)
    {
        var view = new BreakView(stage.Session, 2, showCamera);
        Ui.Fit(view, width, height, scale);
        if (stage.Session.Phase != BreakPhase.Starting)
        {
            view.Show(Ui.Room(stage.Last));
            view.Show(stage.Last);
        }
        for (int i = 0; i < frames; i++) view.Refresh(skipping, 1 / 60.0);
        view.UpdateLayout();
        return view;
    }

    internal static void Fits(BreakView view, string what)
    {
        double wide = view.ActualWidth;
        Assert.All(new System.Windows.FrameworkElement[] { view.Skip, view.LastWords }, words => Assert.InRange(System.Windows.Controls.Canvas.GetLeft(words) + words.DesiredSize.Width, 0, wide));
        if (view.Words.Visibility != System.Windows.Visibility.Visible) return;
        double pixels = view.Scene.PixelsPerUnit, bottom = (System.Windows.Controls.Canvas.GetTop(view.Words) + view.Words.DesiredSize.Height) * pixels;
        var room = view.Picture.Visibility == System.Windows.Visibility.Visible ? view.Scene.Places!.Words : view.Scene.Places!.Alone;
        Assert.True(bottom <= room.Bottom + 1, $"{what}: the words end at {bottom:0}, but there is room until {room.Bottom:0}");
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

    /// <summary>Somebody has chosen the largest letters that Windows has, or some in between.</summary>
    [Theory]
    [MemberData(nameof(Screens))]
    public async Task Every_screen_has_room_for_larger_letters(int width, int height, double scale)
    {
        foreach (double text in new[] { 1.5, 2.25 })
            await Ui.RunWith(null, text, () =>
            {
                foreach (var (name, state) in States)
                    foreach (bool camera in new[] { true, false })
                    {
                        bool draw = Ui.Folder != null && name is "no-face" or "busy";
                        var view = Show(state(), camera, width, height, scale, frames: draw ? 90 : 1);
                        if (draw) Ui.Draw(view, $"text-{text * 100}-{width}x{height}-{name}{(camera ? "" : "-alone")}", scale);
                        Fits(view, $"{name}, {width} x {height}, letters {text}");
                    }
            });
    }

    /// <summary>Everything that isn't one of the four colours has to be an edge between two of them.</summary>
    [Theory]
    [MemberData(nameof(ContrastThemeNames))]
    public Task A_contrast_theme_leaves_no_other_colours(string name) => Ui.RunWith(ContrastThemes[name], 1, () =>
    {
        var theme = ContrastThemes[name];
        System.Windows.Media.Color[] own = [theme.Back, theme.Text, theme.Picked, theme.OnPicked];
        void Check(byte[] pixels, string what)
        {
            var colours = new HashSet<(int B, int G, int R)>();
            for (int i = 0; i < pixels.Length; i += 4) if (pixels[i + 3] == 255) colours.Add((pixels[i], pixels[i + 1], pixels[i + 2]));
            var others = colours.Where(c => !own.Any(a => own.Any(b => Between(a, b, c)))).ToList();
            Assert.True(others.Count == 0, $"{what}: {string.Join(", ", others.Take(5).Select(c => $"#{c.R:X2}{c.G:X2}{c.B:X2}"))}");
        }
        static bool Between(System.Windows.Media.Color a, System.Windows.Media.Color b, (int B, int G, int R) c)
        {
            double r = b.R - a.R, g = b.G - a.G, u = b.B - a.B, all = r * r + g * g + u * u;
            double part = all == 0 ? 0 : Math.Clamp(((c.R - a.R) * r + (c.G - a.G) * g + (c.B - a.B) * u) / all, 0, 1);
            return Math.Abs(a.R + part * r - c.R) <= 4 && Math.Abs(a.G + part * g - c.G) <= 4 && Math.Abs(a.B + part * u - c.B) <= 4;
        }

        foreach (string state in new[] { "stand-up", "no-face", "ready", "down", "busy", "done" })
        {
            Check(Ui.Draw(Show(States[state](), false, 1920, 1080, 1.25, state == "stand-up" ? 0.5 : 0), $"contrast-{name}-{state}", 1.25), state);
            if (Ui.Folder != null) Ui.Draw(Show(States[state](), true, 1920, 1080, 1.25), $"contrast-{name}-{state}-camera", 1.25);
        }
        foreach (var (window, inside) in Windows(Folder)) Check(Ui.Draw(inside, $"contrast-{name}-{window}", 1), window);
    });

    [Fact]
    public async Task After_a_contrast_theme_everything_is_as_before()
    {
        byte[] Picture() => Ui.Draw(Show(States["ready"](), true, 960, 540, 1), "back-to-usual", 1);
        byte[] before = [], after = [];
        await Ui.Run(() => before = Picture());
        await Ui.RunWith(ContrastThemes["Desert"], 2, () => Assert.NotEqual(before, Picture()));
        await Ui.Run(() => after = Picture());
        Assert.Equal(before, after);
    }

    /// <summary>The slats repeat one small picture. On every scale it has to fall exactly on the pixels, or they get blurred.</summary>
    [Theory]
    [MemberData(nameof(Screens))]
    public Task All_slats_are_equally_sharp(int width, int height, double scale) => Ui.Run(() => IsSharp(width, height, scale));

    internal static void IsSharp(int width, int height, double scale)
    {
        var blind = new Blind { Plan = (w, h) => BlindLayout.For(w, h).Grid };
        Ui.Fit(blind, width, height, scale);
        var pixels = Ui.Draw(blind, $"slats-{Look.Theme.Name}-{width}x{height}", scale);
        var grid = blind.Grid!;
        var room = Look.Colour("Room");
        var piece = WeavePiece.Of(grid, Look.Theme.Slat);

        for (int y = 0; y < grid.Floor - 3 * Math.Max(1, grid.Pitch / 34); y++)
            for (int x = 0; x < width; x += 1 + x % 3)
            {
                int wide = piece.Columns * grid.Gap, i = ((y - grid.Top) % (piece.Rows * grid.Pitch) * wide + (x - grid.Left) % wide) * 4, at = (y * width + x) * 4;
                double expected = piece.Pixels[i + 1] + room.G * (255 - piece.Pixels[i + 3]) / 255.0;
                if (Math.Abs(pixels[at + 1] - expected) > 2) Assert.Fail($"{x}, {y}: {pixels[at + 1]} instead of {expected:0}");
            }
    }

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
                view.Refresh(0, 1 / 60.0);
                if (i % 6 == 0) Ui.Draw(view, $"film-{name}-{i / 6:00}", 1);
            }
        }

        var start = new BreakView(new Stage().Session, 2, true);
        start.Scene.Enter();
        Ui.Fit(start, 960, 540, 1);
        start.Scene.Refresh(1 / 60.0);
        Assert.Equal(1, Lit(start.Blind()));
        start.Scene.Land();
        Film(start, "start", 0.6);
        Assert.InRange(Lit(start.Blind()), 0.02, 0.4);

        var stage = After(9);
        var end = Show(stage, true, 960, 540, 1);
        Assert.InRange(Lit(end.Blind()), 0.02, 0.4);
        stage.Watch(new Person { Face = 90 }.Moves(3, Squats(start: 0, count: 1)));
        Assert.True(stage.Session.IsFinished);
        Film(end, "end", 0.9);
        Assert.Equal(1, Lit(end.Blind()));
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
        for (int i = 0; i < 30; i++) view.Refresh(1, 1 / 60.0);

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

    /// <summary>Everything there is besides the cover, in the size it gives itself.</summary>
    internal static IEnumerable<(string Name, System.Windows.FrameworkElement Inside)> Windows(string folder, double scale = 1)
    {
        var settings = new SettingsStore(Path.Combine(folder, "settings.json"), _ => { });
        settings.Change(s => (s.Scene, s.Theme) = (Look.AskScene().Name, Look.AskTheme().Name));
        var stats = new StatsStore(Path.Combine(folder, "stats.json"), _ => { });
        SettingsWindow.AskNow = () => new DateTime(2026, 12, 24, 15, 0, 0); // a Thursday
        int[] breaks = [0, 3, 5, 4, 6, 0, 0, 5, 6, 4, 7, 3, 1, 0, 6, 5, 8, 6, 4, 0, 2, 7, 6, 5, 4];
        for (int day = 0; day < breaks.Length; day++)
            for (int i = 0; i < breaks[day]; i++)
                stats.Record(i == 2 && day % 5 == 1 ? BreakOutcome.Skipped : BreakOutcome.Completed, i == 2 && day % 5 == 1 ? 4 : 10, SettingsWindow.AskNow().AddDays(day - breaks.Length + 1));
        foreach (var (name, window) in new (string, System.Windows.Window)[]
        {
            ("card", new WarningCard(10, canPostpone: true)), ("card-last", new WarningCard(10, canPostpone: false)),
            ("settings", new SettingsWindow(settings, stats)), ("welcome", new WelcomeWindow(settings.Current)),
            ("camera-check", new CameraCheckWindow(() => throw new InvalidOperationException("Tests never open a camera"), folder, new Services.Sounds(() => false))),
        })
        {
            if (window is WarningCard card) { card.Slide.Y = 0; card.Update(TimeSpan.FromSeconds(21)); }
            var inside = Ui.Inside(window);
            var size = Ui.Measure(inside, new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity), scale);
            if (window is WarningCard) size = new System.Windows.Size(window.Width, window.Height);
            Ui.Fit(inside, (int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale), scale);
            yield return (name, inside);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    public Task The_windows(double scale) => Ui.Run(() =>
    {
        foreach (var (name, inside) in Windows(Folder, scale))
        {
            Ui.Draw(inside, $"{name}-{scale * 100}", scale);
            // The smallest common screen, 1366 x 768 at 100% or 1920 x 1080 at 150%, without the taskbar and the title bar.
            Assert.InRange(inside.ActualHeight, 100, 640);
        }
    });

    /// <summary>With larger letters they get larger as a whole. When the screen has no room for that, there is a scroll bar.</summary>
    [Theory]
    [InlineData(1.3)]
    [InlineData(2.25)]
    public async Task The_windows_with_larger_letters(double text)
    {
        var usual = new Dictionary<string, double>();
        await Ui.Run(() => { foreach (var (name, inside) in Windows(Folder)) usual[name] = inside.ActualWidth; });
        await Ui.RunWith(null, text, () =>
        {
            foreach (var (name, inside) in Windows(Folder))
            {
                Ui.Draw(inside, $"text-{text * 100}-{name}", 1);
                if (name == "camera-check") continue; // only for developers
                double wide = name == "settings" && text > 1.7 ? usual["welcome"] : usual[name]; // then the themes are below each other
                Assert.InRange(inside.ActualWidth, wide * text * 0.9, 1536);
                Assert.InRange(inside.ActualHeight, 100, 816);
            }
        });
    }

    /// <summary>What somebody is typing when the cover comes down must not press a button. Later the keyboard may, for those who have no mouse.</summary>
    [Fact]
    public Task Keys_press_no_button_at_first() => Ui.Run(() =>
    {
        var cover = new CoverWindow(new System.Windows.Int32Rect(0, 0, 100, 100), new System.Windows.Controls.Border(), new CountBlind(new BreakSession(1), alone: true), moves: false);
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
