namespace GimmeTen.Tests;

/// <summary>What covers the screen can be chosen. Whatever it is, it has to say how many squats are done.</summary>
public class SceneTests
{
    [Fact]
    public void Each_is_something_else()
    {
        Assert.Same(Scenes.Blind, Scenes.All[0]); // the usual one comes first
        Assert.Distinct(Scenes.All.Select(s => s.Name.ToLowerInvariant()));
        Assert.Distinct(Scenes.All.Select(s => s.About));
        Assert.Distinct(Scenes.All.Select(s => s.Begins));
        Assert.Distinct(Scenes.All.Select(s => s.Follow));
    }

    [Theory]
    [InlineData("Blind", "Blind")]
    [InlineData("blind", "Blind")]
    [InlineData("", "Blind")]
    [InlineData("From a newer version", "Blind")]
    public void A_name_that_nobody_knows_means_the_usual_one(string name, string expected) => Assert.Equal(expected, Scenes.Named(name).Name);
}
