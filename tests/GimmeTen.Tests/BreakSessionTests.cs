using GimmeTen.Camera;
using static GimmeTen.Tests.Person;

namespace GimmeTen.Tests;

public class BreakSessionTests
{
    // ---- with a camera -------------------------------------------------------------------------------------------

    [Fact]
    public void Ten_squats_end_the_break()
    {
        var stage = new Stage().Wait(1.5).Watch(new Person { Face = 80 }.Moves(33, Squats(start: 2, count: 10)));

        Assert.Equal(Enumerable.Range(1, 10), stage.Counts);
        Assert.Equal([BreakOutcome.Completed], stage.Outcomes);
        Assert.Equal(BreakPhase.Done, stage.Session.Phase);
        Assert.False(stage.Session.NeedsCamera);
        Assert.InRange(stage.ReadyAt!.Value, 1.5, 3.5);

        stage.Wait(3);
        Assert.Equal(BreakPhase.Over, stage.Session.Phase);
        Assert.Equal([BreakHint.StandUp, BreakHint.Ready, BreakHint.None, BreakHint.LastOne, BreakHint.None], stage.Hints);
    }

    [Fact]
    public void A_head_that_comes_in_from_above_on_the_way_back_needs_no_tilting()
    {
        // Whoever walks back from the computer is cut off at the top at first.
        var stage = new Stage().Watch(new Person { Face = 120, StandingAt = 200 }.Moves(5, t => Math.Min(0, -1.3 + 0.5 * t)));

        Assert.DoesNotContain(BreakHint.TiltUp, stage.Hints);
        Assert.Equal(BreakHint.Ready, stage.Session.Hint);
    }

    [Fact]
    public void A_squat_that_was_seen_counts_even_from_a_place_that_could_be_better()
    {
        var stage = new Stage(3).Watch(new Person { Face = 100, StandingAt = 460 }.Moves(7, Squats(depth: 1.9, seconds: 1.5, start: 1.5, count: 3)));

        Assert.Null(stage.ReadyAt);
        Assert.Equal([1, 2, 3], stage.Counts);
        Assert.Equal([BreakOutcome.Completed], stage.Outcomes);
        // Once a squat was seen from there, nobody has to move any more.
        Assert.Equal([BreakHint.StandUp, BreakHint.TiltDown, BreakHint.None, BreakHint.LastOne, BreakHint.None], stage.Hints);
    }

    // Steps back from the computer and begins on the way, so the first one is over before it is clear where they stand.
    [Fact]
    public void Somebody_who_does_not_wait_loses_nothing_and_is_not_told_to_stand_still_afterwards()
    {
        static double Near(double t) => 1 - Ease((t - 0.2) / 1.7);
        var squats = Squats(seconds: 2.2, start: 1.3, count: 3);
        var stage = new Stage(3).Watch(new Person { Face = 90 }.Moves(10, t => 2.6 * Near(t) + squats(t), t => 1 + 1.9 * Near(t)));

        Assert.Equal([1, 2, 3], stage.Counts);
        Assert.Equal([BreakOutcome.Completed], stage.Outcomes);
        Assert.InRange(stage.Now, 7.9, 10.1);
        Assert.Contains(BreakHint.StandStill, stage.Hints[..stage.HintsBeforeFirst]);
        Assert.DoesNotContain(BreakHint.StandStill, stage.Hints[stage.HintsBeforeFirst..]);
    }

    [Fact]
    public void Coming_back_to_a_place_that_has_worked_needs_no_advice()
    {
        var person = new Person { Face = 100, StandingAt = 460 };
        var stage = new Stage().Watch(person.Moves(4, Squats(depth: 1.9, seconds: 1.5, start: 1.5, count: 1))).Nobody(5);
        int before = stage.Hints.Count;

        stage.Watch(person.Moves(4, Squats(depth: 1.9, seconds: 1.5, start: 1.5, count: 1)));

        Assert.Equal([1, 2], stage.Counts);
        Assert.Equal([BreakHint.None], stage.Hints[before..]);
    }

    [Fact]
    public void Whoever_cannot_do_anything_about_the_place_may_try_it_after_a_while()
    {
        var stage = new Stage().Watch(new Person { Face = 100, StandingAt = 460 }.Moves(9, _ => 0));

        Assert.Equal([BreakHint.StandUp, BreakHint.TiltDown, BreakHint.Ready], stage.Hints);
        Assert.InRange(stage.ReadyAt!.Value, 5, 7);
        Assert.True(stage.Session.InPlace);
    }

