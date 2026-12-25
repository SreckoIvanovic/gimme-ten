namespace GimmeTen;

/// <summary>What people choose in the settings, where all of it is called a theme: a blind in one of its themes, or another scene.</summary>
/// <param name="Theme">Null when the scene has colours of its own.</param>
public sealed record Choice(Scene Scene, Theme? Theme = null)
{
    public static IReadOnlyList<Choice> All { get; } =
        [.. Themes.All.Select(t => new Choice(Scenes.Blind, t)), .. Scenes.All.Where(s => s.Theme != null).Select(s => new Choice(s))];

    public string Name => Theme?.Name ?? Scene.Name;
    public string About => Theme?.About ?? Scene.About;

    public static Choice In(Settings settings)
    {
        var (scene, theme) = (Scenes.Named(settings.Scene), Themes.Named(settings.Theme));
        return All.First(c => c.Scene == scene && (c.Theme == null || c.Theme == theme));
    }

    public void PutIn(Settings settings)
    {
        settings.Scene = Scene.Name;
        if (Theme != null) settings.Theme = Theme.Name;
    }
}
