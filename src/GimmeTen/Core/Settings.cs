namespace GimmeTen;

public sealed class Settings
{
    public static readonly int[] IntervalChoices = [25, 45, 60, 90];
    public static readonly int[] SquatChoices = [5, 10, 15, 20];

    public int IntervalMinutes { get; set; } = 45;
    public int Squats { get; set; } = 10;
    /// <summary>One "In 5 minutes" per break.</summary>
    public bool AllowPostpone { get; set; } = true;
    /// <summary>No break during calls and over films, games and presentations.</summary>
    public bool WaitWhileBusy { get; set; } = true;
    /// <summary>
    /// But never for these, in the words of the menu: "OBS Studio is using the microphone". Some programs do that all day.
    /// </summary>
    public List<string> NeverWaitWhen { get; set; } = [];
    public bool Sound { get; set; } = true;
    /// <summary>False: only the number, without the camera picture.</summary>
    public bool ShowCamera { get; set; } = true;
    /// <summary>Name of one of the <see cref="Scenes"/>.</summary>
    public string Scene { get; set; } = Scenes.Blind.Name;
    /// <summary>Name of one of the <see cref="Themes"/>. It stays while a scene with its own colours is in use.</summary>
    public string Theme { get; set; } = Themes.Shutter.Name;
    /// <summary>Id of the chosen camera; empty = pick one.</summary>
    public string Camera { get; set; } = "";
    /// <summary>The camera that saw the last finished break. It is tried first when none is chosen.</summary>
    public string LastGoodCamera { get; set; } = "";
    /// <summary>
    /// Keeps where the head was during the last breaks, as numbers. To find out why a squat wasn't counted. Only in this file.
    /// </summary>
    public bool RecordBreaks { get; set; }
    public DateTimeOffset? PausedUntil { get; set; }
    /// <summary>The welcome window was shown.</summary>
    public bool Welcomed { get; set; }

    /// <summary>The file may be edited by hand: other values than the ones offered are fine, senseless ones are not.</summary>
    internal Settings Normalize()
    {
        IntervalMinutes = Math.Clamp(IntervalMinutes, 1, 480);
        Squats = Math.Clamp(Squats, 1, 50);
        NeverWaitWhen = [.. (NeverWaitWhen ?? []).Where(w => !string.IsNullOrWhiteSpace(w)).Distinct()];
        Scene ??= Scenes.Blind.Name;
        Theme ??= Themes.Shutter.Name;
        Camera ??= "";
        LastGoodCamera ??= "";
        return this;
    }
}

/// <summary>The settings in use and the file they live in.</summary>
public sealed class SettingsStore
{
    private readonly string _path;
    private readonly Action<string>? _log;

    public SettingsStore(string path, Action<string>? log = null)
    {
        (_path, _log) = (path, log);
        var state = JsonFile.Read<Settings>(path, out var saved, log);
        Current = (saved ?? new Settings()).Normalize();
        if (state == FileState.Missing) JsonFile.Write(path, Current, log);
    }

    public Settings Current { get; private set; }

    public event Action<Settings>? Changed;

    /// <summary>Makes one change and saves it, on top of what the file holds now: it may have been edited by hand meanwhile.</summary>
    public void Change(Action<Settings> change)
    {
        var state = JsonFile.Read<Settings>(_path, out var saved, _log);
        if (saved != null) Current = saved.Normalize();
        change(Current);
        Current.Normalize();
        if (state != FileState.Unreadable) JsonFile.Write(_path, Current, _log);
        Changed?.Invoke(Current);
    }
}