    [Fact]
    public void But_not_where_a_squat_cannot_be_told_from_bending_down()
    {
        var stage = new Stage().Watch(new Person { Face = 100, StandingAt = 500 }.Moves(20, _ => 0));

        Assert.Equal([BreakHint.StandUp, BreakHint.TiltDown], stage.Hints);
        Assert.Null(stage.ReadyAt);
    }

    [Fact]
    public void A_squat_that_ends_below_the_picture_is_explained()
    {
        // Close to the camera, so not everything fits. The face is blurred on the way down and up, and outside in between.
        var person = new Person { Face = 175, StandingAt = 282 };
        var deep = Squats(depth: 2.8, start: 3, count: 1);
        var stage = new Stage().Watch(person.Moves(7, deep).Select(f => deep(f.Seconds) > 0.4 ? new HeadFrame(f.Seconds, null) : f));

        Assert.NotNull(stage.ReadyAt);
        Assert.Empty(stage.Counts);
        Assert.Equal(BreakHint.TiltDown, stage.Session.Hint);

        // The next one doesn't go that deep: it fits, so there is nothing to explain any more.
        stage.Watch(person.Moves(6, Squats(depth: 1.8, start: 1, count: 1)));

        Assert.Equal([1], stage.Counts);
        Assert.Equal(BreakHint.None, stage.Session.Hint);
    }

    /// <summary>What the camera sees of a person whose face is gone during some of the squats.</summary>
    private static IEnumerable<HeadFrame> Losing(Person person, double seconds, Func<double, double> squats, Func<double, bool> gone) =>
        person.Moves(seconds, squats).Select(f => squats(f.Seconds) > 0.4 && gone(f.Seconds) ? new HeadFrame(f.Seconds, null) : f);

    [Fact]
    public void A_deep_squat_can_leave_the_picture_even_from_a_good_place()
    {
        // The first and the last one are seen, those in between are a little too deep.
        var stage = new Stage(4).Watch(Losing(new Person { Face = 100, StandingAt = 400 }, 18, Squats(depth: 2.8, start: 2, count: 4), t => t is > 5 and < 11));

        Assert.Equal([1, 2], stage.Counts);
        Assert.Equal([BreakHint.StandUp, BreakHint.Ready, BreakHint.None, BreakHint.TiltDown, BreakHint.None], stage.Hints);
    }

    [Fact]
    public void A_look_at_the_feet_before_the_first_squat_is_no_squat()
    {
        double Look(double t) => t is > 3 and < 4.5 ? 0.3 : 0;
        var stage = new Stage().Watch(new Person { Face = 100, StandingAt = 400 }.Moves(8, Look).Select(f => Look(f.Seconds) > 0 && f.Seconds > 3.2 ? new HeadFrame(f.Seconds, null) : f));

        Assert.Equal([BreakHint.StandUp, BreakHint.Ready], stage.Hints);
    }

    [Fact]
    public void Who_looks_at_the_floor_during_the_squats_hears_about_it()
    {
        // There is more than enough room, so the picture isn't the reason.
        var stage = new Stage().Watch(Losing(new Person { Face = 100, StandingAt = 200 }, 12, Squats(start: 2, count: 3), _ => true));

        Assert.Empty(stage.Counts);
        Assert.Equal([BreakHint.StandUp, BreakHint.Ready, BreakHint.LookUp], stage.Hints);

        stage.Watch(new Person { Face = 100, StandingAt = 200 }.Moves(5, Squats(start: 1, count: 1)));

        Assert.Equal([1], stage.Counts);
        Assert.Equal(BreakHint.None, stage.Session.Hint);
    }

    [Theory]
    [InlineData(370, false)] // tilts the screen from where they are, so that the head is higher in the picture
    [InlineData(416, true)]  // walks to the computer and back
    public void A_place_that_was_changed_gets_a_new_chance(double standingAt, bool walks)
    {
        var person = new Person { Face = 100, StandingAt = 430 };
        var stage = new Stage().Watch(person.Moves(7, Squats(start: 2, count: 1))).Watch(Losing(person, 8, Squats(depth: 2.8, count: 2), _ => true));
        Assert.Equal(BreakHint.TiltDown, stage.Session.Hint);

        if (walks) stage.Watch(new Person { Face = 300, StandingAt = 300 }.Moves(3, _ => 0));
        stage.Watch(new Person { Face = 100, StandingAt = standingAt }.Moves(4, _ => 0));

        Assert.Equal(BreakHint.None, stage.Session.Hint);
    }

