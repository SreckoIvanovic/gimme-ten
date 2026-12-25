using System.Diagnostics;
using System.Windows.Media;

namespace GimmeTen.UI;

/// <summary>The blind in a window of the app. The number on it shows how a squat is done.</summary>
internal sealed class SquattingBlind : Blind
{
    private const double Down = 2.6, Rest = 1.4; // seconds

    private readonly LightNumber _number = new() { Light = 1 };
    private readonly Stopwatch _clock = new();
    private double _last, _until;

    public SquattingBlind()
    {
        Plan = (width, height) =>
        {
            int pitch = height / (Slats + Above + Below), floor = Below == 0 ? height : (Slats + Above) * pitch;
            return new BlindGrid(width, height, pitch, (int)Math.Round(pitch * 8 / 7.0), floor);
        };
        Fitted += Draw;
        Unloaded += (_, _) => Stop();
    }

    /// <summary>How many slats the number is high, how many there are above it, and how high the rail is.</summary>
    public int Slats { get; set; } = 15;
    public int Above { get; set; } = 2;
    public int Below { get; set; } = 1;

    public int Number
    {
        get => _number.Number;
        set
        {
            _number.Number = value;
            if (_clock.IsRunning) return;
            _number.Snap();
            Draw();
        }
    }

    /// <summary>From the beginning, unless nothing should move on this computer.</summary>
    public void Squat(double times = double.PositiveInfinity)
    {
        Stop();
        if (!Motion.On) return;
        _until = times * (Down + Rest);
        _clock.Restart();
        CompositionTarget.Rendering += OnFrame;
    }

    private void Stop()
    {
        CompositionTarget.Rendering -= OnFrame;
        _clock.Reset();
        _last = 0;
        _number.Depth = 0;
        _number.Snap();
        Draw();
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds, into = now % (Down + Rest);
        if (now >= _until)
        {
            Stop();
            return;
        }
        _number.Depth = into < Down ? 1.15 * (1 - Math.Cos(2 * Math.PI * into / Down)) / 2 : 0;
        _number.Step(now - _last);
        _last = now;
        Draw();
    }

    private void Draw()
    {
        if (Grid is not { } grid) return;
        Light.Clear();
        _number.Draw(Light, grid, grid.Columns / 2.0, Slats, grid.Columns - 2);
        Shine();
    }
}
