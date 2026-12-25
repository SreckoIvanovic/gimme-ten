using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GimmeTen.UI;

namespace GimmeTen.Tests;

/// <summary>What covers the screen can be chosen. Whatever it is, it has to say how many squats are done.</summary>
public class SceneTests : TempFolder
{
    /// <summary>All but the blind. That one has its own tests, because it is the usual one.</summary>
    public static TheoryData<string> Names => [.. Scenes.All.Skip(1).Select(s => s.Name)];

    [Fact]
    public void Each_is_something_else()
    {
        Assert.Same(Scenes.Blind, Scenes.All[0]); // the usual one comes first
        Assert.Distinct(Scenes.All.Select(s => s.Name.ToLowerInvariant()));
        Assert.Distinct(Scenes.All.Select(s => s.About));
        Assert.Distinct(Scenes.All.Select(s => s.Begins));
        Assert.Distinct(Scenes.All.Select(s => s.Follow));
    }

    [Theory]
    [InlineData("Blind", "Blind")]
    [InlineData("lift", "Lift")]
    [InlineData("", "Blind")]
    [InlineData("From a newer version", "Blind")]
    public void A_name_that_nobody_knows_means_the_usual_one(string name, string expected) => Assert.Equal(expected, Scenes.Named(name).Name);

    /// <summary>It has only four colours, and a blind is all that can be made of them.</summary>
    [Fact]
    public Task In_a_contrast_theme_it_is_always_the_blind() => Ui.RunWith(new(Colors.Black, Colors.White, Colors.Cyan, Colors.Black), 1, () =>
    {
        Look.AskScene = () => Scenes.Lift;
        try
        {
            Assert.IsType<CountBlind>(new BreakView(new BreakSession(3), 0, true).Scene);
            Assert.Same(Scenes.Blind, Look.Scene);
        }
        finally { Look.AskScene = () => Scenes.Blind; }
    });

    // ---- reading it ----------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Names))]
    public Task Every_state_fits_on_the_screen(string name) => Ui.RunIn(Scenes.Named(name), () =>
    {
        foreach (var (state, stage) in LookTests.States)
            foreach (bool camera in new[] { true, false })
            {
                var view = LookTests.Show(stage(), camera, 1920, 1080, 1.25, state == "stand-up" ? 0.6 : 0);
                Ui.Draw(view, $"scene-{name}-{state}{(camera ? "" : "-alone")}", 1.25);
                LookTests.Fits(view, state);
            }
    });

