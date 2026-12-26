namespace GimmeTen.Tests;

/// <summary>Where a head is in the room, in metres: away from the camera, and above the floor.</summary>
internal readonly record struct Spot(double Away, double Up)
{
    public static Spot Between(Spot from, Spot to, double share) => new(from.Away + (to.Away - from.Away) * share, from.Up + (to.Up - from.Up) * share);
}

public enum Room
{
    /// <summary>The camera of a laptop looks up from the desk.</summary>
    Laptop,
    /// <summary>One on top of a monitor looks down. There a face gets a little smaller in a squat.</summary>
    Monitor,
    /// <summary>A laptop, and people who lean forward a lot in a squat.</summary>
    Leaning,
}

/// <summary>A camera in a room: where in the picture a face is that is somewhere in there, and how large.</summary>
/// <param name="up">Metres above the floor.</param>
/// <param name="tilt">How far it looks up, in degrees.</param>
/// <param name="view">How much it sees from left to right, in degrees.</param>
internal sealed class CameraInARoom(double up, double tilt, double view)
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
    public readonly CameraInARoom Camera;
    /// <summary>At the desk, in the chair in front of it, bent down to tilt the screen, and on a stool where the squats are done.</summary>
    public readonly Spot Near, Far, Desk, Chair, Screen, Stool;

    public Walker(int seed, Room room)
    {
        Random = new Random(seed);
        bool looksDown = room == Room.Monitor;
        double camera = looksDown ? In(1.1, 1.6) : In(0.75, 1.25), head = In(1.45, 1.85), near = In(0.8, 1.5);
        Camera = new CameraInARoom(camera, looksDown ? In(-25, 5) : In(-5, 25), In(55, 80));
        (Near, Far, Desk) = (new(near, head), new(near + In(0.2, 1.2), head), new(0.8, head));
        (Chair, Screen, Stool) = (new(0.65, camera + 0.2), new(0.6, camera + 0.25), new(Far.Away, head - 0.5));
        (_drop, _pace, _period) = (In(0.4, 0.6), In(0.3, 1.2), In(1.8, 3.5));
        _lean = room switch { Room.Laptop => In(0.05, 0.3), Room.Monitor => In(-0.05, 0.3), _ => In(0.3, 0.55) };
    }

    public double In(double from, double to) => from + Random.NextDouble() * (to - from);

    public Move[] Stand(Spot at, double from, double to) => [new(In(from, to), at)];
    public Move[] Walk(Spot from, Spot to, bool looksAway = false) => [new(Math.Max(0.3, Math.Abs(to.Away - from.Away) / _pace), to, looksAway)];
    public Move[] Squat(int count, Spot at, double rest, double holds = 0) =>
        [.. Enumerable.Range(0, count).SelectMany(_ => new Move[] { new(0.45 * _period, Low(at)), new(0.05 + 0.05 * _period + holds, Low(at)), new(0.5 * _period, at), new(In(0.1, rest), at) })];

    /// <summary>The whole head is in the picture there.</summary>
    public bool Fits(Spot at) => Camera.See(at) is var face && !SquatCounter.IsCutOff(face.CenterY, 1.05 * face.Height) && face.CenterY + 0.55 * face.Height < CameraInARoom.Height;
    /// <summary>A squat too, and it is deep enough to be one. Nobody does it with the head above the keyboard.</summary>
    public bool CanSquat(Spot at) => Low(at).Away > 0.5 && Fits(at) && Fits(Low(at)) && Camera.See(Low(at)).CenterY - Camera.See(at).CenterY > 1.75 * Camera.See(at).Height;

    private Spot Low(Spot at) => new(at.Away - _lean, at.Up - _drop);
}

