namespace GimmeTen.Tests;

public class LastTouchTests
{
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    [Fact]
    public void Everything_is_a_touch_until_the_app_moves_the_mouse_itself() => Assert.Equal(S(50), new LastTouch().Of(S(50)));

    [Theory]
    [InlineData(100)]
    [InlineData(99.984)] // the clock of Windows is a little behind
    [InlineData(100.06)]
    public void What_the_app_does_itself_is_not_a_touch(double noted)
    {
        var touch = new LastTouch();

        touch.IsOurs(input: S(40), now: S(100));

        Assert.Equal(S(40), touch.Of(S(noted)));
    }

    [Fact]
    public void A_touch_after_that_is_one()
    {
        var touch = new LastTouch();
        touch.IsOurs(input: S(40), now: S(100));

        Assert.Equal(S(103), touch.Of(S(103)));
    }

    [Fact]
    public void Trying_again_and_again_to_get_the_keyboard_is_not_a_touch_either()
    {
        var touch = new LastTouch();
        for (int i = 0; i < 300; i++) touch.IsOurs(input: i == 0 ? S(40) : S(99 + i), now: S(100 + i));
        Assert.Equal(S(40), touch.Of(S(399)));

        touch.IsOurs(input: S(399.5), now: S(400)); // somebody has come back in between
        Assert.Equal(S(399.5), touch.Of(S(400)));
    }
}
