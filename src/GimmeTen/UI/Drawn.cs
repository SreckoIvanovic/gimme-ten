using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>Something that is drawn for the real pixels of the screen, and again whenever its size or the look of the app changes.</summary>
internal abstract class Drawn : FrameworkElement
{
    protected Drawn()
    {
        ClipToBounds = true;
        Loaded += (_, _) => { Look.Updated -= Renew; Look.Updated += Renew; }; // Windows may say twice that it is loaded
        Unloaded += (_, _) => Look.Updated -= Renew;
    }

    /// <summary>Real pixels for one unit of WPF.</summary>
    public double PixelsPerUnit { get; private set; } = 1;

    /// <summary>The size or the look changed, and everything has its place again.</summary>
    public event Action? Fitted;

    protected void OnFitted() => Fitted?.Invoke();

    /// <param name="width">In pixels, like the height.</param>
    protected abstract void Fit(int width, int height);

    protected void Fit()
    {
        PixelsPerUnit = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int width = (int)Math.Round(ActualWidth * PixelsPerUnit), height = (int)Math.Round(ActualHeight * PixelsPerUnit);
        if (width > 0 && height > 0) Fit(width, height);
    }

    /// <summary>The colours changed.</summary>
    protected virtual void Renew() => Fit();

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        Fit();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Fit();
    }

    /// <summary>What it is part of already says what it shows.</summary>
    public bool IsDecoration { get; set; }

    // The numbers in here are drawn and not text, so programs that read the screen aloud need to be told.
    protected override AutomationPeer? OnCreateAutomationPeer() => IsDecoration ? null : new FrameworkElementAutomationPeer(this);

    public void Say(string text)
    {
        if (AutomationProperties.GetName(this) != text) AutomationProperties.SetName(this, text);
    }
}