/// <summary>
/// Whoever steps back from the camera gets smaller in the picture, and lower too. To a counter that only gets numbers that looks
/// a lot like the way down in a squat.
/// </summary>
public class WalkTests
{
    /// <summary>How many squats are counted for each of a thousand people.</summary>
    private static List<int> Watch(Room room, Func<Walker, bool> works, Func<Walker, IEnumerable<Walker.Move>> story)
    {
        var counts = new List<int>();
        for (int seed = 0; counts.Count < 1000; seed++)
        {
            var person = new Walker(seed, room);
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
                    counter.Add(new HeadSample(t, move.LooksAway ? null : face, CameraInARoom.Width, CameraInARoom.Height).ToFrame());
                }
                (start, from) = (start + move.Seconds, move.To);
            }
            counts.Add(counter.Count);
        }
        return counts;
    }

    private static void AssertNearlyAll(IEnumerable<int> counts, Func<int, bool> right, int butFor = 10) => Assert.InRange(counts.Count(c => !right(c)), 0, butFor);

    // Before the counter knew about it, it saw nothing at all from one in five of these people.
    [Theory]
    [InlineData(Room.Laptop, false)]
    [InlineData(Room.Laptop, true)]
    [InlineData(Room.Monitor, false)]
    [InlineData(Room.Monitor, true)]
    [InlineData(Room.Leaning, false)]
    [InlineData(Room.Leaning, true)]
    public void Someone_who_steps_back_is_counted_there(Room room, bool turnsAround) =>
        AssertNearlyAll(Watch(room, p => p.Fits(p.Near) && p.CanSquat(p.Far),
            p => [.. p.Stand(p.Near, 1.5, 1.5), .. p.Walk(p.Near, p.Far, turnsAround), .. p.Stand(p.Far, 1, 2), .. p.Squat(5, p.Far, 0.8), .. p.Stand(p.Far, 1, 1)]), c => c == 5);

    // Close to the camera a deep lean is not so different from bending down to the desk. Before, one in six of them was counted wrong.
    [Theory]
    [InlineData(Room.Laptop, 10)]
    [InlineData(Room.Monitor, 10)]
    [InlineData(Room.Leaning, 75)]
    public void Someone_who_comes_closer_is_counted_there(Room room, int butFor) =>
        AssertNearlyAll(Watch(room, p => p.Fits(p.Far) && p.CanSquat(p.Near),
            p => [.. p.Stand(p.Far, 1.5, 1.5), .. p.Walk(p.Far, p.Near), .. p.Stand(p.Near, 1, 2), .. p.Squat(5, p.Near, 0.8), .. p.Stand(p.Near, 1, 1)]), c => c == 5, butFor);

    [Theory]
    [InlineData(Room.Laptop, 10)]
    [InlineData(Room.Monitor, 10)]
    [InlineData(Room.Leaning, 75)]
    public void Someone_who_steps_back_between_the_squats_is_counted_in_both_places(Room room, int butFor) =>
        AssertNearlyAll(Watch(room, p => p.CanSquat(p.Near) && p.CanSquat(p.Far),
            p => [.. p.Stand(p.Near, 1.5, 1.5), .. p.Squat(3, p.Near, 0.8), .. p.Walk(p.Near, p.Far), .. p.Stand(p.Far, 1, 2), .. p.Squat(3, p.Far, 0.8), .. p.Stand(p.Far, 1, 1)]), c => c == 6, butFor);

    // The first one is over before it is clear where they stand. It counts all the same: as soon as they stop, or go on with the second.
    [Theory]
    [InlineData(Room.Laptop, 0)]
    [InlineData(Room.Laptop, 3)]
    [InlineData(Room.Monitor, 0)]
    [InlineData(Room.Monitor, 3)]
    [InlineData(Room.Leaning, 0)]
    [InlineData(Room.Leaning, 3)]
    public void Someone_who_steps_back_and_starts_at_once_loses_nothing(Room room, double pause) =>
        AssertNearlyAll(Watch(room, p => p.Fits(p.Near) && p.CanSquat(p.Far), p =>
            [.. p.Stand(p.Near, 1.5, 1.5), .. p.Walk(p.Near, p.Far), .. p.Squat(1, p.Far, 0.1), .. p.Stand(p.Far, 0, pause), .. p.Squat(5, p.Far, 0.1), .. p.Stand(p.Far, 1, 1)]), c => c == 6);

    // Before, nearly all of them had to do one more, and many two.
    [Theory]
    [InlineData(Room.Laptop)]
    [InlineData(Room.Monitor)]
    [InlineData(Room.Leaning)]
    public void Someone_who_starts_while_still_stepping_back_loses_nothing(Room room) =>
        AssertNearlyAll(Watch(room, p => p.CanSquat(p.Far), p =>
            [.. p.Stand(p.Chair, 0.3, 3), new(1, p.Desk), .. p.Walk(p.Desk, Spot.Between(p.Far, p.Desk, p.In(0.1, 0.3))), .. p.Squat(6, p.Far, 0.1), .. p.Stand(p.Far, 1, 1)]), c => c == 6, butFor: 15);

    // From a chair to standing is as far as from the bottom of a squat, but it isn't one. However short they were seen in it.
    [Theory]
    [InlineData(Room.Laptop, 0)]
    [InlineData(Room.Laptop, 5)]
    [InlineData(Room.Monitor, 0)]
    [InlineData(Room.Monitor, 5)]
    [InlineData(Room.Leaning, 0)]
    [InlineData(Room.Leaning, 5)]
    public void Getting_up_from_a_chair_is_not_a_squat(Room room, int squats) =>
        AssertNearlyAll(Watch(room, p => p.CanSquat(p.Far), p =>
            [.. p.Stand(p.Stool, 0.1, 5), new(1.2, p.Far), .. p.Squat(squats, p.Far, 0.1), .. p.Stand(p.Far, 1, 3)]), c => c == squats, butFor: 1);

    [Theory]
    [InlineData(Room.Laptop, 1)]
    [InlineData(Room.Monitor, 1)]
    [InlineData(Room.Leaning, 1)]
    public void Getting_up_and_stepping_back_is_not_a_squat(Room room, int butFor) =>
        AssertNearlyAll(Watch(room, p => true, p =>
            [.. p.Stand(p.Chair, 0.1, 3), new(1, p.Desk), .. p.Stand(p.Desk, 0, 2), .. p.Walk(p.Desk, p.Far), .. p.Stand(p.Far, 1, 3)]), c => c == 0, butFor);

    // The head goes down and comes up again there too. But it comes up closer to the camera than where they stand in the end.
    [Theory]
    [InlineData(Room.Laptop, 15)]
    [InlineData(Room.Monitor, 5)]
    [InlineData(Room.Leaning, 15)]
    public void Tilting_the_screen_before_stepping_back_is_not_a_squat(Room room, int butFor) =>
        AssertNearlyAll(Watch(room, p => p.Fits(p.Near), p =>
            [.. p.Stand(p.Chair, 0.3, 3), new(1, p.Desk), .. p.Stand(p.Desk, 0, 1), new(0.7, p.Screen), .. p.Stand(p.Screen, 0.3, 4), new(0.7, p.Desk), .. p.Walk(p.Desk, p.Near), .. p.Stand(p.Near, 1, 3)]), c => c == 0, butFor);

    [Theory]
    [InlineData(Room.Laptop, 20)]
    [InlineData(Room.Monitor, 10)]
    [InlineData(Room.Leaning, 20)]
    public void Bending_down_to_tilt_the_screen_is_not_a_squat(Room room, int butFor) =>
        AssertNearlyAll(Watch(room, p => p.Fits(p.Near) && p.CanSquat(p.Far),
            p => [.. p.Stand(p.Near, 1.5, 1.5), new(0.8, p.Screen), .. p.Stand(p.Screen, 1, 4), new(0.8, p.Desk), .. p.Walk(p.Desk, p.Far), .. p.Stand(p.Far, 1, 2), .. p.Squat(5, p.Far, 0.8), .. p.Stand(p.Far, 1, 1)]), c => c == 5, butFor);

    [Theory]
    [InlineData(Room.Laptop, 10)]
    [InlineData(Room.Monitor, 10)]
    [InlineData(Room.Leaning, 110)]
    public void Whoever_stays_down_for_a_moment_is_counted_too(Room room, int butFor) =>
        AssertNearlyAll(Watch(room, p => p.CanSquat(p.Near), p => [.. p.Stand(p.Near, 1.5, 1.5), .. p.Squat(5, p.Near, 0.8, holds: p.In(1, 2)), .. p.Stand(p.Near, 1, 1)]), c => c == 5, butFor);

    [Theory]
    [InlineData(Room.Laptop)]
    [InlineData(Room.Monitor)]
    [InlineData(Room.Leaning)]
    public void Walking_back_and_forth_does_not_count(Room room) =>
        AssertNearlyAll(Watch(room, p => p.Fits(p.Near) && p.Fits(p.Far), p =>
            [.. p.Stand(p.Near, 1.5, 1.5), .. p.Walk(p.Near, p.Far), .. p.Stand(p.Far, 0, 2), .. p.Walk(p.Far, p.Near), .. p.Stand(p.Near, 0, 2), .. p.Walk(p.Near, p.Far), .. p.Walk(p.Far, p.Near), .. p.Stand(p.Near, 1, 1)]),
            c => c == 0, butFor: 1);

    [Theory]
    [InlineData(Room.Laptop)]
    [InlineData(Room.Monitor)]
    [InlineData(Room.Leaning)]
    public void Sitting_down_at_the_desk_and_coming_back_does_not_count(Room room) =>
        AssertNearlyAll(Watch(room, p => p.Fits(p.Far), p =>
            [.. p.Stand(p.Far, 1.5, 1.5), .. p.Walk(p.Far, p.Desk), new(1, p.Chair), .. p.Stand(p.Chair, 0.5, 4), new(1, p.Desk), .. p.Walk(p.Desk, p.Far), .. p.Stand(p.Far, 1.5, 1.5)]), c => c == 0);
}
