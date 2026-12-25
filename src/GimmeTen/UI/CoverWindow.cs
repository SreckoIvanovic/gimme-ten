using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using GimmeTen.Services;

namespace GimmeTen.UI;

/// <summary>
/// Covers one screen. It comes down like a blind and goes up again; where Windows animations are turned off, it is simply
/// there. The whole window moves, which costs next to nothing even on big screens.
/// </summary>
internal sealed class CoverWindow : Window
{
    private readonly Int32Rect _screen;    // physical pixels
    private readonly FrameworkElement _view;
    private readonly bool _slides;
    private readonly Spring _y;
    private IntPtr _hwnd;
    private bool _leaving, _mayClose;

    /// <param name="slides">False: appears in place instead of coming down.</param>
    public CoverWindow(Int32Rect screen, FrameworkElement view, bool slides)
    {
        (_screen, _view, _slides) = (screen, view, slides);
        _y = new Spring(slides ? -screen.Height : 0) { Target = 0, Stiffness = 95, Damping = 16.5 };

        Title = "Gimme Ten";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = false;
        ShowActivated = false; // taking the keyboard is done with more force, see BreakController
        Topmost = true;
        Background = Look.Named("Room");
        IsDown = !slides;
        if (!slides) view.Opacity = 0;
        Content = view;
        PreviewKeyDown += (_, e) => e.Handled = !TakesKeys;
        Closing += (_, e) => e.Cancel = !_mayClose;
    }

    public IntPtr Handle => _hwnd;

    /// <summary>
    /// At first, keys that get here are still meant for the app underneath, and none of them may press a button. Later ones
    /// may, for those who don't use a mouse.
    /// </summary>
    public bool TakesKeys { get; set; }

    /// <summary>It has reached the bottom of the screen.</summary>
    public bool IsDown { get; private set; }

    /// <summary>It is up again and closed.</summary>
    public bool Gone { get; private set; }

    public void ComeDown()
    {
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        NativeMethods.AddExStyle(_hwnd, NativeMethods.WS_EX_TOOLWINDOW); // not in Alt+Tab
        NativeMethods.SetDwm(_hwnd, NativeMethods.DWMWA_TRANSITIONS_FORCEDISABLED, 1);
        NativeMethods.SetDwm(_hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, NativeMethods.DWMWCP_DONOTROUND);
        Place();
        Show();
        Place();
    }

    public void GoUp()
    {
        if (_leaving) return;
        _leaving = true;
        _y.Target = -_screen.Height * 1.02;
        _y.Stiffness = 120;
        _y.Damping = 24;
    }

    /// <summary>One frame of the movement.</summary>
    /// <param name="stay">Keep the window, and with it the keyboard, even when it is out of sight already.</param>
    public void Step(double dt, bool stay = false)
    {
        if (Gone) return;
        if (!_slides)
        {
            _view.Opacity = Math.Clamp(_view.Opacity + (_leaving ? -dt : dt) / 0.2, 0, 1);
            if (_leaving && !stay && _view.Opacity <= 0) CloseNow();
            return;
        }
        if (_y.Settled && !_leaving) { if (_y.Value != 0) { _y.Snap(); Place(); } return; }
        _y.Step(dt);
        Place();
        if (_leaving && !stay && _y.Value <= -_screen.Height) CloseNow();
    }

    /// <summary>At once, without a movement: the screen is being locked or the app is closing.</summary>
    public void CloseNow()
    {
        if (Gone) return;
        Gone = _mayClose = true;
        Close();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        if (!Gone) Dispatcher.BeginInvoke(Place); // WPF has just resized the window for the new scale
    }

    /// <summary>In physical pixels, so it fits whatever the scale of the screen is.</summary>
    private void Place()
    {
        if (Gone) return;
        // The rail lands on the bottom edge and stays there, however far the spring still swings.
        if (_y.Value >= -0.5) IsDown = true;
        double y = IsDown && !_leaving ? 0 : Math.Min(0, _y.Value);
        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, _screen.X, _screen.Y + (int)Math.Round(y), _screen.Width, _screen.Height, NativeMethods.SWP_NOACTIVATE);
    }
}
