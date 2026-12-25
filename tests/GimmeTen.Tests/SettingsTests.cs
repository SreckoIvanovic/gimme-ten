namespace GimmeTen.Tests;

public sealed class SettingsTests : TempFolder
{
    private string FilePath => Path.Combine(Folder, "settings.json");
    private void Write(string json) => Write("settings.json", json);
    private Settings Load() => new SettingsStore(FilePath).Current;

    [Fact]
    public void First_start_uses_defaults_and_creates_the_file()
    {
        var s = Load();

        Assert.Equal(45, s.IntervalMinutes);
        Assert.Equal(10, s.Squats);
        Assert.True(s.AllowPostpone);
        Assert.True(s.WaitWhileBusy);
        Assert.False(s.Welcomed);
        Assert.True(File.Exists(FilePath));
    }

    [Fact]
    public void A_change_is_saved_and_announced()
    {
        var store = new SettingsStore(FilePath);
        int told = 0;
        store.Changed += s => told = s.Squats;

        store.Change(s => s.Squats = 15);

        Assert.Equal(15, told);
        Assert.Equal(15, Load().Squats);
        Assert.Equal(["settings.json"], Directory.GetFiles(Folder).Select(Path.GetFileName));
    }

    [Fact]
    public void Missing_values_keep_their_defaults_and_unknown_ones_are_ignored()
    {
        Write("""{ "Squats": 5, "FromANewerVersion": 1 }""");

        Assert.Equal(5, Load().Squats);
        Assert.Equal(45, Load().IntervalMinutes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{ "Squats": 5 """)]
    [InlineData("""{ "Squats": "five" }""")]
    public void An_unreadable_file_falls_back_to_defaults_and_stays(string content)
    {
        Write(content);

        Assert.Equal(10, Load().Squats);
        Assert.Equal(content, File.ReadAllText(FilePath));
    }

    [Fact]
    public void A_typo_survives_the_next_change_as_a_copy()
    {
        const string typo = """{ "Squats": 5, "Camera": "x }""";
        Write(typo);
        var log = new List<string>();
        var store = new SettingsStore(FilePath, log.Add);

        store.Change(s => s.Sound = false);

        Assert.Equal(typo, File.ReadAllText(JsonFile.InvalidCopyPath(FilePath)));
        Assert.False(Load().Sound);
        Assert.NotEmpty(log);
    }

    [Fact]
    public void A_change_keeps_edits_made_by_hand_while_running()
    {
        var store = new SettingsStore(FilePath);
        Write("""{ "IntervalMinutes": 30 }""");

        store.Change(s => s.Sound = false);

        foreach (var s in new[] { store.Current, Load() })
        {
            Assert.Equal(30, s.IntervalMinutes);
            Assert.False(s.Sound);
        }
    }

    [Fact]
    public void A_locked_file_is_left_alone_but_the_change_works()
    {
        const string json = """{ "Squats": 5 }""";
        Write(json);
        var store = new SettingsStore(FilePath);

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            store.Change(s => s.Sound = false);

        Assert.False(store.Current.Sound);
        Assert.Equal(5, store.Current.Squats);
        Assert.Equal(json, File.ReadAllText(FilePath));
        Assert.False(File.Exists(JsonFile.InvalidCopyPath(FilePath)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-45, 1)]
    [InlineData(33, 33)]
    [InlineData(100000, 480)]
    public void Senseless_intervals_are_corrected(int written, int used)
    {
        Write($$"""{ "IntervalMinutes": {{written}}, "Camera": null }""");

        Assert.Equal(used, Load().IntervalMinutes);
        Assert.Equal("", Load().Camera);
    }

    /// <summary>Who tries an older version gets the usual scene and theme there, and the chosen ones again when they come back.</summary>
    [Theory]
    [InlineData("\"Neon\"", "Neon", "Neon")]
    [InlineData("\"From a newer version\"", "From a newer version", "From a newer version")]
    [InlineData("null", "Blind", "Shutter")]
    public void The_names_of_the_scene_and_the_theme_stay_as_they_are(string written, string scene, string theme)
    {
        Write($$"""{ "Scene": {{written}}, "Theme": {{written}} }""");

        new SettingsStore(FilePath).Change(s => s.Sound = false);

        Assert.Equal((scene, theme), (Load().Scene, Load().Theme));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("[null, \"\", \"  \"]")]
    [InlineData("[\"OBS Studio is using the microphone\", \"OBS Studio is using the microphone\"]", "OBS Studio is using the microphone")]
    public void What_breaks_never_wait_for_is_a_clean_list(string written, params string[] used)
    {
        Write($$"""{ "NeverWaitWhen": {{written}} }""");

        Assert.Equal(used, Load().NeverWaitWhen);
    }

    [Fact]
    public void A_pause_survives_a_restart()
    {
        var until = new DateTimeOffset(2026, 12, 25, 5, 0, 0, TimeSpan.FromHours(1));

        new SettingsStore(FilePath).Change(s => s.PausedUntil = until);

        Assert.Equal(until, Load().PausedUntil);
    }
}
