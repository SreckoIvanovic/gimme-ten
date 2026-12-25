using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>
/// The last four weeks as a small blind. Light comes through it for every squat that was done, one column for each day. Days
/// that are still to come can hardly be seen.
/// </summary>
internal sealed class WeekView : Drawn
{
    private Weeks? _weeks;
    private int _day = None;
    private int _column = 1, _row = 1, _between; // pixels from one slot to the next, and between two weeks
    private const int None = -1;

    public WeekView()
    {
        Focusable = true;
        FocusVisualStyle = (Style)FindResource("FocusRow");
    }

    /// <summary>Another day is pointed at, with the mouse or with the arrow keys.</summary>
    public event Action? DayChanged;

    public Weeks? Weeks
    {
        get => _weeks;
        set
        {
            _weeks = value;
            if (value != null) Say("Squats per day. " + string.Join(". ", Enumerable.Range(0, Weeks.Count).Reverse().Select(w => $"{value.Name(w)}: {value.Squats(w)}")));
            InvalidateVisual();
        }
    }

    /// <summary>What happened on the day that is pointed at, or null.</summary>
    public string? About => _day == None ? null : _weeks?.About(_day);

    protected override void Fit(int width, int height)
    {
        _between = Math.Max(2, width / 40);
        _column = Math.Max(2, (width / Weeks.Count - _between) / 7);
        _row = Math.Max(2, height / Weeks.Rows);
        InvalidateVisual();
    }

    /// <summary>In units of WPF, but exactly on pixels.</summary>
    /// <param name="row">Counted from below.</param>
    internal Rect Place(int day, int row)
    {
        double p = PixelsPerUnit;
        int seam = Math.Max(1, _row / 3);
        return new Rect(Left(day) / p, ((Weeks.Rows - 1 - row) * _row + seam) / p, (_column - Gap) / p, (_row - seam) / p);
    }

    /// <summary>Between two days.</summary>
    private int Gap => Math.Max(1, _column / 4);

    private int Left(int day) => (int)Math.Round(day / 7 * ActualWidth * PixelsPerUnit / Weeks.Count) + day % 7 * _column;

    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // so that the mouse can also point between two slots
        if (_weeks is not { } weeks) return;
        var (empty, light) = (Look.Named("Empty"), Look.Named("Light"));
        // A contrast theme has four colours and nothing in between. An empty slot can only be an outline there, as in SlotRow, but so
        // many of them would outshine the light. One for each day has to do.
        bool contrast = Look.Contrast != null;
        var line = contrast ? Look.Named("Outline") : null;
        if (_day != None)
        {
            d.PushOpacity(0.14); // as on a button
            d.DrawRectangle(Look.Named("Chalk"), null, new Rect((Left(_day) - Gap / 2) / PixelsPerUnit, 0, _column / PixelsPerUnit, RenderSize.Height));
            d.Pop();
        }
        for (int day = 0; day < Weeks.Days; day++)
        {
            bool ahead = weeks.IsAhead(day);
            if (ahead && contrast) continue;
            if (ahead) d.PushOpacity(0.35);
            for (int row = 0; row < Weeks.Rows; row++)
            {
                double bright = Math.Clamp(weeks.Lights(day) - row, 0, 1);
                if (contrast) bright = Math.Ceiling(bright);
                var slot = Place(day, row);
                if (bright < 1 && !(contrast && row > 0)) Slot.Draw(d, slot, empty, line, 1);
                if (bright <= 0) continue;
                d.PushOpacity(bright);
                Slot.Draw(d, slot, light);
                d.Pop();
            }
            if (ahead) d.Pop();
        }
    }

    internal void PointAt(int day)
    {
        if (day != None && _weeks?.IsAhead(day) != false) day = None;
        if (day == _day) return;
        _day = day;
        InvalidateVisual();
        DayChanged?.Invoke();
    }

    /// <summary>The day at this place, or the closest one of its week.</summary>
    internal int DayAt(double x)
    {
        int week = Math.Clamp((int)(x / ActualWidth * Weeks.Count), 0, Weeks.Count - 1);
        return 7 * week + Math.Clamp((int)((x * PixelsPerUnit - Left(7 * week)) / _column), 0, 6);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        PointAt(DayAt(e.GetPosition(this).X));
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        PointAt(None);
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (_weeks != null) PointAt(_weeks.Today);
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        PointAt(None);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_weeks is not { } weeks) return;
        int from = _day == None ? weeks.Today : _day;
        int? to = e.Key switch
        {
            Key.Left => from - 1,
            Key.Right => from + 1,
            Key.Up => from - 7,
            Key.Down => from + 7,
            Key.Home => 0,
            Key.End => weeks.Today,
            _ => null,
        };
        if (to is not { } day) return;
        e.Handled = true; // even at the end, or the keyboard would leave
        if (day < 0 || day >= Weeks.Days || weeks.IsAhead(day)) return;
        PointAt(day);
        Narration.Say(this, About!);
    }
}
