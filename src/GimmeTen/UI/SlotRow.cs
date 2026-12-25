using System.Windows;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>A single row of slots, for everything that fills up or runs out. Light comes through the first few of them.</summary>
internal sealed class SlotRow : FrameworkElement
{
    private double _lit;

    public int Count { get; set; } = 12;

    /// <summary>How many are lit. A half means that one is half as bright.</summary>
    public double Lit
    {
        get => _lit;
        set { if (Math.Abs(value - _lit) > 0.004) { _lit = value; InvalidateVisual(); } }
    }

    protected override void OnRender(DrawingContext d)
    {
        double gap = RenderSize.Width / Count;
        var (empty, light) = (Look.Named("Empty"), Look.Named("Light"));
        var line = Look.Contrast == null ? null : Look.Named("Outline"); // in a contrast theme an empty slot is as dark as everything around it
        for (int i = 0; i < Count; i++)
        {
            var slot = new Rect(i * gap, 0, gap * 0.78, RenderSize.Height);
            double bright = Math.Clamp(_lit - i, 0, 1);
            if (bright < 1) Slot.Draw(d, slot, empty, line, 1);
            if (bright <= 0) continue;
            d.PushOpacity(bright);
            Slot.Draw(d, slot, light);
            d.Pop();
        }
    }
}
