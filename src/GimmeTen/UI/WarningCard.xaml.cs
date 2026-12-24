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
    private readonly int _squats;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Spring _x = new(380) { Target = 0 };
    private double _last;
    private bool _leaving, _moving;

    public WarningCard(int squats, bool canPostpone)
    {
        _squats = squats;
        InitializeComponent();
        if (!canPostpone)
        {
            Later.Visibility = Visibility.Collapsed;
            LaterColumn.Width = new GridLength(0);
        }
        Now.Click += (_, _) => StartWanted?.Invoke();
        Later.Click += (_, _) => PostponeWanted?.Invoke();
        if (!SystemParameters.ClientAreaAnimation) _x.Snap();
        Slide.X = _x.Value;
        Update(BreakScheduler.CardTime);
    }

    public event Action? StartWanted;
    public event Action? PostponeWanted;

    public void Update(TimeSpan left)
    {
        if (_leaving) return;
        Message.Text = Texts.Card(_squats, Math.Max(1, (int)Math.Ceiling(left.TotalSeconds)));
        Time.Progress = left / BreakScheduler.CardTime;
    }

    public void Leave()
    {
        if (_leaving) return;
        _leaving = true;
        _x.Target = 400;
        if (SystemParameters.ClientAreaAnimation) Move(true);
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
        if (_x.Settled && !_leaving) { _x.Snap(); Slide.X = _x.Value; Move(false); return; }
        _x.Step(dt);
        Slide.X = _x.Value;
        if (_leaving && _x.Value > 378) Close();
    }
}
