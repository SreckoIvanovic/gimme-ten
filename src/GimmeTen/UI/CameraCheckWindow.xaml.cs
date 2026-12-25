using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GimmeTen.Camera;
using GimmeTen.Services;

namespace GimmeTen.UI;

/// <summary>
/// For trying out a camera, a room and a light: shows what the squat counter sees and records it as numbers. The camera
/// is off until the button is pressed.
/// </summary>
internal partial class CameraCheckWindow : Window
{
    private const double StopAfterLastSquat = 4; // seconds, enough to see whether it counts one too many

    private readonly Func<IHeadSource> _open;
    private readonly string _folder;
    private readonly Sounds _sounds;
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Dictionary<string, TextBlock> _values = [];

    /// <summary>Done when the camera is off after the window was closed.</summary>
    public Task CameraOff { get; private set; } = Task.CompletedTask;

    private IHeadSource? _source;
    private SquatCounter _counter = new();
    private HeadSample _last;
    private BreakHint? _problem;
    private bool _fits;
    private readonly Queue<double> _pictureTimes = new(), _sampleTimes = new();
    private readonly Queue<bool> _found = new();
    private CameraPicture? _picture;

    private List<HeadSample>? _recording;
    private double _recordingStart, _reachedAt;
    private int _target;

    /// <param name="open">Makes a new camera, without starting it.</param>
    /// <param name="folder">Where recordings go.</param>
    public CameraCheckWindow(Func<IHeadSource> open, string folder, Sounds sounds)
    {
        (_open, _folder, _sounds) = (open, folder, sounds);
        InitializeComponent();
        foreach (string name in new[] { "Face width", "Face height", "Drop", "Room below", "Pictures per second", "Faces looked for per second", "Without a face (last 10 s)", "Picture" }) AddNumber(name);
        _refresh.Tick += (_, _) => ShowNumbers();
        Closed += (_, _) => CameraOff = CloseCameraAsync();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.SetDwm(new System.Windows.Interop.WindowInteropHelper(this).Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, 1);
    }