    /// <summary>A real person in front of a real camera, see CameraTests. Once the squats start, nobody is sent anywhere.</summary>
    [Theory]
    [InlineData("real-2m-5.csv")]
    [InlineData("real-2m-10.csv")]
    [InlineData("real-1.5m-10.csv")]
    [InlineData("real-1m-10.csv")]
    [InlineData("real-near-10.csv")]
    public void Recorded_squats_end_the_break(string file)
    {
        using var reader = File.OpenText(Path.Combine(AppContext.BaseDirectory, "Recordings", file));
        var recording = HeadRecording.Load(reader);
        var stage = new Stage(recording.Squats);
        foreach (var s in recording.Samples)
        {
            stage.Wait(s.Seconds - stage.Now);
            stage.Session.See(s);
        }

        Assert.Equal([BreakOutcome.Completed], stage.Outcomes);
        Assert.DoesNotContain(BreakHint.TiltUp, stage.Hints);
        Assert.All(stage.Hints[stage.HintsBeforeFirst..], h => Assert.True(h is BreakHint.None or BreakHint.Deeper or BreakHint.LastOne, string.Join(", ", stage.Hints)));
    }

    [Fact]
    public void Squats_after_the_last_one_change_nothing()
    {
        var stage = new Stage(3).Watch(new Person { Face = 80 }.Moves(40, Squats(start: 2)));

        Assert.Equal([1, 2, 3], stage.Counts);
        Assert.Equal(3, stage.Session.Count);
        Assert.Single(stage.Outcomes);
    }

    [Fact]
    public void Someone_who_sits_close_is_told_to_step_back_and_not_that_they_are_ready()
    {
        var stage = new Stage().Watch(new Person { Face = 260, StandingAt = 400 }.Moves(5, _ => 0));

        Assert.Equal(BreakPhase.Framing, stage.Session.Phase);
        Assert.Equal(BreakHint.StepBack, stage.Session.Hint);
        Assert.False(stage.Session.InPlace);
        Assert.Null(stage.ReadyAt);
    }

    [Fact]
    public void Low_in_the_picture_means_tilting_the_screen_down()
    {
        var stage = new Stage().Watch(new Person { Face = 110, StandingAt = 560 }.Moves(5, _ => 0));

        Assert.Equal(BreakHint.TiltDown, stage.Session.Hint);
        Assert.Null(stage.ReadyAt);
    }

    [Fact]
    public void A_head_at_the_top_edge_means_tilting_the_screen_up()
    {
        var stage = new Stage().Watch(new Person { Face = 110, StandingAt = 58 }.Moves(5, _ => 0));

        Assert.Equal(BreakHint.TiltUp, stage.Session.Hint);
        Assert.Null(stage.ReadyAt);
    }

    [Fact]
    public void Someone_at_the_border_is_not_sent_back_and_forth()
    {
        // Sways a little around the place where a squat just fits.
        var stage = new Stage().Watch(new Person { Face = 100, StandingAt = 418 }.Moves(20, t => 0.2 * Math.Sin(t)));

        Assert.NotNull(stage.ReadyAt);
        Assert.Equal(BreakHint.Ready, stage.Hints[^1]);
        Assert.Single(stage.Hints, BreakHint.Ready);
    }

    [Fact]
    public void Half_a_squat_gets_a_hint_instead_of_a_number()
    {
        var stage = new Stage().Watch(new Person { Face = 80 }.Moves(9, Squats(depth: 1.15, start: 2)));

        Assert.Empty(stage.Counts);
        Assert.Contains(BreakHint.Deeper, stage.Hints);
    }

    [Fact]
    public void Whoever_rests_in_half_a_squat_still_hears_to_go_deeper()
    {
        // Two seconds down there, a little closer to the camera, as in every squat.
        double Half(double t) => Ease(t - 2) - Ease(t - 5);
        var stage = new Stage().Watch(new Person { Face = 80 }.Moves(9, t => 1.15 * Half(t), t => 1 + 0.2 * Half(t)));

        Assert.Contains(BreakHint.Deeper, stage.Hints);
    }

