using static GimmeTen.Tests.Person;

namespace GimmeTen.Tests;

public class SquatCounterTests
{
    private static SquatCounter Watch(IEnumerable<HeadFrame> frames)
    {
        var counter = new SquatCounter();
        foreach (var f in frames) counter.Add(f);
        return counter;
    }

    // ---- squats --------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(83)]
    [InlineData(59)]
    [InlineData(42)]
    public void Ten_squats_are_ten_at_any_distance(double face) =>
        Assert.Equal(10, Watch(new Person { Face = face }.Moves(32, Squats(count: 10))).Count);

    [Fact]
    public void Twenty_quick_squats() =>
        Assert.Equal(20, Watch(new Person().Moves(32, Squats(seconds: 1.5, count: 20))).Count);

    [Fact]
    public void Frames_without_a_face_are_skipped() =>
        Assert.Equal(10, Watch(new Person { Missed = 0.2 }.Moves(32, Squats(count: 10))).Count);

    /// <summary>Measured with a real person: the face looks almost half as big again at the bottom.</summary>
    [Fact]
    public void Leaning_forward_in_a_squat_still_counts() =>
        Assert.Equal(10, Watch(new Person { FramesPerSecond = 8, Missed = 0.1 }.Moves(27, Squats(2.7, 1.5, count: 10, rest: 1), t => 1 + Squats(0.5, 1.5, count: 10, rest: 1)(t))).Count);

    [Fact]
    public void Slowly_sinking_while_squatting() =>
        Assert.Equal(10, Watch(new Person().Moves(32, t => Squats(count: 10)(t) + 0.8 * t / 31)).Count);

    [Fact]
    public void Straightening_up_with_few_frames_and_shallow_squats() =>
        Assert.Equal(10, Watch(new Person { FramesPerSecond = 12, Missed = 0.2 }.Moves(25, t => Squats(1.85, 2.2, count: 10)(t) - 0.6 * t / 24)).Count);

    [Fact]
    public void Slowly_coming_closer_while_squatting() =>
        Assert.Equal(10, Watch(new Person { Face = 70 }.Moves(32, Squats(count: 10), t => 1 + 0.3 * t / 31)).Count);

    /// <summary>Close to the camera, the chin is below the picture at the bottom. The box around the face is less high then, but as wide as before.</summary>
    [Fact]
    public void A_chin_below_the_picture_does_not_look_like_stepping_back()
    {
        var squats = Squats(count: 10);
        var frames = new Person().Moves(32, squats).Select(f => squats(f.Seconds) > 1.5 ? f with { FaceHeight = 0.7 * f.FaceHeight, FaceWidth = f.FaceHeight } : f);

        Assert.Equal(10, Watch(frames).Count);
    }

    [Fact]
    public void After_somebody_has_tilted_the_screen_the_squats_still_count() =>
        Assert.Equal(10, Watch(new Person().Moves(36, t => Ease((t - 2) / 0.5) + Squats(start: 5, count: 10)(t))).Count);

    [Fact]
    public void Sits_close_then_gets_up_steps_back_and_does_ten()
    {
        var moves = new Person().Moves(38,
            t => 1.6 * (1 - Ease((t - 3) / 2)) + Squats(start: 6.5, count: 10)(t),
            t => 2 - Ease((t - 3) / 2));

        Assert.Equal(10, Watch(moves).Count);
    }

    [Fact]
    public void A_thousand_different_people_do_ten()
    {
        var random = new Random(7);
        var wrong = new List<string>();
        for (int i = 0; i < 1000; i++)
        {
            double depth = 1.8 + random.NextDouble() * 0.9, seconds = 1.5 + random.NextDouble() * 2.5, rest = random.NextDouble() * 1.5;
            double drift = (random.NextDouble() - 0.5) * 1.2, end = 2.5 + 10 * (seconds + rest);
            var person = new Person(i)
            {
                Face = 40 + random.NextDouble() * 120,
                FramesPerSecond = 12 + random.NextDouble() * 18,
                Missed = random.NextDouble() * 0.2,
            };
            var squats = Squats(depth, seconds, 1.5, 10, rest);

            int count = Watch(person.Moves(end, t => squats(t) + drift * t / end)).Count;
            if (count != 10) wrong.Add($"person {i}: {count} (depth {depth:0.00}, {seconds:0.0} s each, {person.FramesPerSecond:0} fps)");
        }
        Assert.Empty(wrong);
    }

    // ---- not squats ----------------------------------------------------------------------------------------------

