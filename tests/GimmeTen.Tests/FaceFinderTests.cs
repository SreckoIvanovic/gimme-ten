using GimmeTen.Camera;
using Windows.Media.FaceAnalysis;

namespace GimmeTen.Tests;

/// <summary>For tests that need the face detector of Windows. It takes pictures from anywhere, so no camera is turned on.</summary>
public sealed class DetectorFactAttribute : FactAttribute
{
    public DetectorFactAttribute() { if (!FaceDetector.IsSupported) Skip = "This Windows has no face detector."; }
}

public sealed class DetectorTheoryAttribute : TheoryAttribute
{
    public DetectorTheoryAttribute() { if (!FaceDetector.IsSupported) Skip = "This Windows has no face detector."; }
}

/// <summary>The real face detector and made-up pictures. None of these need a camera.</summary>
public class FaceFinderTests
{
    private const double Fps = 15;

    private static async Task<FaceFinder> CreateAsync() => new(await FaceDetector.CreateAsync());

    [DetectorFact]
    public async Task Someone_who_is_already_far_away_is_found_within_a_second()
    {
        var camera = new FakeRoom(0.8, 4);
        var person = await Portrait.WithFaceAsync(40);
        foreach (var (x, y) in new[] { (200, 150), (1080, 200), (640, 420), (330, 560) })
        {
            var finder = await CreateAsync();
            FaceBox? face = null;
            for (int i = 0; i < Fps && face == null; i++) face = await finder.FindAsync(camera.Picture((person, x, y, 0)), camera.Width, camera.Height, i / Fps);

            Assert.NotNull(face);
            Assert.InRange(face.Value.CenterX, x - 20, x + 20);
            Assert.InRange(face.Value.CenterY, y - 20, y + 20);
        }
    }

    [DetectorTheory]
    [InlineData(320, 240)]
    [InlineData(640, 360)]
    [InlineData(640, 480)]
    [InlineData(848, 480)]
    [InlineData(1280, 800)]
    [InlineData(1280, 960)]
    [InlineData(1920, 1080)]
    [InlineData(2592, 1944)]
    [InlineData(720, 1280)]
    public async Task Every_kind_of_camera_works(int width, int height)
    {
        var camera = new FakeRoom(0.6, 5, width, height);
        double size = Math.Max(48, Math.Max(width, height) * 0.08), edge = 0.8 * size;
        var person = await Portrait.WithFaceAsync(size);
        foreach (var (x, y) in new[] { (width / 2.0, height / 2.0), (edge, 1.2 * size), (width - edge, height - 1.2 * size) })
        {
            var finder = await CreateAsync();
            for (int i = 0; i < 2; i++)
            {
                var face = await finder.FindAsync(camera.Picture((person, x, y, i * 0.15 * person.FaceHeight)), width, height, i / Fps);

                Assert.NotNull(face);
                Assert.InRange(face.Value.CenterX, x - 0.15 * size, x + 0.15 * size);
                Assert.InRange(face.Value.CenterY, y - 0.2 * size, y + 0.2 * size);
            }
        }

        var empty = await CreateAsync();
        for (int i = 0; i < 10; i++) Assert.Null(await empty.FindAsync(camera.Picture(), width, height, i / Fps));
    }

    [DetectorTheory]
    [InlineData(0.8, 4)]
    [InlineData(0.35, 8)]
    [InlineData(0.12, 8)]
    public async Task Nobody_is_seen_in_an_empty_room(double light, double noise)
    {
        var camera = new FakeRoom(light, noise);
        var finder = await CreateAsync();

        for (int i = 0; i < 20; i++) Assert.Null(await finder.FindAsync(camera.Picture(), camera.Width, camera.Height, i / Fps));

        Assert.Equal((20, 0, 0), finder.Looks);
    }

    [DetectorFact]
    public async Task It_says_how_bright_the_picture_is()
    {
        var finder = await CreateAsync();
        foreach (double light in new[] { 0.8, 0.35, 0.05, 0.3 })
        {
            await finder.FindAsync(new FakeRoom(light, 3).Picture(), 1280, 720, 0);

            Assert.InRange(finder.Light, 128 * light - 3, 128 * light + 3);
        }
    }

    // ---- getting the picture ready, without the detector ---------------------------------------------------------

    [Fact]
    public void Every_pixel_has_a_say_in_the_smaller_picture()
    {
        byte[] picture = [10, 20, 30, 40, 1, 2, 30, 40, 5, 5, 7, 7, 0, 0, 0, 0, 5, 5, 7, 7];
        var small = new byte[4];

        FaceFinder.Shrink(picture, 4, 5, 0, 0, 2, small, 2);
        Assert.Equal([8, 35, 3, 4], small); // the last row is left over

        FaceFinder.Shrink(picture, 4, 5, 2, 1, 1, small, 2);
        Assert.Equal([22, 30, 10, 13], small);
    }

    [Fact]
    public void What_does_not_change_from_top_to_bottom_stays_as_it_is()
    {
        byte[] stripes = [.. Enumerable.Range(0, 200).Select(i => (byte)(i % 10 * 20))];
        var sharp = new byte[200];

        FaceFinder.Sharpen(stripes, sharp, 10, 3);

        Assert.Equal(stripes, sharp);
    }

    [Fact]
    public void A_smeared_edge_gets_steeper()
    {
        byte[] edge = [.. Enumerable.Range(0, 20).Select(i => (byte)(100 + 10 * Math.Clamp(i - 7, 0, 6)))]; // 100 to 160 within six pixels
        var sharp = new byte[20];

        FaceFinder.Sharpen(edge, sharp, 1, 3);

        Assert.True(sharp[12] - sharp[8] > edge[12] - edge[8]);
        Assert.Equal((100, 160), (sharp[0], sharp[^1]));
    }
}
