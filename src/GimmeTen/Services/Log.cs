namespace GimmeTen.Services;

/// <summary>A small diagnostic log. Writes nothing until the app has chosen a folder, so tests never touch a real one.</summary>
public static class Log
{
    private const long MaxBytes = 200_000;
    private static readonly object Gate = new();
    private static string? _path;

    public static void Start(string folder) => _path = Path.Combine(folder, "log.txt");

    public static void Write(string message)
    {
        if (_path == null) return;
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                if (new FileInfo(_path) is { Exists: true, Length: > MaxBytes }) File.Move(_path, _path + ".old", overwrite: true);
                File.AppendAllText(_path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}{Environment.NewLine}");
            }
        }
        catch { } // a full disk must not stop a break
    }
}
