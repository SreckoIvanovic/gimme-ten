using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using GimmeTen.Services;

namespace GimmeTen.UI;

/// <summary>
/// Covers one screen. With a blind on it, it comes down like one and goes up again: the whole window moves, which costs next to
/// nothing even on big screens. Other scenes come and go by themselves, in a window that can be seen through. Where Windows
/// animations are turned off, all of them are simply there.
/// </summary>
internal sealed class CoverWindow : Window
{
    private readonly Int32Rect _screen;    // physical pixels
    private readonly FrameworkElement _view;
    private readonly IScene _scene;
    private readonly bool _moves;
    private readonly Slide? _slide;        // without it, the window stays where it is
    private IntPtr _hwnd;
    private bool _leaving, _mayClose;

    /// <param name="scene">Somewhere in the view, or all of it.</param>
    /// <param name="moves">False: appears in place instead of coming in.</param>
    public CoverWindow(Int32Rect screen, FrameworkElement view, IScene scene, bool moves)
    {
        (_screen, _view, _scene, _moves) = (screen, view, scene, moves);
        if (moves && !scene.MovesItself) _slide = new Slide(screen.Height);

        Title = "Gimme Ten";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = false;
        ShowActivated = false; // taking the keyboard is done with more force, see BreakController
        Topmost = true;
        Background = SeenThrough ? Brushes.Transparent : Look.Named("Room");
        if (!moves) view.Opacity = 0;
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

    private bool SeenThrough => _moves && _slide == null;

    /// <summary>It has left the screen and is closed.</summary>
    public bool Gone { get; private set; }

    public void Come()
    {
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        NativeMethods.AddExStyle(_hwnd, NativeMethods.WS_EX_TOOLWINDOW); // not in Alt+Tab
        NativeMethods.SetDwm(_hwnd, NativeMethods.DWMWA_TRANSITIONS_FORCEDISABLED, 1);
        NativeMethods.SetDwm(_hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, NativeMethods.DWMWCP_DONOTROUND);
        if (SeenThrough)
        {
            // Much faster than AllowsTransparency. If a computer can't do it, there is black instead for half a second.
            HwndSource.FromHwnd(_hwnd)!.CompositionTarget!.BackgroundColor = Colors.Transparent;
            NativeMethods.LetThrough(_hwnd);
        }
        Place();
        Show();
        Place();
    }

    public void Leave()
    {
        if (_leaving) return;
        _leaving = true;
        _slide?.GoUp();
        _scene.Leave();
    }

    /// <summary>One frame of the movement.</summary>
    /// <param name="stay">Keep the window, and with it the keyboard, even when it is out of sight already.</param>
    public void Step(double dt, bool stay = false)
    {
        if (Gone) return;
        bool gone;
        if (!_moves)
        {
            _view.Opacity = Math.Clamp(_view.Opacity + (_leaving ? -dt : dt) / 0.2, 0, 1);
            gone = _view.Opacity <= 0;
        }
        else if (_slide != null)
        {
            double before = _slide.Y;
            _slide.Step(dt);
            if (_slide.Y != before) Place();
            if (_slide.IsDown) _scene.Land();
            gone = _slide.IsUp;
        }
        else gone = _scene.IsGone;
        if (_leaving && gone && !stay) CloseNow();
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
        int y = (int)Math.Round(_slide?.Y ?? 0);
        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, _screen.X, _screen.Y + y, _screen.Width, _screen.Height, NativeMethods.SWP_NOACTIVATE);
    }
}
