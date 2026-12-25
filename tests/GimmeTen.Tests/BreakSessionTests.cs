using GimmeTen.Camera;
using static GimmeTen.Tests.Person;

namespace GimmeTen.Tests;

public class BreakSessionTests
{
    private const int Width = 1280, Height = 720;

    /// <summary>Plays a break: the clock runs 30 times a second and the camera sends what the person does.</summary>
    private sealed class Stage
    {
        public readonly BreakSession Session;
        public readonly List<BreakHint> Hints = [];
        public readonly List<int> Counts = [];
        public readonly List<BreakOutcome> Outcomes = [];
        public double Now;
        public double? ReadyAt;
        /// <summary>How many hints there were when the first squat was counted.</summary>
        public int HintsBeforeFirst;

        public Stage(int squats = 10)
        {
            Session = new BreakSession(squats);
            Session.Counted += n => { Counts.Add(n); if (n == 1) HintsBeforeFirst = Hints.Count; };
            Session.Finished += Outcomes.Add;
            Session.BecameReady += () => ReadyAt = Now;
        }

        /// <summary>Time passes and the camera sends nothing.</summary>
        public Stage Wait(double seconds)
        {
            for (double end = Now + seconds; Now < end;) Step();
            return this;
        }

        public Stage Watch(IEnumerable<HeadFrame> frames)
        {
            double start = Now;
            foreach (var f in frames)
            {
                while (Now < start + f.Seconds) Step();
                Session.See(new HeadSample(Now, f.CenterY is { } y ? new FaceBox(600, y - f.FaceHeight / 2, f.FaceHeight, f.FaceHeight) : null, Width, Height));
            }
            return this;
        }

        public Stage Nobody(double seconds) => Watch(new Person { Missed = 1 }.Moves(seconds, _ => 0));

        private void Step()
        {
            Now += 1 / 30.0;
            Session.Tick(Now);
            if (Hints.LastOrDefault((BreakHint)(-1)) != Session.Hint) Hints.Add(Session.Hint);
        }
    }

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
        var stage = new Stage(3).Watch(new Person { Face = 100, StandingAt = 460 }.Moves(14, Squats(depth: 1.9, start: 3, count: 3)));

        Assert.Equal(BreakHint.TiltDown, stage.Hints[1]);
        Assert.Null(stage.ReadyAt);
        Assert.Equal([1, 2, 3], stage.Counts);
        Assert.Equal([BreakOutcome.Completed], stage.Outcomes);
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
    public void A_room_that_is_too_small_gets_the_way_out_too()
    {
        var stage = new Stage().Watch(new Person { Face = 200, StandingAt = 420 }.Moves(32, _ => 0));

        Assert.True(stage.Session.OffersCountdown);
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
    public void A_camera_that_sends_nothing_is_given_up()
    {
        var stage = new Stage().Wait(9);
        Assert.Equal(BreakPhase.Starting, stage.Session.Phase);

        stage.Wait(2);

        Assert.Equal(CameraProblem.Failed, stage.Session.Problem);
        Assert.Equal(BreakPhase.Countdown, stage.Session.Phase);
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
