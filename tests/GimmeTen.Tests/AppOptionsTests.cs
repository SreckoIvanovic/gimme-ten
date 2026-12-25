namespace GimmeTen.Tests;

public class AppOptionsTests
{
    [Fact]
    public void Nothing_given_is_the_normal_app()
    {
        var o = AppOptions.Parse([]);

        Assert.False(o.Demo);
        Assert.Null(o.NoCamera);
        Assert.Null(o.DataFolder);
        Assert.Empty(o.Unknown);
    }

    [Fact]
    public void Everything_given()
    {
        var o = AppOptions.Parse(["--demo", "--no-camera=busy", "--mute", "--hang", "--fail", "--no-animations", "--two-screens", "--camera-check", "--data", @"C:\some folder"]);

        Assert.True(o.Demo && o.Mute && o.Hang && o.Fail && o.NoAnimations && o.TwoScreens && o.CameraCheck);
        Assert.Equal(FakeCamera.Busy, o.NoCamera);
        Assert.Equal(@"C:\some folder", o.DataFolder);
        Assert.Empty(o.Unknown);
    }

    [Fact]
    public void Started_again_after_it_hung() => Assert.Equal(1234, AppOptions.Parse(["--mute", "--after=1234"]).After);

    [Fact]
    public void No_camera_plays_squats_by_default() => Assert.Equal(FakeCamera.Squats, AppOptions.Parse(["--no-camera"]).NoCamera);

    [Theory]
    [InlineData("--no-camera=bsuy")]
    [InlineData("--no-camera=")]
    public void A_typo_after_no_camera_still_means_no_camera(string arg)
    {
        var o = AppOptions.Parse([arg]);

        Assert.NotNull(o.NoCamera);
        Assert.Equal([arg], o.Unknown);
    }

    [Theory]
    [InlineData("--nocamera")]
    [InlineData("demo")]
    [InlineData("--data")]
    [InlineData("--after")]
    [InlineData("--after=now")]
    public void Unknown_switches_are_reported(string arg) => Assert.Equal([arg], AppOptions.Parse([arg]).Unknown);
}
