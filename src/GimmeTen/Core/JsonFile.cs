using System.Text.Json;

namespace GimmeTen;

internal enum FileState { Ok, Missing, Invalid, Unreadable }

/// <summary>Small JSON files that people may edit by hand and that must survive a crash or a power cut.</summary>
internal static class JsonFile
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>
    /// An invalid file is left as it is and kept as a copy too, because the next save goes over it: a typo must not cost
    /// people their settings. A file that can't be read right now (locked by a backup, say) is neither copied nor replaced.
    /// </summary>
    public static FileState Read<T>(string path, out T? value, Action<string>? log = null) where T : class
    {
        value = null;
        string name = Path.GetFileName(path);
        try
        {
            value = JsonSerializer.Deserialize<T>(File.ReadAllText(path));
            if (value != null) return FileState.Ok;
            log?.Invoke($"{name} is empty");
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return FileState.Missing; }
        catch (JsonException ex) { log?.Invoke($"{name} is not valid: {ex.Message}"); }
        catch (Exception ex)
        {
            log?.Invoke($"{name} could not be read: {ex.Message}");
            return FileState.Unreadable;
        }

        try { File.Copy(path, InvalidCopyPath(path), overwrite: true); }
        catch (Exception ex) { log?.Invoke($"Could not keep a copy of {name}: {ex.Message}"); }
        return FileState.Invalid;
    }

    /// <summary>Writes a new file next to the old one and then swaps them, so there is never half a file.</summary>
    public static bool Write<T>(string path, T value, Action<string>? log = null)
    {
        string temporary = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(value, Options));
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            log?.Invoke($"{Path.GetFileName(path)} could not be saved: {ex.Message}");
            try { File.Delete(temporary); } catch { }
            return false;
        }
    }

    public static string InvalidCopyPath(string path) => Path.ChangeExtension(path, ".invalid.json");
}
