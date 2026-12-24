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
    private bool _leaving;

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
        if (!SystemParameters.ClientAreaAnimation) Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.AddExStyle(hwnd, NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
        Place(hwnd);
        CompositionTarget.Rendering += OnFrame;
        Closed += (_, _) => CompositionTarget.Rendering -= OnFrame;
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
        if (_x.Settled && !_leaving) return;
        _x.Step(dt);
        Slide.X = _x.Value;
        if (_leaving && _x.Value > 378) Close();
    }
}