    /// <summary>With the usual letters, with the largest that Windows has, and with some in between.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public async Task Every_screen_has_room_for_everything(string name)
    {
        foreach (double text in new[] { 1, 1.5, 2.25 })
            await Ui.RunIn(Scenes.Named(name), () =>
            {
                foreach (var (width, height, scale) in LookTests.Sizes)
                    foreach (string state in new[] { "starting", "tilt-down", "no-face", "counting", "busy", "denied", "done" })
                        foreach (bool camera in new[] { true, false })
                        {
                            bool draw = Ui.Folder != null && (state is "no-face" or "counting" or "busy") && (camera || state == "busy");
                            var view = LookTests.Show(LookTests.States[state](), camera, width, height, scale, frames: draw ? 90 : 1);
                            if (draw) Ui.Draw(view, $"scene-{name}-{width}x{height}-{text * 100}-{state}{(camera ? "" : "-alone")}", scale);
                            LookTests.Fits(view, $"{state}, {width} x {height}, letters {text}");
                        }
            }, text);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public Task Colours_can_be_told_from_what_is_behind_them(string name) => Ui.Run(() => ThemeTests.HasContrast(Scenes.Named(name).Theme!));

    /// <summary>The words lie on top of the scene. Whatever is behind them at that moment, they can be read.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public async Task Nothing_behind_the_words_makes_them_hard_to_read(string name)
    {
        foreach (var (width, height, text) in new[] { (1280, 720, 1), (1280, 720, 2.25), (800, 600, 1), (720, 1280, 1), (720, 1280, 2.25) })
            await Ui.RunIn(Scenes.Named(name), () =>
            {
                foreach (string state in new[] { "stand-up", "no-face", "ready", "counting", "down", "last-one", "busy", "denied", "done" })
                {
                    var view = LookTests.Show(LookTests.States[state](), true, width, height, 1);
                    var scene = (SceneView)view.Scene;
                    var pixels = Pixels(scene, width, height);
                    var theme = Look.Theme;
                    foreach (FrameworkElement words in new FrameworkElement[] { view.Words, view.Skip })
                    {
                        if (words.Visibility != Visibility.Visible) continue;
                        var place = new Rect(Canvas.GetLeft(words), Canvas.GetTop(words), words.DesiredSize.Width, words.DesiredSize.Height);
                        foreach (var behind in Inside(pixels, width, height, place).Distinct())
                        {
                            string where = $"{state}, {width} x {height}, letters {text}, {behind}";
                            Assert.True(DaylightTests.Contrast(theme.Chalk, behind) >= 7, $"{where}: {DaylightTests.Contrast(theme.Chalk, behind):0.0}");
                            Assert.True(DaylightTests.Contrast(theme.Haze, behind) >= 4.5, $"{where}: {DaylightTests.Contrast(theme.Haze, behind):0.0} for the small ones");
                        }
                    }
                }
            }, text);
    }

    private static IEnumerable<Rgb> Inside(byte[] pixels, int width, int height, Rect place)
    {
        for (int y = Math.Max(0, (int)place.Top); y < Math.Min(height, place.Bottom); y++)
            for (int x = Math.Max(0, (int)place.Left); x < Math.Min(width, place.Right); x++)
            {
                int i = (y * width + x) * 4;
                yield return new Rgb(pixels[i + 2], pixels[i + 1], pixels[i]);
            }
    }

    /// <summary>From two metres, or without glasses, all that is left of a screen is the number and what is around it.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public Task The_number_can_be_seen_from_afar(string name) => Ui.RunIn(Scenes.Named(name), () =>
    {
        const int width = 960, height = 540;
        foreach (int target in new[] { 5, 10, 20 })
            for (int done = 0; done <= target; done++)
                foreach (double depth in done == target ? new[] { 0.0 } : [0, 1])
                {
                    var view = Still(name, new(done, target, depth, Ready: true, Finished: done == target), width, height);
                    string what = $"{done} of {target}, {depth} deep";
                    if (view.Figure is not var (number, middle, high))
                    {
                        Assert.True(depth > 0, $"{what}: there is no number"); // some hide it when it changes
                        continue;
                    }
                    Assert.InRange(number, done, done + 1); // some already show the one that is being done
                    var bounds = Flat.NumberShape(number).Bounds;
                    bounds = new Rect(middle.X + bounds.X * high, middle.Y + bounds.Y * high, bounds.Width * high, bounds.Height * high);
                    Assert.True(new Rect(0, 0, width, height).Contains(bounds) && bounds.Left > view.Layout!.Places!.Words.Right, $"{what}: it is at {bounds}");
                    Assert.True(high >= height * 0.2, $"{what}: it is only {high:0} high");

                    var shape = new DrawingVisual();
                    using (var d = shape.RenderOpen()) d.Number(0xFFFFFF, number, middle.X, middle.Y, high);
                    var (pixels, mask) = (Pixels(view, width, height), Pixels(shape, width, height));
                    List<double> on = [], around = [];
                    var near = Rect.Inflate(bounds, high * 0.08, high * 0.08);
                    for (int y = (int)near.Top; y < near.Bottom; y++)
                        for (int x = (int)near.Left; x < near.Right; x++)
                        {
                            int i = (y * width + x) * 4;
                            if (mask[i + 3] is 0 or 255) (mask[i + 3] == 255 ? on : around).Add(new Rgb(pixels[i + 2], pixels[i + 1], pixels[i]).Luminance);
                        }
                    double contrast = (Math.Max(on.Average(), around.Average()) + 0.05) / (Math.Min(on.Average(), around.Average()) + 0.05);
                    Assert.True(contrast >= 3, $"{what}: {contrast:0.00}");
                }
    });

    // ---- coming and going ----------------------------------------------------------------------------------------

