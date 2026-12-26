namespace GimmeTen.Tests;

/// <summary>Whose face it is, when there is more than one in the picture.</summary>
public class FacePickerTests
{
    private const double Fps = 15;

    private readonly FacePicker _picker = new();

    private static FaceBox Face(double x, double y, double size) => new(x - size / 2, y - size / 2, size, size);

    private FaceBox? At(double seconds, params FaceBox[] faces) => _picker.Pick(faces, seconds, 1280);

    /// <summary>What was picked in every frame of these seconds.</summary>
    private List<FaceBox?> Watch(double from, double to, Func<double, FaceBox[]> faces) =>
        [.. Enumerable.Range(0, (int)((to - from) * Fps)).Select(i => from + i / Fps).Select(t => At(t, faces(t)))];

    private static double Squatting(double t) => 250 + 110 * (1 - Math.Cos(2 * Math.PI * t / 3)); // up to 2.2 face heights down

    [Fact]
    public void Nobody_there() => Assert.Null(At(0));

    [Fact]
    public void At_first_the_closest_person_is_followed() =>
        Assert.Equal(Face(300, 200, 90), At(0, Face(900, 200, 50), Face(300, 200, 90)));

    [Fact]
    public void Whoever_was_followed_still_is_when_someone_comes_closer_for_a_moment()
    {
        var person = Face(600, 200, 80);
        Watch(0, 2, _ => [person]);

        Assert.All(Watch(2, 2.8, _ => [Face(200, 300, 160), person]), f => Assert.Equal(person, f));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Someone_on_the_sofa_is_only_followed_until_the_person_is_back(bool isHardToSee)
    {
        FaceBox atTheDesk = Face(640, 400, 300), sofa = Face(1000, 330, 60), standing = Face(620, 220, 100);
        Watch(0, 1, _ => [atTheDesk, sofa]);
        Assert.Equal(sofa, Watch(1, 3, _ => [sofa])[^1]); // with the back to the camera

        var picked = Watch(3, 6, t => isHardToSee && (int)(t * Fps) % 2 == 0 ? [standing] : [sofa, standing]);

        Assert.All(picked.Skip((int)(1.3 * Fps)), f => Assert.Equal(standing, f));
    }

    [Fact]
    public void Someone_who_walks_by_during_the_squats_does_not_take_over()
    {
        FaceBox Person(double t) => Face(600, Squatting(t), 100);
        Watch(0, 6, t => [Person(t)]);

        var picked = Watch(6, 10, t => [Face(200 + (t - 6) * 220, 300, 170), Person(t)]);

        Assert.All(picked.Select((f, i) => (f, i)), p => Assert.Equal(Person(6 + p.i / Fps), p.f));
    }

    /// <summary>A portrait on the wall is as large as the person, or larger, and always there. But it does no squats.</summary>
    [Theory]
    [InlineData(1000, 230, 90)]
    [InlineData(1000, 230, 160)]
    [InlineData(560, 110, 95)] // just above the person
    public void A_portrait_on_the_wall_is_only_followed_until_the_person_does_a_squat(double x, double y, double size)
    {
        var portrait = Face(x, y, size);
        Watch(0, 1, _ => [Face(640, 400, 300), portrait]);
        Watch(1, 3, _ => [portrait]); // the person steps back, with the back to the camera
        Watch(3, 5, _ => [portrait, Face(600, 250, 100)]);

        FaceBox Person(double t) => Face(600, Squatting(t - 5), 100);
        var picked = Watch(5, 20, t => [portrait, Person(t)]);

        Assert.All(picked.Select((f, i) => (f, i)).Skip((int)(3 * Fps)), p => Assert.Equal(Person(5 + p.i / Fps), p.f));

        // Not even a long rest changes that.
        Assert.All(Watch(20, 32, _ => [portrait, Face(600, 250, 100)]), f => Assert.Equal(Face(600, 250, 100), f));
    }

    [Theory]
    [InlineData(60)]  // a face height lower than the person, and just as large
    [InlineData(-60)]
    [InlineData(0)]
    public void With_a_portrait_on_the_wall_only_the_first_squats_are_lost(double lower)
    {
        var counter = new SquatCounter();
        var squats = Person.Squats(seconds: 2.5, start: 5, count: 10, rest: 0.7);
        for (double t = 0; t < 40; t += 1 / Fps)
        {
            FaceBox portrait = Face(1000, 250 + lower, 90), person = Face(600, 250 + 90 * squats(t), 90);
            var face = t < 1 ? At(t, Face(640, 400, 300), portrait) : t < 3 ? At(t, portrait) : At(t, portrait, person);
            counter.Add(new HeadSample(t, face, 1280, 720, Who: _picker.Who).ToFrame());
        }

        Assert.InRange(counter.Count, 9, 10);
    }

    [Fact]
    public void Someone_who_gets_up_from_the_sofa_while_the_person_rests_does_not_take_over()
    {
        FaceBox person = Face(600, 250, 100);
        Watch(0, 9, t => [Face(600, Squatting(t), 100), Face(1000, 420, 60)]);
        Watch(9, 16, _ => [person, Face(1000, 420, 60)]);

        Assert.All(Watch(16, 20, t => [person, Face(1000, 420 - 200 * Math.Min(1, t - 16), 60)]), f => Assert.Equal(person, f));
    }

    [Fact]
    public void While_the_head_is_smeared_nobody_else_is_taken_for_it()
    {
        var sofa = Face(1000, 330, 60);
        bool IsSmeared(double t) => Math.Abs(Squatting(t + 0.01) - Squatting(t)) / 0.01 > 150;
        Watch(0, 3, t => [Face(600, Squatting(t), 100), sofa]);

        var picked = Watch(3, 12, t => IsSmeared(t) ? [sofa] : [Face(600, Squatting(t), 100), sofa]);

        Assert.Contains(null, picked);
        Assert.DoesNotContain(sofa, picked);
    }

    [Fact]
    public void After_a_while_without_the_face_somebody_else_can_be_the_one()
    {
        At(0, Face(600, 200, 80));

        Assert.Null(At(0.5, Face(200, 300, 160)));
        Assert.Equal(Face(200, 300, 160), At(5, Face(200, 300, 160)));
    }

    [Fact]
    public void It_knows_where_the_face_was_until_it_has_been_gone_for_too_long()
    {
        At(1, Face(600, 200, 80));

        Assert.Equal(Face(600, 200, 80), _picker.Followed(1.9));
        Assert.Null(_picker.Followed(2.1));
    }
}
