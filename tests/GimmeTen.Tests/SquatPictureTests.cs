using GimmeTen.Camera;
using Windows.Media.FaceAnalysis;

namespace GimmeTen.Tests;

/// <summary>
/// The real face detector and made-up pictures: a portrait that squats in front of a wall, in the light of day, of an evening and
/// nearly in the dark.
/// </summary>
public class SquatPictureTests
{
    private const double Fps = 15, Start = 1.5, Period = 3;

    /// <summary>How far down the head is, in face heights: down, a short rest at the bottom, up, and a short rest at the top.</summary>
    private static double Drop(double t, int squats)
    {
        double at = t - Start, share = at % Period / 2.2;
        if (at < 0 || at >= squats * Period || share > 1) return 0;
        double way = share < 0.45 ? share / 0.45 : share > 0.6 ? (1 - share) / 0.4 : 1;
        return 2.4 * (1 - Math.Cos(Math.PI * way)) / 2;
    }

    /// <param name="room">Below the head of the standing person, in face heights.</param>
    /// <param name="shutter">For how long the camera collects light for one picture, in seconds.</param>
    private static async Task<(int Counted, int Found, int Looks)> SquatAsync(int squats, double face, double room, double light, double noise, double shutter,
        Portrait? somebodyElse = null)
    {
        var person = await Portrait.WithFaceAsync(face);
        var camera = new FakeRoom(light, noise);
        var finder = new FaceFinder(await FaceDetector.CreateAsync());
        var counter = new SquatCounter();
        for (double t = 0; t < Start + squats * Period + 0.5; t += 1 / Fps)
        {
            double from = Drop(t, squats), to = Drop(t + shutter, squats), height = person.FaceHeight;
            var who = (person, 560.0, camera.Height - room * height + (from + to) / 2 * height, Math.Abs(to - from) * height);
            var picture = somebodyElse == null ? camera.Picture(who) : camera.Picture((somebodyElse, 1000, 330, 0), who);
            counter.Add(new HeadSample(t, await finder.FindAsync(picture, camera.Width, camera.Height, t), camera.Width, camera.Height).ToFrame());
        }
        return (counter.Count, finder.Looks.Found, finder.Looks.All);
    }

    [DetectorFact]
    public async Task Squats_by_day_are_counted()
    {
        var (counted, found, looks) = await SquatAsync(2, face: 100, room: 4, light: 0.8, noise: 4, shutter: 1 / 60.0);

        Assert.Equal((2, looks), (counted, found));
    }

    // With one look at the whole picture, none of these were counted: the head was only seen at the top.
    [DetectorTheory]
    [InlineData(0.35, 1 / 15.0, 2.7)]
    [InlineData(0.18, 1 / 30.0, 2.4)]
    [InlineData(0.18, 1 / 15.0, 2.9)]
    public async Task Squats_in_the_evening_are_counted_even_with_little_room_below_the_head(double light, double shutter, double room)
    {
        var (counted, _, _) = await SquatAsync(2, face: 100, room, light, noise: 8, shutter);

        Assert.Equal(2, counted);
    }

    // The detector alone doesn't see a face of less than about 50 of 1280 pixels.
    [DetectorTheory]
    [InlineData(38, 0.8, 4, 1 / 30.0)]
    [InlineData(45, 0.35, 8, 1 / 20.0)]
    public async Task Squats_are_counted_from_far_away(double face, double light, double noise, double shutter)
    {
        var (counted, _, _) = await SquatAsync(2, face, room: 5, light, noise, shutter);

        Assert.Equal(2, counted);
    }

    /// <summary>While the person steps back, only the portrait has a face. So it is followed, until somebody does a squat.</summary>
    [DetectorFact]
    public async Task A_portrait_on_the_wall_gets_in_the_way_of_the_first_squat_only()
    {
        Portrait person = await Portrait.WithFaceAsync(90), wall = await Portrait.WithFaceAsync(95);
        var camera = new FakeRoom(light: 0.35, noise: 8);
        var finder = new FaceFinder(await FaceDetector.CreateAsync());
        var counter = new SquatCounter();
        for (double t = -1; t < Start + 3 * Period + 0.3; t += 1 / Fps)
        {
            double from = Drop(t, 3), to = Drop(t + 1 / Fps, 3), height = person.FaceHeight;
            var picture = t < 0 ? camera.Picture((wall, 960, 250, 0))
                : camera.Picture((wall, 960, 250, 0), (person, 500.0, 300 + (from + to) / 2 * height, Math.Abs(to - from) * height));
            var face = await finder.FindAsync(picture, camera.Width, camera.Height, t);
            counter.Add(new HeadSample(t, face, camera.Width, camera.Height, Who: finder.Who).ToFrame());
        }

        Assert.Equal((2, 1), (counter.Count, finder.Who));
    }

    [DetectorFact]
    public async Task Someone_on_the_sofa_does_not_get_in_the_way()
    {
        var (counted, _, _) = await SquatAsync(2, face: 100, room: 3.2, light: 0.35, noise: 8, shutter: 1 / 15.0, await Portrait.WithFaceAsync(64));

        Assert.Equal(2, counted);
    }
}