    /// <summary>Around it, and through every gap, the apps underneath would be seen.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public Task It_covers_everything(string name) => Ui.RunIn(Scenes.Named(name), () =>
    {
        foreach (var (width, height, scale) in LookTests.Sizes)
            foreach (bool alone in new[] { false, true })
                foreach (var moment in new Moment[] { new(0, 10, 0, false, false), new(3, 10, 0.4, true, false), new(9, 10, 1.15, true, false), new(10, 10, 0, true, true) })
                {
                    var view = Still(name, moment, width, height, scale, alone, frames: 20);
                    var pixels = Pixels(view, width, height, scale);
                    for (int i = 3; i < pixels.Length; i += 4)
                        if (pixels[i] != 255) Assert.Fail($"{width} x {height}{(alone ? " alone" : "")}, {moment}: a hole at {i / 4 % width}, {i / 4 / width}");
                }
    });

    [Theory]
    [MemberData(nameof(Names))]
    public Task It_begins_with_the_desktop_and_ends_with_it(string name) => Ui.RunIn(Scenes.Named(name), () =>
    {
        const int width = 960, height = 540;
        double Covered(SceneView view) => Pixels(view, width, height) is var p ? Enumerable.Range(0, width * height).Average(i => p[i * 4 + 3] / 255.0) : 0;

        foreach (bool finished in new[] { true, false })
        {
            Moment? moment = new Moment(0, 10, 0, false, false);
            var view = SceneViews.New(Scenes.Named(name), () => moment, alone: false)!;
            view.Enter();
            Ui.Fit(view, width, height, 1);
            Assert.InRange(Covered(view), 0, 0.01);

            double before = 0, came = 0;
            for (; !view.IsIn; came += 1 / 60.0)
            {
                view.Refresh(1 / 60.0);
                double now = Covered(view);
                Assert.True(now >= before - 0.02, $"{came:0.00} s: {now:0.00} after {before:0.00}");
                before = now;
            }
            Assert.Equal(1, before);
            Assert.InRange(came, 0.4, 1.6);

            moment = finished ? new Moment(10, 10, 0, true, true) : new Moment(4, 10, 0.3, true, false);
            for (int i = 0; i < 90; i++) view.Refresh(1 / 60.0);
            Assert.Equal(1, Covered(view));
            moment = null; // it is over
            view.Leave();
            double went = 0;
            for (; !view.IsGone; went += 1 / 60.0)
            {
                view.Refresh(1 / 60.0);
                Assert.True(went < 2, "It doesn't leave");
            }
            Assert.Equal(0, Covered(view));
            Assert.InRange(went, 0.4, 1.6);
        }
    });

    /// <summary>
    /// The window is there a moment before anything in it moves, and at the end one can see through it again. Words over the desktop would
    /// flash up, or hang in the air.
    /// </summary>
    [Theory]
    [MemberData(nameof(Names))]
    public async Task The_words_are_only_where_the_scene_is(string name)
    {
        foreach (double letters in new[] { 1, 2.25 })
            await Ui.RunIn(Scenes.Named(name), () =>
            {
                foreach (var (width, height, scale) in LookTests.Sizes)
                {
                    var view = new BreakView(new BreakSession(10), 2, showCamera: true);
                    view.Scene.Enter();
                    Ui.Fit(view, width, height, scale);
                    Check(view, width, height, scale, "before it comes");
                }
                foreach (var (width, height) in new[] { (640, 360), (360, 640) })
                {
                    var view = new BreakView(new BreakSession(10), 2, showCamera: true);
                    view.Scene.Enter();
                    Ui.Fit(view, width, height, 1);
                    for (int i = 1; i <= 40; i++)
                    {
                        view.Refresh(0, 1 / 30.0);
                        Check(view, width, height, 1, $"{i / 30.0:0.00} s after it came");
                    }
                    foreach (string state in new[] { "counting", "done" })
                    {
                        view = LookTests.Show(LookTests.States[state](), true, width, height, 1);
                        view.Scene.Leave();
                        for (int i = 1; !view.Scene.IsGone; i++)
                        {
                            view.Refresh(0, 1 / 30.0);
                            Check(view, width, height, 1, $"{state}, {i / 30.0:0.00} s after it left");
                        }
                    }
                }
            }, letters);

        void Check(BreakView view, int width, int height, double scale, string when)
        {
            view.UpdateLayout(); // as WPF does before every frame
            byte[] all = Pixels(view, width, height, scale), scene = Pixels((Visual)view.Scene, width, height, scale);
            for (int i = 3; i < all.Length; i += 4)
                if (all[i] > scene[i] + 3) Assert.Fail($"{width} x {height}, {when}: something at {i / 4 % width}, {i / 4 / width}");
        }
    }

    /// <summary>Some people get dizzy from things that move, and have turned that off in Windows.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public Task Without_animations_everything_is_in_its_place_at_once(string name) => Ui.RunIn(Scenes.Named(name), () =>
    {
        Motion.ForcedOff = true;
        try
        {
            var moment = new Moment(0, 10, 0, false, false);
            var view = SceneViews.New(Scenes.Named(name), () => moment, alone: false)!;
            Ui.Fit(view, 960, 540, 1);
            view.Refresh(1 / 60.0);
            Assert.True(view.IsIn);

            moment = new Moment(4, 10, 0, true, false);
            view.Refresh(1 / 60.0);
            var first = Pixels(view, 960, 540);
            for (int i = 0; i < 60; i++) view.Refresh(1 / 60.0);
            Assert.Equal(first, Pixels(view, 960, 540));

            view.Leave();
            view.Refresh(1 / 60.0);
            Assert.False(view.IsGone); // the window fades away, with all of it
            Assert.Equal(first, Pixels(view, 960, 540));
        }
        finally { Motion.ForcedOff = false; }
    });

    [Theory]
    [MemberData(nameof(Names))]
    public Task The_other_screens_show_the_number_too(string name) => Ui.RunIn(Scenes.Named(name), () =>
    {
        var view = Still(name, new(4, 10, 0, true, false), 1920, 1080, alone: true);
        Ui.Draw(view, $"scene-{name}-other-screen", 1);

        Assert.Null(view.Places);
        Assert.InRange(view.Figure!.Value.Middle.X, 700, 1220);
        Assert.Equal("4 of 10", System.Windows.Automation.AutomationProperties.GetName(view));
    });

    /// <summary>In the settings it comes in front of the last one, and shows what a squat does to it.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public Task In_the_settings_it_does_one_squat(string name) => Ui.Run(() =>
    {
        const int width = 322, height = 284;
        int landed = 0, frames = 0;
        var shown = new SquattingScene(Scenes.Named(name), 10);
        shown.Come(() => landed++);
        Ui.Fit(shown, width, height, 1);
        Assert.False(shown.IsIn);

        var said = new List<string>();
        for (; shown.Moves; frames++)
        {
            shown.Step(1 / 60.0);
            Assert.True(shown.IsIn || landed == 0, "What is behind it can still be seen");
            string now = System.Windows.Automation.AutomationProperties.GetName(shown.Child);
            if (said.LastOrDefault() != now) said.Add(now);
            if (Ui.Folder != null && frames % 24 == 0) Ui.Draw(shown, $"preview-{name}-{frames:000}", 1);
            Assert.True(frames < 700, "It never comes to rest");
        }
        Assert.Equal(1, landed);
        Assert.Equal(["6 of 10", "7 of 10"], said);
        Assert.InRange(frames / 60.0, 6, 10);
    });

    /// <summary>The card, the settings and the menu have the colours of the scene.</summary>
    [Theory]
    [MemberData(nameof(Names))]
    public Task The_windows_go_with_it(string name) => Ui.RunIn(Scenes.Named(name), () =>
    {
        foreach (var (window, inside) in LookTests.Windows(Folder, 1.5))
        {
            Ui.Draw(inside, $"scene-{name}-{window}", 1.5);
            Assert.InRange(inside.ActualHeight, 100, 640);
        }
    });

    // --------------------------------------------------------------------------------------------------------------

    /// <summary>The scene by itself, after everything has come to rest.</summary>
    private static SceneView Still(string name, Moment moment, int width, int height, double scale = 1, bool alone = false, int frames = 120)
    {
        var view = SceneViews.New(Scenes.Named(name), () => moment, alone)!;
        Ui.Fit(view, width, height, scale);
        for (int i = 0; i < frames; i++) view.Refresh(1 / 60.0);
        return view;
    }

    private static byte[] Pixels(Visual visual, int width, int height, double scale = 1)
    {
        var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(visual);
        var pixels = new byte[width * height * 4];
        picture.CopyPixels(pixels, width * 4, 0);
        return pixels;
    }
}
