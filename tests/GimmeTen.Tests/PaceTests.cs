namespace GimmeTen.Tests;

public class PaceTests
{
    /// <summary>How many frames per second are looked at when the camera sends so many, none exactly on time.</summary>
    private static double Looked(double framesPerSecond, double seconds = 60)
    {
        var random = new Random(3);
        var pace = new Pace(1 / 15.0);
        int due = 0;
        for (int i = 0; i < framesPerSecond * seconds; i++)
            if (pace.IsDue(i / framesPerSecond + random.NextDouble() * 0.012)) due++;
        return due / seconds;
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(15, 15)] // what a webcam sends in a dark room
    [InlineData(30, 15)]
    [InlineData(60, 15)]
    public void Looks_at_fifteen_frames_or_as_many_as_there_are(double camera, double expected) =>
        Assert.InRange(Looked(camera), expected - 0.6, expected + 0.6);

    [Fact]
    public void Does_not_rush_after_a_gap()
    {
        var pace = new Pace(0.1);
        Assert.True(pace.IsDue(0));
        Assert.True(pace.IsDue(5));
        Assert.False(pace.IsDue(5.02));
        Assert.True(pace.IsDue(5.1));
    }
}