    [Fact]
    public void Whoever_steps_back_when_it_is_already_ready_can_start_there()
    {
        // That makes the head smaller and moves it down in the picture, almost as far as a squat.
        double Back(double t) => Ease((t - 2) / 1.5);
        var stage = new Stage(3).Watch(new Person { Face = 120, StandingAt = 200 }.Moves(16, t => 1.2 * Back(t) + Squats(1.6, start: 5.5, count: 3)(t), t => 1 - 0.28 * Back(t)));

        Assert.Equal([1, 2, 3], stage.Counts);
        Assert.Equal([BreakHint.StandUp, BreakHint.Ready, BreakHint.None, BreakHint.LastOne, BreakHint.None], stage.Hints);
    }

    [Fact]
    public void A_squat_that_turned_around_unseen_is_not_called_too_shallow()
    {
        // Seen until it is almost deep enough, and then not until the person stands again.
        var squat = Squats(seconds: 1.4, start: 2, count: 1);
        var stage = new Stage().Watch(new Person { Face = 80 }.Moves(7, squat).Select(f => f.Seconds is > 2.45 and < 3.1 ? new HeadFrame(f.Seconds, null) : f));

        Assert.Empty(stage.Counts);
        Assert.Equal([BreakHint.StandUp, BreakHint.Ready], stage.Hints);
    }

    [Fact]
    public void Full_squats_never_get_that_hint()
    {
        var stage = new Stage().Watch(new Person { Face = 80 }.Moves(40, Squats(start: 2)));

        Assert.DoesNotContain(BreakHint.Deeper, stage.Hints);
    }

    [Fact]
    public void Nobody_in_the_picture_gets_advice_and_then_a_way_out()
    {
        var stage = new Stage().Nobody(10);
        Assert.Equal(BreakHint.StandUp, stage.Session.Hint);
        Assert.False(stage.Session.OffersCountdown);

        stage.Nobody(8);
        Assert.Equal(BreakHint.NoFace, stage.Session.Hint);
        Assert.True(stage.Session.OffersCountdown);

        stage.Session.UseCountdown();
        Assert.Equal(BreakPhase.Countdown, stage.Session.Phase);
        Assert.False(stage.Session.NeedsCamera);
        Assert.False(stage.Session.OffersCountdown);
    }

    [Fact]
    public void In_the_dark_nobody_has_to_wait_for_the_advice()
    {
        var stage = new Stage { Light = 8 }.Nobody(1.5); // many cameras begin with a few black pictures
        Assert.Equal([BreakHint.StandUp], stage.Hints);

        stage.Nobody(2);
        Assert.Equal([BreakHint.StandUp, BreakHint.Dark], stage.Hints);

        stage.Light = 90;
        stage.Nobody(1);
        Assert.Equal(BreakHint.StandUp, stage.Session.Hint);
        stage.Watch(new Person { Face = 80 }.Moves(3, _ => 0));
        Assert.Equal(BreakHint.Ready, stage.Session.Hint);
    }

    [Fact]
    public void Whoever_is_seen_in_the_dark_needs_no_light()
    {
        var stage = new Stage(3) { Light = 8 }.Watch(new Person { Face = 80 }.Moves(14, Squats(start: 2, count: 3)));

        Assert.DoesNotContain(BreakHint.Dark, stage.Hints);
        Assert.Equal([BreakOutcome.Completed], stage.Outcomes);
    }

    [Fact]
    public void When_the_light_goes_out_during_the_squats_it_says_so()
    {
        var stage = new Stage { Light = 90 }.Watch(new Person { Face = 80 }.Moves(8, Squats(start: 2, count: 2)));

        stage.Light = 5;
        stage.Nobody(3);

        Assert.Equal(BreakHint.Dark, stage.Session.Hint);
    }

    [Fact]
    public void A_room_that_is_too_small_gets_the_way_out_too()
    {
        var stage = new Stage().Watch(new Person { Face = 200, StandingAt = 420 }.Moves(32, _ => 0));

        Assert.True(stage.Session.OffersCountdown);
    }

    [Fact]
    public void Half_a_minute_in_which_nothing_counts_gets_the_way_out_too()
    {
        var stage = new Stage().Watch(new Person { Face = 80 }.Moves(29, Squats(depth: 1.15, start: 2)));
        Assert.False(stage.Session.OffersCountdown);

        stage.Watch(new Person { Face = 80 }.Moves(4, Squats(depth: 1.15)));
        Assert.True(stage.Session.OffersCountdown);

        stage.Watch(new Person { Face = 80 }.Moves(5, Squats(count: 1)));
        Assert.Equal([1], stage.Counts);
        Assert.False(stage.Session.OffersCountdown);
    }

