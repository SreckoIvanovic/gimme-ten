namespace GimmeTen.Tests;

/// <summary>Where a head is in the room, in metres: away from the camera, and above the floor.</summary>
internal readonly record struct Spot(double Away, double Up)
{
    public static Spot Between(Spot from, Spot to, double share) => new(from.Away + (to.Away - from.Away) * share, from.Up + (to.Up - from.Up) * share);
}

/// <summary>A camera on a desk: where in the picture a face is that is somewhere in the room, and how large.</summary>
/// <param name="up">Metres above the floor.</param>
/// <param name="tilt">How far it looks up, in degrees.</param>
/// <param name="view">How much it sees from left to right, in degrees.</param>
internal sealed class CameraOnADesk(double up, double tilt, double view)
{
    public const int Width = 1280, Height = 720;
    private const double Across = 0.15, Down = 0.2; // the box around a face, in metres

    public FaceBox See(Spot head)
    {
        double angle = tilt * Math.PI / 180, focus = Width / 2 / Math.Tan(view * Math.PI / 360), above = head.Up - up;
        double forward = head.Away * Math.Cos(angle) + above * Math.Sin(angle), high = above * Math.Cos(angle) - head.Away * Math.Sin(angle);
        return new FaceBox((Width - focus * Across / forward) / 2, Height / 2 - focus * (high + Down / 2) / forward, focus * Across / forward, focus * Down / forward);
    }

    /// <summary>What Windows makes of it: it needs most of a face, and the box ends where the picture does.</summary>
    public FaceBox? Find(Spot head, Random random)
    {
        var face = See(head);
        double size = 0.96 + 0.08 * random.NextDouble(), across = size * face.Width, down = size * face.Height, y = face.CenterY + (random.NextDouble() - 0.5) * 0.06 * down;
        double top = Math.Max(0, y - down / 2), bottom = Math.Min(Height, y + down / 2);
        return bottom - top > 0.7 * down && random.NextDouble() > 0.1 ? new FaceBox((Width - across) / 2, top, across, bottom - top) : null;
    }
}

/// <summary>An invented person in an invented room, and what they do there. The seed makes every run the same.</summary>
internal sealed class Walker
{
    public sealed record Move(double Seconds, Spot To, bool LooksAway = false);

    private readonly double _drop, _lean, _pace, _period;
    public readonly Random Random;
    public readonly CameraOnADesk Camera;
    public readonly Spot Near, Far, Chair;

    public Walker(int seed)
    {
        Random = new Random(seed);
        double camera = In(0.75, 1.25), head = In(1.45, 1.85), near = In(0.8, 1.5);
        Camera = new CameraOnADesk(camera, In(-5, 25), In(55, 80));
        (Near, Far, Chair) = (new(near, head), new(near + In(0.2, 1.2), head), new(0.65, camera + 0.2));
        (_drop, _lean, _pace, _period) = (In(0.4, 0.6), In(0.05, 0.3), In(0.3, 1.2), In(1.8, 3.5));
    }

    public double In(double from, double to) => from + Random.NextDouble() * (to - from);

    public Move[] Stand(Spot at, double from, double to) => [new(In(from, to), at)];
    public Move[] Walk(Spot from, Spot to, bool looksAway = false) => [new(Math.Max(0.3, Math.Abs(to.Away - from.Away) / _pace), to, looksAway)];
    public Move[] Squat(int count, Spot at, double rest) =>
        [.. Enumerable.Range(0, count).SelectMany(_ => new Move[] { new(0.45 * _period, Low(at)), new(0.05 + 0.05 * _period, Low(at)), new(0.5 * _period, at), new(In(0.1, rest), at) })];

    /// <summary>The whole head is in the picture there.</summary>
    public bool Fits(Spot at) => Camera.See(at) is var face && !SquatCounter.IsCutOff(face.CenterY, 1.05 * face.Height) && face.CenterY + 0.55 * face.Height < CameraOnADesk.Height;
    /// <summary>A squat too, and it is deep enough to be one.</summary>
    public bool CanSquat(Spot at) => Fits(at) && Fits(Low(at)) && Camera.See(Low(at)).CenterY - Camera.See(at).CenterY > 1.75 * Camera.See(at).Height;

    private Spot Low(Spot at) => new(at.Away - _lean, at.Up - _drop);
}

