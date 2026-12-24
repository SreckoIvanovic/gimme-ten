using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GimmeTen.Camera;

namespace GimmeTen.UI;

/// <summary>What is on the cover of the main screen: the person on the left, the count and what to do on the right.</summary>
internal partial class BreakView : UserControl
{
    private readonly BreakSession _session;
    private readonly int? _doneToday;
    private readonly bool _showCamera;
    private readonly Spring _bump = new(1) { Stiffness = 320, Damping = 15 };
    private double _pace;

    /// <param name="doneToday">Breaks done today, without this one. Null: this one doesn't count.</param>
    /// <param name="showCamera">False: the drawn figure instead of the picture.</param>
    public BreakView(BreakSession session, int? doneToday, bool showCamera)
    {
        (_session, _doneToday, _showCamera) = (session, doneToday, showCamera);
        InitializeComponent();
        Dots.Total = session.Target;
        session.Counted += _ => { if (SystemParameters.ClientAreaAnimation) _bump.Velocity = 2.6; };
        Skip.MouseLeftButtonDown += (_, _) => Skip.CaptureMouse();
        Skip.MouseLeftButtonUp += (_, _) => Skip.ReleaseMouseCapture();
        Refresh(0, 0);
    }

    /// <summary>The mouse is being held on "Hold Esc to skip".</summary>
    public bool SkipIsHeld => Skip.IsMouseCaptured && Skip.IsMouseOver;

    public event Action? CountdownWanted;
    public event Action? CameraSettingsWanted;

    public void Show(CameraPicture picture)
    {
        if (_showCamera && _session.NeedsCamera) Camera.Show(picture);
        Starting.Visibility = Visibility.Collapsed;
    }

    public void Show(HeadSample sample) => Person.Show(sample, _session.LineY, _session.Depth);

    private HeadView Person => _showCamera && _session.NeedsCamera ? Camera : Figure;

    /// <summary>Brings everything up to date, once per frame.</summary>
    /// <param name="skipping">How far Esc has got, 0 to 1.</param>
    public void Refresh(double dt, double skipping)
    {
        var phase = _session.Phase;
        bool countdown = phase == BreakPhase.Countdown, done = phase == BreakPhase.Done;

        // left
        Set(Camera, Person == Camera);
        Set(Figure, Person == Figure);
        Set(Starting, Person == Camera && phase == BreakPhase.Starting);
        Person.Ready = _session.InPlace || done;
        if (countdown)
        {
            // Without a camera the figure sets the pace: one squat every six seconds, half of it standing.
            _pace += dt;
            double into = _pace % BreakSession.CountdownSecondsPerSquat;
            Figure.Pose(into < 3 ? 1.15 * (1 - Math.Cos(2 * Math.PI * into / 3)) / 2 : 0, true);
        }
        if (done) Figure.Pose(0, true);
        Figure.Step(dt);

        // right
        int paced = _session.Target - (int)Math.Ceiling(_session.CountdownLeft / BreakSession.CountdownSecondsPerSquat);
        Number.Text = (countdown ? (int)Math.Ceiling(_session.CountdownLeft) : _session.Count).ToString(CultureInfo.InvariantCulture);
        Number.Opacity = phase is BreakPhase.Starting or BreakPhase.Framing ? 0.3 : 1;
        Number.Foreground = done ? (Brush)FindResource("Good") : (Brush)FindResource("Fg");
        Unit.Text = countdown ? "seconds" : "";
        Dots.Done = countdown ? paced : _session.Count;
        Hint.Text = done ? (_doneToday is { } today ? Texts.Done(today + 1) : Texts.TryDone)
            : countdown ? Texts.OnYourHonor(_session.Target - _session.Count)
            : Texts.Hint(_session.Hint);
        Why.Text = countdown ? Texts.Why(_session.Problem) : "";

        string? action = _session.OffersCountdown ? $"Count {_session.Target * BreakSession.CountdownSecondsPerSquat:0} seconds instead"
            : countdown && _session.Problem == CameraProblem.Denied ? "Open the camera settings" : null;
        if (action != null) Action.Content = action;
        Action.Visibility = action != null ? Visibility.Visible : Visibility.Hidden;

        _bump.Step(dt);
        NumberScale.ScaleX = NumberScale.ScaleY = _bump.Value;
        SkipRing.Progress = skipping;
        Skip.Visibility = done || phase == BreakPhase.Over ? Visibility.Hidden : Visibility.Visible;
    }

    private void Action_Click(object sender, RoutedEventArgs e)
    {
        if (_session.OffersCountdown) CountdownWanted?.Invoke();
        else CameraSettingsWanted?.Invoke();
    }

    private static void Set(UIElement element, bool visible) => element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>The other screens only show the count.</summary>
internal sealed class CountView : Viewbox
{
    private readonly TextBlock _number;

    public CountView()
    {
        _number = new TextBlock
        {
            FontSize = 400,
            FontWeight = FontWeights.SemiBold,
            FontFamily = (FontFamily)Application.Current.FindResource("Display"),
            Foreground = (Brush)Application.Current.FindResource("Fg"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        System.Windows.Documents.Typography.SetNumeralAlignment(_number, FontNumeralAlignment.Tabular);
        var stage = new Grid { Width = 1600, Height = 900 };
        stage.Children.Add(_number);
        Child = stage;
    }

    public void Refresh(BreakSession session)
    {
        int number = session.Phase == BreakPhase.Countdown ? (int)Math.Ceiling(session.CountdownLeft) : session.Count;
        _number.Text = number.ToString(CultureInfo.InvariantCulture);
        _number.Opacity = session.Phase is BreakPhase.Starting or BreakPhase.Framing ? 0.3 : 1;
        _number.Foreground = (Brush)Application.Current.FindResource(session.Phase == BreakPhase.Done ? "Good" : "Fg");
    }
}
