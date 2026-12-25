using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GimmeTen.UI;
using static GimmeTen.Tests.Person;

namespace GimmeTen.Tests;

/// <summary>
/// A whole break in every scene, from the card until the last of it is gone, with an invented person who gets up, steps back and
/// does three squats.
/// When somebody wants pictures (see <see cref="Ui"/>), tools/make_film.py makes the film in the README out of them.
/// </summary>
public class FilmTests
{
    private const int Width = 1280, Height = 720, PerSecond = 25;
    private const double CardFor = 2.4, CameraTakes = 0.9, StepsBack = 1.7, StartsAt = 3.3, OneSquat = 2.2;

    public static TheoryData<string> Names => [.. Scenes.All.Select(s => s.Name)];

    [Theory]
    [MemberData(nameof(Names))]
    public Task A_whole_break(string scene) => Ui.RunIn(Scenes.Named(scene), () =>
    {
        string name = scene == Scenes.Blind.Name ? "movie" : $"movie-{scene}";
        var session = new BreakSession(3);
        var view = new BreakView(session, 2, showCamera: true) { Width = Width, Height = Height, RenderTransform = new TranslateTransform() };
        view.Scene.Enter();
        var slide = view.Scene.MovesItself ? null : new Slide(Height);

        var card = new WarningCard(3, canPostpone: true);
        var cardWay = new Spring(-170) { Target = 0, Stiffness = 200, Damping = 27 };
        var cardInside = Ui.Inside(card);
        (cardInside.Width, cardInside.Height) = (card.Width, card.Height);
        Canvas.SetLeft(cardInside, Width - card.Width);
        Canvas.SetTop(cardInside, Height - 48 - card.Height);

        var screen = new Canvas { ClipToBounds = true };
        if (Ui.Folder != null) screen.Children.Add(new Image { Source = Ui.Desktop(Width, Height) });
        screen.Children.Add(cardInside);
        screen.Children.Add(view);
        Ui.Fit(screen, Width, Height, 1);

        // Sits close to the screen at first, so the face is big and low in the picture.
        double Near(double t) => 1 - Ease((t - 0.2) / StepsBack);
        var squats = Squats(seconds: OneSquat, start: StartsAt);
        var frames = new Queue<HeadFrame>(new Person { Face = 90, Noise = 0.02 }.Moves(60, t => 2.6 * Near(t) + squats(t), t => 1 + 1.9 * Near(t)));

        var down = new List<double>();
        double landed = 0, up = 0;
        for (int i = 0; up == 0 || i < (up + 0.7) * PerSecond; i++)
        {
            Assert.True(i < 40 * PerSecond, "It doesn't end");
            const double dt = 1.0 / PerSecond;
            double now = i * dt, since = now - CardFor;

            if (since > 0) cardWay.Target = -190;
            cardWay.Step(dt);
            card.Slide.Y = Math.Min(0, cardWay.Value);
            if (since <= 0) card.Update(TimeSpan.FromSeconds(-since + 0.6));
            if (since >= 0)
            {
                session.Tick(since);
                while (session.NeedsCamera && frames.Peek().Seconds + CameraTakes <= since)
                {
                    var f = frames.Dequeue();
                    var sample = new HeadSample(since, new FaceBox(640 - f.FaceHeight / 2, f.CenterY!.Value - f.FaceHeight / 2, f.FaceHeight, f.FaceHeight), 1280, 720);
                    session.See(sample);
                    if (Ui.Folder != null) view.Show(Ui.Room(sample));
                    view.Show(sample);
                }
                view.Refresh(0, dt);
                if (session.Phase == BreakPhase.Over)
                {
                    slide?.GoUp();
                    view.Scene.Leave();
                }
                slide?.Step(dt);
                if (slide is { IsDown: true }) view.Scene.Land();
                down.Add(session.Shown.Depth);
                if (landed == 0 && (slide?.IsDown ?? (view.Scene as SceneView)!.IsIn)) landed = since;
                if (up == 0 && (slide?.IsUp ?? view.Scene.IsGone)) up = now;
            }
            ((TranslateTransform)view.RenderTransform).Y = slide?.Y ?? (since < 0 ? -Height : 0);
            if (Ui.Folder != null) Ui.Draw(screen, $"{name}-{i:000}", 1);
        }

        Assert.Equal((BreakOutcome.Completed, 3), (session.Outcome, session.Count));
        Assert.InRange(landed, 0.3, 1.3);
        Assert.InRange(up - CardFor, 10, 16);
        Assert.Equal(3, down.Zip(down.Skip(1)).Count(d => d.First < 1 && d.Second >= 1));
    });
}