    [Fact]
    public void Half_squats_do_not_count() =>
        Assert.Equal(0, Watch(new Person().Moves(31, Squats(depth: 1.0))).Count);

    [Fact]
    public void Leaning_towards_the_screen_does_not_count() =>
        Assert.Equal(0, Watch(new Person().Moves(31, Squats(depth: 1.6), t => 1 + Squats(depth: 0.8)(t))).Count);

    /// <summary>Stands well, comes closer until the head touches the top edge, bends down to tilt the screen.</summary>
    [Fact]
    public void Bending_to_tilt_the_screen_before_the_head_fits_does_not_count() =>
        Assert.Equal(0, Watch(new Person { StandingAt = 150 }.Moves(7, t => -0.95 * Ease(t - 1.5) + Squats(1.9, 1.5, 4, 1)(t), t => 1 + Squats(0.35, 1.5, 4, 1)(t))).Count);

    [Fact]
    public void A_head_that_gets_to_the_top_edge_during_the_squats_still_counts() =>
        Assert.Equal(10, Watch(new Person { StandingAt = 130 }.Moves(32, t => Squats(count: 10)(t) - 0.8 * Ease((t - 5) / 10))).Count);

    [Fact]
    public void Sitting_down_and_staying_there_does_not_count()
    {
        var counter = Watch(new Person().Moves(12, t => Math.Clamp((t - 2) * 2, 0, 2.2)));

        Assert.Equal(0, counter.Count);
        Assert.Equal(SquatPhase.Down, counter.Phase);
    }

    [Fact]
    public void Nodding_bending_and_walking_do_not_count()
    {
        var random = new Random(11);
        int counted = 0;
        for (int i = 0; i < 1000; i++)
        {
            double nod = random.NextDouble(), nodSeconds = 0.6 + random.NextDouble() * 3;
            double walk = random.NextDouble() * 0.6, walkSeconds = 2 + random.NextDouble() * 4;
            var person = new Person(i) { Face = 40 + random.NextDouble() * 120 };

            counted += Watch(person.Moves(30, Squats(nod, nodSeconds), t => 1 + Squats(walk, walkSeconds)(t))).Count;
        }
        Assert.Equal(0, counted);
    }

    // ---- what the person is told ---------------------------------------------------------------------------------

    [Fact]
    public void Counts_on_the_way_up()
    {
        var counter = new SquatCounter();
        var countedAt = new List<double>();
        double now = 0;
        counter.Counted += () => countedAt.Add(now);

        foreach (var f in new Person().Moves(5, Squats(count: 1)))
        {
            now = f.Seconds;
            counter.Add(f);
        }

        // The squat runs from 1 s to 4 s, its lowest point is at 2.5 s.
        Assert.InRange(Assert.Single(countedAt), 2.6, 4.2);
    }

    [Fact]
    public void Says_when_the_face_is_gone()
    {
        var counter = Watch(new Person().Moves(2, _ => 0));
        Assert.False(counter.IsLost);

        for (double t = 2; t < 3; t += 0.1) counter.Add(new HeadFrame(t, null));
        Assert.False(counter.IsLost);

        for (double t = 3; t < 4; t += 0.1) counter.Add(new HeadFrame(t, null));
        Assert.True(counter.IsLost);

        counter.Add(new HeadFrame(4, 200, 100));
        Assert.False(counter.IsLost);
    }

    [Fact]
    public void Looking_away_for_a_moment_is_no_squat_that_left_the_picture()
    {
        var counter = Watch(new Person { Face = 100, StandingAt = 200 }.Moves(6, _ => 0).Where(f => f.Seconds is < 3 or > 4.5));

        Assert.Equal(SquatPhase.Standing, counter.Phase);
        Assert.Equal(0, counter.Missed);
    }

    [Fact]
    public void Knows_how_much_of_the_picture_is_left_below()
    {
        var counter = Watch(new Person { Face = 100, StandingAt = 200 }.Moves(2, _ => 0));

        Assert.Equal(SquatPhase.Standing, counter.Phase);
        Assert.Equal(5.2, counter.RoomBelow(720)!.Value, tolerance: 0.2);
        Assert.Null(new SquatCounter().RoomBelow(720));
    }

    [Fact]
    public void Nothing_is_measured_before_the_person_stands_still()
    {
        var counter = Watch(new Person().Moves(5, t => 3 * Math.Sin(t * 4)));

        Assert.Equal(SquatPhase.Calibrating, counter.Phase);
        Assert.Equal(0, counter.Count);
    }
}
