using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GimmeTen.Camera;

namespace GimmeTen.UI;

/// <summary>What is on the cover of the main screen: the blind with the number, the person next to it, and what to do.</summary>
internal partial class BreakView : UserControl
{
    private readonly BreakSession _session;
    private readonly int? _doneToday;
    private readonly bool _showCamera;
    private string _said = "";

    /// <param name="doneToday">Breaks done today, without this one. Null: this one doesn't count.</param>
    /// <param name="showCamera">False: only the number, which squats along with the person.</param>
    public BreakView(BreakSession session, int? doneToday, bool showCamera)
    {
        (_session, _doneToday, _showCamera) = (session, doneToday, showCamera);
        Look.Update();
        InitializeComponent();
        Blind = new CountBlind(session, alone: false);
        Blind.Fitted += Arrange;
        Stage.Children.Insert(0, Blind);
        Skip.MouseLeftButtonDown += (_, _) => Skip.CaptureMouse();
        Skip.MouseLeftButtonUp += (_, _) => Skip.ReleaseMouseCapture();
        Refresh(0);
    }

    public CountBlind Blind { get; }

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

    /// <summary>Brings everything but the blind up to date, once per frame.</summary>
    /// <param name="skipping">How far Esc has got, 0 to 1.</param>
    public void Refresh(double skipping)
    {
        var phase = _session.Phase;
        if (phase == BreakPhase.Over) return; // it goes up as it is, whether all of it was done or not
        bool countdown = phase == BreakPhase.Countdown, finished = _session.IsFinished;

        Camera.Ready = _session.InPlace;
        Blind.FramesPicture = ShowsPicture && _session.InPlace && _session.Count == 0; // after that the number is all that matters
        if (Set(Picture, ShowsPicture)) Arrange();

        int left = _session.Target - _session.Count;
        string hint = countdown ? Texts.OnYourHonor(left) : Texts.Hint(_session.Hint), reason = countdown ? Texts.Why(_session.Problem) : Texts.Reason(_session.Hint);
        if (phase == BreakPhase.Counting)
        {
            // Nothing to say is the best that can happen; then there is room for how many are left.
            if (hint.Length == 0) hint = Texts.ToGo(left);
            else if (reason.Length == 0 && left > 1) reason = Texts.ToGo(left);
        }
        (Hint.Text, Reason.Text) = (hint, reason);
        string? action = _session.OffersCountdown ? Texts.WithoutCamera
            : countdown && _session.Problem == CameraProblem.Denied ? Texts.CameraSettings : null;
        if (action != null) Action.Content = action;
        Set(Action, action != null);
        Set(Words, !finished);

        SkipSlots.Lit = skipping * SkipSlots.Count;
        Set(Skip, !finished);
        // The whole blind is full of light now, so the last words are on the rail.
        LastWords.Text = _doneToday is { } today ? Texts.Done(today + 1) : Texts.TryDone;
        Set(LastWords, finished);

        string say = finished ? LastWords.Text : Texts.Aloud(hint, reason);
        if (!IsLoaded || say == _said) return;
        _said = say;
        Narration.Say(this, say);
    }

    /// <summary>Puts everything in its place, after the size or what there is to see has changed.</summary>
    private void Arrange()
    {
        if (Blind.Layout is not { } layout) return;
        double pixels = Blind.PixelsPerUnit, scale = layout.Scale / pixels;
        var (grid, picture, words) = (layout.Grid, layout.Picture, layout.Words);
        bool shows = ShowsPicture;

        int top = grid.Top + picture.Row * grid.Pitch;
        Put(Picture, words.X, top, 1);
        (Picture.Width, Picture.Height) = (picture.Columns * grid.Gap / pixels, picture.Rows * grid.Pitch / pixels);

        // Without a picture there is room for letters that can be read from the other end of the room.
        Put(Words, words.X, shows ? words.Y : top, scale);
        Words.Width = words.Width / layout.Scale;
        // Who has chosen larger letters in Windows gets them here too. All grow by the same amount, so the small ones gain most.
        double more = 12 * (Look.TextScale - 1);
        (Hint.FontSize, Hint.LineHeight) = shows ? (60 + more, 66 + more) : (100 + more, 108 + more);
        (Reason.FontSize, Reason.LineHeight) = shows ? (38 + more, 44 + more) : (42 + more, 52 + more);
        (Action.FontSize, Action.Height) = (26 + more, 60 + 2 * more);
        (Starting.FontSize, SkipWords.FontSize, LastWords.FontSize) = (26 + more, 28 + more, 42 + more);

        double rail = (grid.Height - grid.Floor) / layout.Scale;
        Put(Skip, words.X, grid.Floor, scale);
        Skip.Height = rail;
        Put(LastWords, words.X, grid.Floor, scale);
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
