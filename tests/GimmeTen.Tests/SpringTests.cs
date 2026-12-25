namespace GimmeTen.Tests;

public class SpringTests
{
    private const double Frame = 1.0 / 60;

    private static void Run(Spring s, double seconds, double frame = Frame)
    {
        for (double t = 0; t < seconds; t += frame) s.Step(frame);
    }

    [Fact]
    public void New_spring_is_at_rest_on_its_value()
    {
        var s = new Spring(120);

        Assert.Equal(120, s.Value);
        Assert.Equal(120, s.Target);
        Assert.True(s.Settled);
    }

    [Theory]
    [InlineData(100, 400)]
    [InlineData(400, 100)]
    public void Reaches_a_new_target_and_settles(double from, double to)
    {
        var s = new Spring(from) { Target = to };
        Assert.False(s.Settled);

        Run(s, seconds: 2);

        Assert.True(s.Settled);
        Assert.Equal(to, s.Value, tolerance: 0.05);
    }

    [Fact]
    public void Default_spring_overshoots_only_slightly()
    {
        var s = new Spring(0) { Target = 100 };
        double max = 0;
        for (int i = 0; i < 120; i++) { s.Step(Frame); max = Math.Max(max, s.Value); }

        Assert.InRange(max, 100, 110);
    }

    [Fact]
    public void A_long_stall_between_frames_does_not_make_it_unstable()
    {
        var s = new Spring(0) { Target = 100 };

        s.Step(3);

        Assert.Equal(100, s.Value, tolerance: 0.05);
    }

    [Fact]
    public void Frame_rate_barely_changes_the_motion()
    {
        var at60 = new Spring(0) { Target = 100 };
        var at144 = new Spring(0) { Target = 100 };

        for (int i = 0; i < 15; i++) at60.Step(1.0 / 60);   // 0.25 s
        for (int i = 0; i < 36; i++) at144.Step(1.0 / 144); // 0.25 s

        Assert.Equal(at60.Value, at144.Value, tolerance: 1.5);
    }

    [Fact]
    public void Retargeting_mid_way_keeps_position_and_velocity()
    {
        var s = new Spring(0) { Target = 100 };
        Run(s, seconds: 0.1);
        var (value, velocity) = (s.Value, s.Velocity);

        s.Target = 0;

        Assert.Equal(value, s.Value);
        Assert.Equal(velocity, s.Velocity);
        Assert.True(velocity > 0);
    }

    [Fact]
    public void Snap_jumps_to_the_target_and_stops()
    {
        var s = new Spring(0) { Target = 100 };
        Run(s, seconds: 0.1);

        s.Snap();

        Assert.Equal(100, s.Value);
        Assert.Equal(0, s.Velocity);
        Assert.True(s.Settled);
    }
}

public class SlideTests
{
    private const double Frame = 1.0 / 60;

    private static double SecondsUntil(Slide slide, Func<Slide, bool> reached, Action<double>? everyFrame = null)
    {
        double seconds = 0;
        while (!reached(slide) && seconds < 5)
        {
            slide.Step(Frame);
            seconds += Frame;
            everyFrame?.Invoke(slide.Y);
        }
        return seconds;
    }

    [Theory]
    [InlineData(768)]
    [InlineData(1080)]
    [InlineData(2160)]
    public void Comes_down_within_a_second_and_stays_there(int height)
    {
        var slide = new Slide(height);
        double last = slide.Y;
        Assert.Equal(-height, last);

        Assert.InRange(SecondsUntil(slide, s => s.IsDown, y => { Assert.True(y >= last); last = y; }), 0.3, 1);

        for (int i = 0; i < 120; i++) { slide.Step(Frame); Assert.Equal(0, slide.Y); }
    }

    [Fact]
    public void Goes_up_and_out_of_sight()
    {
        var slide = new Slide(1080);
        SecondsUntil(slide, s => s.IsDown);
        Assert.False(slide.IsUp);

        slide.GoUp();

        Assert.InRange(SecondsUntil(slide, s => s.IsUp), 0.3, 1.2);
        Assert.True(slide.Y <= -1080);
    }

    [Fact]
    public void Turns_around_without_a_jump_when_it_is_skipped_on_the_way_down()
    {
        var slide = new Slide(1080);
        for (int i = 0; i < 12; i++) slide.Step(Frame);
        double last = slide.Y;
        Assert.InRange(last, -1000, -100);

        slide.GoUp();

        Assert.InRange(SecondsUntil(slide, s => s.IsUp, y => { Assert.InRange(Math.Abs(y - last), 0, 90); last = y; }), 0.2, 1.2);
        Assert.False(slide.IsDown);
    }
}
