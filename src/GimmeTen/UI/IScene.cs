using System.Windows;

namespace GimmeTen.UI;

/// <summary>
/// What covers a screen during a break: it says how many squats are done, and does what the person does. The picture of the
/// person and the words are the same in every scene and lie on top of it.
/// </summary>
internal interface IScene
{
    /// <summary>Where the picture and the words go. Null as long as it has no size.</summary>
    Places? Places { get; }
    double PixelsPerUnit { get; }

    /// <summary>The places have changed.</summary>
    event Action? Fitted;

    /// <summary>There is a picture of the person.</summary>
    bool ShowsPicture { get; set; }

    /// <summary>The person is in the right place and can start: light all around the picture.</summary>
    bool FramesPicture { get; set; }

    /// <summary>It comes and goes inside of its window, and around it the rest of the screen can be seen. Otherwise the window slides.</summary>
    bool MovesItself { get; }

    /// <summary>After <see cref="Leave"/>: there is nothing left of it.</summary>
    bool IsGone { get; }

    /// <summary>How far the picture and the words are from their places while it comes and goes, in units of WPF.</summary>
    Vector Shift { get; }

    /// <summary>How much can be seen of the picture and the words, 0 to 1.</summary>
    double WordsShown { get; }

    /// <summary>It is about to come. Without this it is there from the beginning.</summary>
    void Enter();

    /// <summary>The window has slid all the way in. Who moves without it knows that already.</summary>
    void Land();

    void Leave();

    /// <summary>Moves everything on, once per frame.</summary>
    void Refresh(double dt);
}

internal static class SceneViews
{
    /// <summary>The scene in use.</summary>
    /// <param name="alone">There is nothing else on this screen, so everything is in the middle.</param>
    public static IScene New(BreakSession session, bool alone) => New(Look.Scene, () => Moment.Of(session), alone) ?? (IScene)new CountBlind(session, alone);

    /// <summary>Null for the blind.</summary>
    public static SceneView? New(Scene scene, Func<Moment?> ask, bool alone) =>
        scene == Scenes.Lift ? new LiftScene(ask, alone) :
        scene == Scenes.Sun ? new SunScene(ask, alone) :
        scene == Scenes.Balloon ? new BalloonScene(ask, alone) :
        scene == Scenes.Bridges ? new BridgeScene(ask, alone) : null;
}