    [Fact]
    public void Leaving_in_the_middle_keeps_the_count()
    {
        var stage = new Stage().Watch(new Person { Face = 80 }.Moves(12, Squats(start: 2, count: 3))).Nobody(5);
        Assert.Equal(BreakHint.NoFace, stage.Session.Hint);

        stage.Watch(new Person { Face = 80 }.Moves(24, Squats(start: 2, count: 7)));

        Assert.Equal([BreakOutcome.Completed], stage.Outcomes);
    }

    // ---- without a camera ----------------------------------------------------------------------------------------

    [Fact]
    public void Without_a_camera_there_is_a_minute_for_ten_squats()
    {
        var stage = new Stage();
        stage.Session.CameraFailed(CameraProblem.Busy);

        Assert.Equal(CameraProblem.Busy, stage.Session.Problem);
        Assert.Equal(60, stage.Session.CountdownLeft, tolerance: 0.1);

        stage.Wait(59);
        Assert.Empty(stage.Outcomes);
        stage.Wait(2);
        Assert.Equal([BreakOutcome.OnHonor], stage.Outcomes);
        Assert.Equal(10, stage.Session.Count);
    }

    [Fact]
    public void Without_a_camera_the_number_shows_the_pace()
    {
        var stage = new Stage();
        stage.Session.UseCountdown();
        var shown = new List<(int Number, double Depth)>();
        while (stage.Session.Phase == BreakPhase.Countdown) { stage.Wait(0.01); shown.Add(stage.Session.Shown); }

        Assert.Equal(Enumerable.Range(0, 11), shown.Select(s => s.Number).Distinct());
        Assert.All(shown.Take(80), s => Assert.Equal(0, s.Depth)); // time to get ready
        for (int i = 0; i < 10; i++)
        {
            var one = shown.Where(s => s.Number == i).ToList();
            Assert.InRange(one.Max(s => s.Depth), 1.05, 1.2);
            Assert.InRange(one[^1].Depth, 0, 0.6); // it counts on the way up, like the camera does
        }
    }

    [Fact]
    public void The_rest_on_their_honor_goes_on_from_where_the_camera_stopped()
    {
        var stage = new Stage().Watch(new Person { Face = 80 }.Moves(15, Squats(start: 2, count: 4)));
        stage.Session.CameraFailed(CameraProblem.Failed);

        Assert.Equal((4, 0), stage.Session.Shown);
        stage.Wait(6.1);
        Assert.Equal(5, stage.Session.Shown.Number);
    }

    [Fact]
    public void A_camera_that_sends_nothing_is_given_up()
    {
        var stage = new Stage().Wait(9);
        Assert.Equal(BreakPhase.Starting, stage.Session.Phase);

        stage.Wait(2);

        Assert.Equal(CameraProblem.Failed, stage.Session.Problem);
        Assert.Equal(BreakPhase.Countdown, stage.Session.Phase);
    }

    [Fact]
    public void A_computer_that_was_too_busy_is_not_a_camera_that_sends_nothing()
    {
        var stage = new Stage().Wait(0.5);
        stage.Now += 20; // not a single frame: something else needed the whole processor
        stage.Wait(1);
        Assert.True(stage.Session.NeedsCamera);

        stage.Watch(new Person { Face = 80 }.Moves(12, Squats(start: 2, count: 3)));
        stage.Now += 40;
        stage.Watch(new Person { Face = 80 }.Moves(33, Squats(start: 2, count: 7)));

        Assert.Equal([BreakOutcome.Completed], stage.Outcomes);
        Assert.DoesNotContain(BreakHint.NoFace, stage.Hints);
    }

    [Fact]
    public void Squats_on_their_honor_wait_for_a_computer_that_is_too_busy_to_show_them()
    {
        var stage = new Stage();
        stage.Session.CameraFailed(CameraProblem.Missing);
        stage.Wait(10);
        stage.Now += 30;
        stage.Wait(45);
        Assert.Empty(stage.Outcomes);

        stage.Wait(10);
        Assert.Equal([BreakOutcome.OnHonor], stage.Outcomes);
    }

    [Fact]
    public void A_break_takes_five_minutes_at_most_however_busy_the_computer_is()
    {
        var stage = new Stage().Nobody(100);
        stage.Now += 150;
        stage.Nobody(49);
        Assert.Empty(stage.Outcomes);

        stage.Nobody(2);
        Assert.Equal([BreakOutcome.TimedOut], stage.Outcomes);
    }

