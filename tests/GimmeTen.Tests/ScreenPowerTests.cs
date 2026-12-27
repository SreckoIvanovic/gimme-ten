using System.Runtime.InteropServices;
using GimmeTen.Services;

namespace GimmeTen.Tests;

public class ScreenPowerTests
{
    /// <summary>What Windows would say. The real screen stays as it is.</summary>
    private static void Say(ScreenPower screen, uint value, Guid? what = null, uint type = 0x8013)
    {
        IntPtr memory = Marshal.AllocHGlobal(64);
        try
        {
            Marshal.StructureToPtr(new ScreenPower.PowerSetting { Id = what ?? ScreenPower.SessionDisplayStatus, Length = 4, Value = value }, memory, false);
            Assert.Equal(0u, screen.OnChange(IntPtr.Zero, type, memory));
        }
        finally { Marshal.FreeHGlobal(memory); }
    }

    private static ScreenPower Known()
    {
        var screen = new ScreenPower();
        Assert.True(SpinWait.SpinUntil(() => screen.IsKnown, TimeSpan.FromSeconds(5)), "Windows did not say whether the screen is on.");
        return screen;
    }

    [Fact]
    public void Tells_once_when_the_screen_goes_dark()
    {
        using var screen = Known();
        int dark = 0;
        screen.TurnedOff += () => dark++;
        Say(screen, 1);
        Say(screen, 2); // dimmed, somebody may still be reading
        Assert.Equal(0, dark);

        Say(screen, 0);
        Say(screen, 0);
        Assert.Equal(1, dark);

        Say(screen, 1);
        Assert.False(screen.IsOff);
        Say(screen, 0);
        Assert.Equal(2, dark);
    }

    [Fact]
    public void Other_news_are_not_about_the_screen()
    {
        using var screen = Known();
        Say(screen, 1);
        int dark = 0;
        screen.TurnedOff += () => dark++;

        Say(screen, 0, what: Guid.NewGuid());
        Say(screen, 0, type: 4);

        Assert.Equal(0, dark);
        Assert.False(screen.IsOff);
    }

    [Theory]
    [InlineData(-3600, true)]
    [InlineData(-2, true)] // whoever closes the lid has just touched something
    [InlineData(0.5, true)]
    [InlineData(3, false)]
    public void Whoever_touches_something_later_has_turned_it_on_again(double touched, bool off) =>
        Assert.Equal(off, ScreenPower.StaysOff(TimeSpan.FromHours(5), TimeSpan.FromHours(5) + TimeSpan.FromSeconds(touched)));
}
