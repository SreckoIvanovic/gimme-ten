using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using GimmeTen.Services;

namespace GimmeTen.UI;

/// <summary>
/// The announcement in the corner, half a minute before the cover comes down. It never takes the keyboard; the same
/// choices are in the menu next to the clock.
/// </summary>
internal partial class WarningCard : Window
{
    private const double Hidden = -170; // above its own top edge, where it can't be seen

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Spring _y = new(Hidden) { Target = 0, Stiffness = 200, Damping = 27 };
    private double _last;
    private bool _leaving, _moving;

    public WarningCard(int squats, bool canPostpone)
    {
        Look.Update();
        InitializeComponent();
        double scale = Look.Grow(this, All), around = 2 * All.Margin.Left;
        (Width, Height) = (All.Width * scale + around, All.Height * scale + around);
        Message.Text = Texts.Card(squats);
        Time.Count = (int)BreakScheduler.CardTime.TotalSeconds;
        if (!canPostpone)
        {
            Later.Visibility = Visibility.Collapsed;
            LaterColumn.Width = new GridLength(0);
        }
        Now.Click += (_, _) => StartWanted?.Invoke();
        Later.Click += (_, _) => PostponeWanted?.Invoke();
        if (!Motion.On) _y.Snap();
        Slide.Y = _y.Value;
        Update(BreakScheduler.CardTime);
        ContentRendered += (_, _) => Narration.Say(this, Texts.Aloud(Message.Text, When.Text));
    }

    public event Action? StartWanted;
    public event Action? PostponeWanted;

    public void Update(TimeSpan left)
    {
        if (_leaving) return;
        int seconds = Math.Max(1, (int)Math.Ceiling(left.TotalSeconds));
        When.Text = Texts.CardTime(Look.Scene, seconds);
        Time.Lit = seconds;
    }

    public void Leave()
    {
        if (_leaving) return;
        _leaving = true;
        _y.Target = Hidden * 1.1;
        if (Motion.On) Move(true);
        else Close();
    }

    /// <summary>Draws every frame only while the card slides; it lies still for most of its half minute.</summary>
    private void Move(bool on)
    {
        if (_moving == on) return;
        _moving = on;
        _last = _clock.Elapsed.TotalSeconds;
        if (on) CompositionTarget.Rendering += OnFrame;
        else CompositionTarget.Rendering -= OnFrame;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.AddExStyle(hwnd, NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
        Place(hwnd);
        Move(true);
        Closed += (_, _) => Move(false);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(() => Place(new WindowInteropHelper(this).Handle));
    }

    /// <summary>The bottom right corner of the screen the mouse is on, in physical pixels.</summary>
    private void Place(IntPtr hwnd)
    {
        var area = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int width = (int)(Width * scale), height = (int)(Height * scale);
        NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, area.Right - width, area.Bottom - height, width, height, NativeMethods.SWP_NOACTIVATE);
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds, dt = Math.Min(now - _last, 1.0 / 30);
        _last = now;
        if (_y.Settled && !_leaving) { _y.Snap(); Slide.Y = _y.Value; Move(false); return; }
        _y.Step(dt);
        Slide.Y = Math.Min(0, _y.Value);
        if (_leaving && _y.Value < Hidden) Close();
    }
}