    [Fact]
    public void A_camera_that_dies_half_way_leaves_time_for_the_rest()
    {
        var stage = new Stage().Watch(new Person { Face = 80 }.Moves(15, Squats(start: 2, count: 4)));

        stage.Session.CameraFailed(CameraProblem.Failed);

        Assert.Equal(6 * BreakSession.CountdownSecondsPerSquat, stage.Session.CountdownLeft, tolerance: 0.1);
    }

    // ---- ways out ------------------------------------------------------------------------------------------------

    public static TheoryData<string> Moments => ["starting", "framing", "counting", "countdown"];

    [Theory]
    [MemberData(nameof(Moments))]
    public void Esc_and_lock_end_it_at_any_moment(string moment)
    {
        foreach (var outcome in new[] { BreakOutcome.Skipped, BreakOutcome.Interrupted })
        {
            var stage = new Stage();
            if (moment == "framing") stage.Nobody(2);
            if (moment == "counting") stage.Watch(new Person { Face = 80 }.Moves(4, _ => 0));
            if (moment == "countdown") stage.Session.UseCountdown();
            Assert.Equal(moment, stage.Session.Phase.ToString().ToLowerInvariant());

            if (outcome == BreakOutcome.Skipped) stage.Session.Skip(); else stage.Session.Interrupt();

            Assert.Equal([outcome], stage.Outcomes);
            Assert.Equal(BreakPhase.Over, stage.Session.Phase);
            Assert.False(stage.Session.NeedsCamera);
        }
    }

    [Fact]
    public void Esc_during_the_last_words_does_not_take_the_break_back()
    {
        var stage = new Stage(1);
        stage.Session.UseCountdown();
        stage.Wait(7);

        stage.Session.Skip();

        Assert.Equal([BreakOutcome.OnHonor], stage.Outcomes);
    }

    // ---- nobody is there -----------------------------------------------------------------------------------------

    [Fact]
    public void The_camera_does_not_look_at_an_empty_room_for_long()
    {
        var stage = new Stage { Touched = -40 }.Nobody(BreakSession.NobodySeconds - 1);
        Assert.Empty(stage.Outcomes);

        stage.Nobody(2);

        Assert.Equal([BreakOutcome.TimedOut], stage.Outcomes);
        Assert.False(stage.Session.NeedsCamera);
    }

    [Fact]
    public void Somebody_the_camera_cannot_see_only_has_to_touch_something()
    {
        var stage = new Stage { Touched = -40 }.Nobody(60);
        stage.Touched = stage.Now; // turned the screen a little, moved the mouse
        stage.Nobody(BreakSession.NobodySeconds - 1);
        Assert.Empty(stage.Outcomes);

        stage.Nobody(2);

        Assert.Equal([BreakOutcome.TimedOut], stage.Outcomes);
    }

    [Fact]
    public void Somebody_the_camera_sees_does_not_have_to_touch_anything()
    {
        var stage = new Stage { Touched = -40 }.Watch(new Person { Face = 80 }.Moves(200, _ => 0));

        Assert.Empty(stage.Outcomes);
    }

    [Fact]
    public void Who_is_called_away_half_way_does_not_leave_the_camera_on()
    {
        var stage = new Stage { Touched = -40 }.Watch(new Person { Face = 80 }.Moves(15, Squats(start: 2, count: 4)));
        Assert.Equal(4, stage.Session.Count);

        stage.Nobody(BreakSession.NobodySeconds + 1);

        Assert.Equal([BreakOutcome.TimedOut], stage.Outcomes);
        Assert.Equal(4, stage.Session.Count);
    }

    [Fact]
    public void Twenty_squats_without_a_camera_take_longer_than_that_and_nothing_is_touched()
    {
        var stage = new Stage(20) { Touched = -40 };
        stage.Session.CameraFailed(CameraProblem.Missing);

        stage.Wait(20 * BreakSession.CountdownSecondsPerSquat + 1);

        Assert.Equal([BreakOutcome.OnHonor], stage.Outcomes);
    }

    [Fact]
    public void Never_longer_than_five_minutes()
    {
        var stage = new Stage().Nobody(299);
        Assert.Empty(stage.Outcomes);

        stage.Nobody(2);

        Assert.Equal([BreakOutcome.TimedOut], stage.Outcomes);
        Assert.Equal(BreakPhase.Over, stage.Session.Phase);
    }
}
