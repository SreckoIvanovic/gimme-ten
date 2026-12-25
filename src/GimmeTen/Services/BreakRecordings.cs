using System.Globalization;

namespace GimmeTen.Services;

/// <summary>
/// What the camera saw during the last breaks, as numbers. Only for who wants that, see <see cref="Settings.RecordBreaks"/>: played
/// back in a test, such a recording shows exactly why a squat wasn't counted.
/// </summary>
internal sealed class BreakRecordings(string folder)
{
    public const int Kept = 20;
    private const string Prefix = "break_";

    public void Save(HeadRecording recording) => Save(recording, DateTime.Now);

    internal void Save(HeadRecording recording, DateTime end)
    {
        string name = string.Create(CultureInfo.InvariantCulture, $"{Prefix}{end:yyyy-MM-dd_HHmmss}_squats-{recording.Squats}.csv");
        try
        {
            Directory.CreateDirectory(folder);
            using (var file = File.CreateText(Path.Combine(folder, name))) recording.Save(file);
            // The oldest ones make room. The names begin with the time, and those of the camera check window begin with something else.
            foreach (string old in Directory.GetFiles(folder, Prefix + "*.csv").OrderDescending().Skip(Kept)) File.Delete(old);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Write("Recording: " + ex.Message); }
    }
}