/// <summary>
/// Whoever steps back from the camera gets smaller in the picture, and lower too. To a counter that only gets numbers that looks
/// a lot like the way down in a squat.
/// </summary>
public class WalkTests
{
    /// <summary>How many squats are counted for each of a thousand people.</summary>
    private static List<int> Watch(Func<Walker, bool> works, Func<Walker, IEnumerable<Walker.Move>> story)
    {
        var counts = new List<int>();
        for (int seed = 0; counts.Count < 1000; seed++)
        {
            var person = new Walker(seed);
            if (!works(person)) continue;
            var counter = new SquatCounter();
            var moves = story(person).ToArray();
            double t = 0, start = 0, step = 1 / person.In(8, 15);
            var from = moves[0].To;
            foreach (var move in moves)
            {
                for (; t < start + move.Seconds; t += step)
                {
                    var face = person.Camera.Find(Spot.Between(from, move.To, Person.Ease((t - start) / move.Seconds)), person.Random);
                    counter.Add(new HeadSample(t, move.LooksAway ? null : face, CameraOnADesk.Width, CameraOnADesk.Height).ToFrame());
                }
                (start, from) = (start + move.Seconds, move.To);
            }
            counts.Add(counter.Count);
        }
        return counts;
    }

    private static void AssertNearlyAll(IEnumerable<int> counts, Func<int, bool> right) => Assert.InRange(counts.Count(c => !right(c)), 0, 10);

    // Before the counter knew about it, it saw nothing at all from 41% of these people.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Someone_who_steps_back_is_counted_there(bool turnsAround) =>
        AssertNearlyAll(Watch(p => p.Fits(p.Near) && p.CanSquat(p.Far),
            p => [.. p.Stand(p.Near, 1.5, 1.5), .. p.Walk(p.Near, p.Far, turnsAround), .. p.Stand(p.Far, 1, 2), .. p.Squat(5, p.Far, 0.8), .. p.Stand(p.Far, 1, 1)]), c => c == 5);

    [Fact]
    public void Someone_who_comes_closer_is_counted_there() =>
        AssertNearlyAll(Watch(p => p.Fits(p.Far) && p.CanSquat(p.Near),
            p => [.. p.Stand(p.Far, 1.5, 1.5), .. p.Walk(p.Far, p.Near), .. p.Stand(p.Near, 1, 2), .. p.Squat(5, p.Near, 0.8), .. p.Stand(p.Near, 1, 1)]), c => c == 5);

    [Fact]
    public void Someone_who_steps_back_between_the_squats_is_counted_in_both_places() =>
        AssertNearlyAll(Watch(p => p.CanSquat(p.Near) && p.CanSquat(p.Far),
            p => [.. p.Stand(p.Near, 1.5, 1.5), .. p.Squat(3, p.Near, 0.8), .. p.Walk(p.Near, p.Far), .. p.Stand(p.Far, 1, 2), .. p.Squat(3, p.Far, 0.8), .. p.Stand(p.Far, 1, 1)]), c => c == 6);

    // The first one is over before it is clear where they stand.
    [Fact]
    public void Someone_who_steps_back_and_starts_at_once_loses_one_squat_at_most() =>
        AssertNearlyAll(Watch(p => p.Fits(p.Near) && p.CanSquat(p.Far),
            p => [.. p.Stand(p.Near, 1.5, 1.5), .. p.Walk(p.Near, p.Far), .. p.Squat(6, p.Far, 0.1), .. p.Stand(p.Far, 1, 1)]), c => c is 5 or 6);

    [Fact]
    public void Walking_back_and_forth_does_not_count() =>
        Assert.All(Watch(p => p.Fits(p.Near) && p.Fits(p.Far), p =>
            [.. p.Stand(p.Near, 1.5, 1.5), .. p.Walk(p.Near, p.Far), .. p.Stand(p.Far, 0, 2), .. p.Walk(p.Far, p.Near), .. p.Stand(p.Near, 0, 2), .. p.Walk(p.Near, p.Far), .. p.Walk(p.Far, p.Near), .. p.Stand(p.Near, 1, 1)]),
            c => Assert.Equal(0, c));

    [Fact]
    public void Sitting_down_at_the_desk_and_coming_back_does_not_count()
    {
        AssertNearlyAll(Watch(p => p.Fits(p.Far), p => { var desk = new Spot(0.8, p.Far.Up); return
            [.. p.Stand(p.Far, 1.5, 1.5), .. p.Walk(p.Far, desk), new(1, p.Chair), .. p.Stand(p.Chair, 0.5, 4), new(1, desk), .. p.Walk(desk, p.Far), .. p.Stand(p.Far, 1.5, 1.5)]; }), c => c == 0);
    }
}
