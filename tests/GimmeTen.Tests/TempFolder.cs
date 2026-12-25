namespace GimmeTen.Tests;

/// <summary>Every test uses its own temporary folder, never the real files of the person running them.</summary>
public abstract class TempFolder : IDisposable
{
    protected string Folder { get; } = Path.Combine(Path.GetTempPath(), "GimmeTen.Tests", Guid.NewGuid().ToString("N"));

    protected string Write(string name, string content)
    {
        string path = Path.Combine(Folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(Folder)) Directory.Delete(Folder, recursive: true);
        GC.SuppressFinalize(this);
    }
}
