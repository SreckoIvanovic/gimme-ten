using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GimmeTen.Camera;

namespace GimmeTen.UI;

/// <summary>What is on the cover of the main screen: the scene with the number, the person next to it, and what to do.</summary>
internal partial class BreakView : UserControl
{
    private readonly BreakSession _session;
    private readonly int? _doneToday;
    private readonly bool _showCamera;
    private readonly TranslateTransform _shift = new(); // always the same one: for a new one, WPF would arrange everything again
    private string _said = "";

    /// <param name="doneToday">Breaks done today, without this one. Null: this one doesn't count.</param>
    /// <param name="showCamera">False: only the number, which squats along with the person.</param>
    public BreakView(BreakSession session, int? doneToday, bool showCamera)
    {
        (_session, _doneToday, _showCamera) = (session, doneToday, showCamera);
        Look.Update();
        InitializeComponent();
        Things.RenderTransform = _shift;
        Scene = SceneViews.New(session, alone: false);
        Scene.Fitted += () =>
        {
            Arrange();
            Follow(); // already in the first frame, before anything moves
        };
        Stage.Children.Insert(0, (UIElement)Scene);
        Skip.MouseLeftButtonDown += (_, _) => Skip.CaptureMouse();
        Skip.MouseLeftButtonUp += (_, _) => Skip.ReleaseMouseCapture();
        Refresh(0, 0);
    }

    public IScene Scene { get; }

    /// <summary>The mouse is being held on "Hold Esc to skip".</summary>
    public bool SkipIsHeld => Skip.IsMouseCaptured && Skip.IsMouseOver;

    public event Action? CountdownWanted;
    public event Action? CameraSettingsWanted;

    public void Show(CameraPicture picture)
    {
        if (ShowsPicture) Camera.Show(picture);
        Starting.Visibility = Visibility.Collapsed;
    }

    public void Show(HeadSample sample)
    {
        if (ShowsPicture) Camera.Show(sample, _session.LineY, _session.Depth);
        Starting.Visibility = Visibility.Collapsed;
    }

    private bool ShowsPicture => _showCamera && _session.NeedsCamera;

    /// <summary>Brings everything up to date, once per frame.</summary>
    /// <param name="skipping">How far Esc has got, 0 to 1.</param>
    /// <param name="dt">Seconds since the last time.</param>
    public void Refresh(double skipping, double dt)
    {
        Update(skipping);
        Scene.Refresh(dt);
        Follow();
    }

    /// <summary>What lies on top of the scene comes and goes with it.</summary>
    private void Follow()
    {
        if (Things.Opacity != Scene.WordsShown) Things.Opacity = Scene.WordsShown;
        (_shift.X, _shift.Y) = (Scene.Shift.X, Scene.Shift.Y);
    }

    private void Update(double skipping)
    {
        var phase = _session.Phase;
        if (phase == BreakPhase.Over) return; // it goes as it is, whether all of it was done or not
        bool countdown = phase == BreakPhase.Countdown, finished = _session.IsFinished;

        Camera.Ready = _session.InPlace;
        Scene.ShowsPicture = ShowsPicture;
        Scene.FramesPicture = ShowsPicture && _session.InPlace && _session.Count == 0; // after that the number is all that matters
        if (Set(Picture, ShowsPicture)) Arrange();

        int left = _session.Target - _session.Count;
        string hint = countdown ? Texts.OnYourHonor(left) : Texts.Hint(_session.Hint), reason = countdown ? Texts.Why(_session.Problem, Look.Scene) : Texts.Reason(_session.Hint);
        if (phase == BreakPhase.Counting)
        {
            // Nothing to say is the best that can happen; then there is room for how many are left.
            if (hint.Length == 0) hint = Texts.ToGo(left);
            else if (reason.Length == 0 && left > 1) reason = Texts.ToGo(left);
        }
        string last = _doneToday is { } today ? Texts.Done(today + 1) : Texts.TryDone;
        bool onRail = Scene.Places is { EndsOnRail: true };
        (Hint.Text, Reason.Text) = finished ? Texts.InTwo(last) : (hint, reason);
        string? action = _session.OffersCountdown ? Texts.WithoutCamera
            : countdown && _session.Problem == CameraProblem.Denied ? Texts.CameraSettings : null;
        if (action != null) Action.Content = action;
        Set(Action, action != null);
        Set(Words, !finished || !onRail);

        SkipSlots.Lit = skipping * SkipSlots.Count;
        Set(Skip, !finished);
        LastWords.Text = last;
        Set(LastWords, finished && onRail);

        string say = finished ? last : Texts.Aloud(hint, reason);
        if (!IsLoaded || say == _said) return;
        _said = say;
        Narration.Say(this, say);
    }

    /// <summary>Puts everything in its place, after the size or what there is to see has changed.</summary>
    private void Arrange()
    {
        if (Scene.Places is not { } places) return;
        double pixels = Scene.PixelsPerUnit, scale = places.Scale / pixels;
        bool shows = ShowsPicture;

        Put(Picture, places.Picture.X, places.Picture.Y, 1);
        (Picture.Width, Picture.Height) = (places.Picture.Width / pixels, places.Picture.Height / pixels);

        // Without a picture there is room for letters that can be read from the other end of the room.
        var words = shows ? places.Words : places.Alone;
        Put(Words, words.X, words.Y, scale);
        Words.Width = words.Width / places.Scale;
        // Who has chosen larger letters in Windows gets them here too. All grow by the same amount, so the small ones gain most.
        double more = 12 * (Look.TextScale - 1);
        var (hint, reason) = shows ? places.Letters : places.AloneLetters;
        (Hint.FontSize, Hint.LineHeight) = (hint + more, hint + (shows ? 6 : 8) + more);
        (Reason.FontSize, Reason.LineHeight) = (reason + more, reason + (shows ? 6 : 10) + more);
        (Action.FontSize, Action.Height) = (26 + more, 60 + 2 * more);
        (Starting.FontSize, SkipWords.FontSize, LastWords.FontSize) = (26 + more, 28 + more, 42 + more);

        double rail = places.Rail.Height / places.Scale;
        Put(Skip, places.Rail.X, places.Rail.Y, scale);
        Skip.Height = rail;
        SkipSlots.Width = places.SkipWidth;
        Put(LastWords, places.Rail.X, places.Rail.Y, scale);
        LastWords.Padding = new Thickness(0, (rail - LastWords.FontSize * 1.2) / 2, 0, 0);

        void Put(FrameworkElement element, double x, double y, double size)
        {
            Canvas.SetLeft(element, x / pixels);
            Canvas.SetTop(element, y / pixels);
            element.LayoutTransform = new ScaleTransform(size, size);
        }
    }

    private void Action_Click(object sender, RoutedEventArgs e)
    {
        if (_session.OffersCountdown) CountdownWanted?.Invoke();
        else CameraSettingsWanted?.Invoke();
    }

    /// <summary>True when that changed something.</summary>
    private static bool Set(UIElement element, bool visible)
    {
        var wanted = visible ? Visibility.Visible : Visibility.Collapsed;
        if (element.Visibility == wanted) return false;
        element.Visibility = wanted;
        return true;
    }
}