    private void AddNumber(string name)
    {
        int row = Numbers.RowDefinitions.Count;
        Numbers.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) });
        var label = new TextBlock { Text = name, Foreground = (System.Windows.Media.Brush)FindResource("Haze") };
        var value = new TextBlock { Text = "-" };
        System.Windows.Documents.Typography.SetNumeralAlignment(value, FontNumeralAlignment.Tabular);
        Grid.SetRow(label, row);
        Grid.SetRow(value, row);
        Grid.SetColumn(value, 1);
        Numbers.Children.Add(label);
        Numbers.Children.Add(value);
        _values[name] = value;
    }

    // ---- camera --------------------------------------------------------------------------------------------------

    private async void Camera_Click(object sender, RoutedEventArgs e)
    {
        CameraButton.IsEnabled = false;
        try
        {
            if (_source == null) await OpenCameraAsync();
            else await CloseCameraAsync();
        }
        finally { CameraButton.IsEnabled = true; }
    }

    private async Task OpenCameraAsync()
    {
        Placeholder.Text = "Starting the camera...";
        var source = _source = _open();
        source.PictureReady += p =>
        {
            // Pictures that come while the last one still waits for the screen are skipped.
            if (Interlocked.Exchange(ref _picture, p) == null) Dispatcher.BeginInvoke(DispatcherPriority.Render, ShowPicture);
        };
        source.Sampled += s => Dispatcher.BeginInvoke(() => { if (source == _source) Add(s); });
        source.Failed += p => Dispatcher.BeginInvoke(async () => { await CloseCameraAsync(); Placeholder.Text = "The camera stopped: " + p; });
        try
        {
            await source.StartAsync();
            Placeholder.Text = "";
            _counter = new SquatCounter();
            _fits = false;
            CameraButton.Content = "Turn off the camera";
            RecordButton.IsEnabled = true;
            _refresh.Start();
        }
        catch (CameraException ex)
        {
            await CloseCameraAsync();
            Placeholder.Text = $"The camera could not be started: {ex.Problem}\n{ex.Message}";
        }
    }

    private async Task CloseCameraAsync()
    {
        var source = _source;
        _source = null;
        _refresh.Stop();
        if (_recording != null) StopRecording();
        if (source != null) await source.DisposeAsync();
        View.Clear();
        View.Ready = false;
        Placeholder.Text = "The camera is off.";
        CameraButton.Content = "Turn on the camera";
        RecordButton.IsEnabled = false;
    }

    private void ShowPicture()
    {
        if (Interlocked.Exchange(ref _picture, null) is not { } picture || _source == null) return;
        View.Show(picture);
        Remember(_pictureTimes, _clock.Elapsed.TotalSeconds, 2);
        _values["Picture"].Text = $"{picture.Width} x {picture.Height}";
    }

    // ---- numbers -------------------------------------------------------------------------------------------------

    private void Add(HeadSample sample)
    {
        _last = sample;
        int before = _counter.Count;
        _counter.Add(sample.ToFrame());
        if (_counter.Count != before)
        {
            Count.Text = _counter.Count.ToString(CultureInfo.InvariantCulture);
            _sounds.Count(Math.Min(_counter.Count, 10), 10);
        }
        if (sample.Face is { } face) _fits = (_problem = Placement.Problem(_counter, face, sample.FrameHeight, _fits)) == null;
        View.Ready = _fits;
        View.Show(sample, _counter.LineY, _counter.Drop / _counter.DownAt);

        Remember(_sampleTimes, _clock.Elapsed.TotalSeconds, 2);
        _found.Enqueue(sample.Face != null);
        while (_found.Count > 150) _found.Dequeue();

        if (_recording == null) return;
        double now = _clock.Elapsed.TotalSeconds;
        _recording.Add(sample with { Seconds = now - _recordingStart });
        if (_counter.Count < _target || _target == 0) _reachedAt = now;
        else if (now - _reachedAt > StopAfterLastSquat) StopRecording();
    }

    private static void Remember(Queue<double> times, double now, double seconds)
    {
        times.Enqueue(now);
        while (times.Peek() < now - seconds) times.Dequeue();
    }

    private void ShowNumbers()
    {
        double now = _clock.Elapsed.TotalSeconds;
        string Rate(Queue<double> times) => (times.Count(t => t > now - 2) / 2.0).ToString("0", CultureInfo.InvariantCulture);
        _values["Face width"].Text = _last.Face is { } f ? $"{f.Width:0} px" : "-";
        _values["Face height"].Text = _last.Face is { } g ? $"{g.Height:0} px" : "-";
        _values["Drop"].Text = string.Create(CultureInfo.InvariantCulture, $"{_counter.Drop:0.0} of {_counter.DownAt:0.0}");
        _values["Room below"].Text = _counter.RoomBelow(_last.FrameHeight) is { } room ? string.Create(CultureInfo.InvariantCulture, $"{room:0.0} faces") : "-";
        _values["Pictures per second"].Text = Rate(_pictureTimes);
        _values["Faces looked for per second"].Text = Rate(_sampleTimes);
        _values["Without a face (last 10 s)"].Text = _found.Count == 0 ? "-" : $"{100.0 * _found.Count(x => !x) / _found.Count:0} %";
        Phase.Text = _counter.IsLost ? "I can't see a face"
            : _problem is { } problem ? Texts.Hint(problem)
            : _counter.Phase == SquatPhase.Down ? "Down" : "Ready";
    }

    // ---- recording -----------------------------------------------------------------------------------------------

    private void Record_Click(object sender, RoutedEventArgs e)
    {
        if (_recording != null) { StopRecording(); return; }
        _target = int.TryParse(SquatsBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;
        _counter = new SquatCounter();
        Count.Text = "0";
        _recording = [];
        _recordingStart = _reachedAt = _clock.Elapsed.TotalSeconds;
        RecordButton.Content = "Stop";
        Status.Text = _target > 0
            ? $"Recording. Step back, stand still, do {_target} squats and stay in the picture: it stops by itself."
            : "Recording. Move as you like, but don't squat. Press Stop when you are done.";
    }

    private void StopRecording()
    {
        var samples = _recording!;
        _recording = null;
        RecordButton.Content = "Record the numbers";
        _sounds.Done();

        var recording = new HeadRecording(_target, NoteBox.Text.Trim(), samples);
        var seen = samples.Where(s => s.Face != null).Select(s => s.Face!.Value.Width).Order().ToArray();
        string safeNote = string.Concat(recording.Note.Select(c => char.IsLetterOrDigit(c) ? c : '-'));
        string path = Path.Combine(_folder, $"{DateTime.Now:yyyy-MM-dd_HHmmss}_squats-{_target}_{safeNote}.csv");
        string result = $"Counted {_counter.Count} of {_target}. "
            + $"No face in {(samples.Count == 0 ? 0 : 100.0 * (samples.Count - seen.Length) / samples.Count):0} % of {samples.Count} frames"
            + (seen.Length == 0 ? "." : $", face {seen[0]:0} to {seen[^1]:0} px wide.");
        try
        {
            Directory.CreateDirectory(_folder);
            using (var file = File.CreateText(path)) recording.Save(file);
            Status.Text = $"{result}\nSaved to {path}";
        }
        catch (Exception ex) { Status.Text = $"{result}\nCould not be saved: {ex.Message}"; }
        Log.Write($"Camera check: {recording.Note}: {result}");
    }
}
