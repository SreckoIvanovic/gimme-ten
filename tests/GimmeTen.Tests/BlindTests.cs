namespace GimmeTen.Tests;

public class DaylightTests
{
    private static IEnumerable<Daylight> AllDay => Enumerable.Range(0, 24 * 60).Select(m => Daylight.At(TimeOnly.MinValue.AddMinutes(m)));

    internal static double Luminance(Rgb c)
    {
        double Linear(byte v) => v / 255.0 is var x && x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    internal static double Contrast(Rgb a, Rgb b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    [Fact]
    public void Can_be_read_at_every_minute_of_the_day()
    {
        Rgb slat = new(0x21, 0x31, 0x37), letters = new(0x14, 0x19, 0x1B);
        Assert.All(AllDay, light =>
        {
            Assert.True(Contrast(light.Low, slat) > 6);
            Assert.True(Contrast(light.High, slat) > 6);
            Assert.True(Contrast(light.Middle, letters) > 7);
        });
    }

    [Fact]
    public void Changes_so_slowly_that_nobody_sees_it()
    {
        var day = AllDay.ToList();
        for (int i = 0; i < day.Count; i++)
        {
            var (a, b) = (day[i].Low, day[(i + 1) % day.Count].Low);
            Assert.InRange(Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B))), 0, 3);
        }
    }

    [Fact]
    public void Is_blue_at_night_white_at_noon_and_orange_in_the_evening()
    {
        Rgb night = Daylight.At(new(2, 0)).Middle, noon = Daylight.At(new(13, 0)).Middle, evening = Daylight.At(new(19, 30)).Middle;

        Assert.True(night.B > night.R + 20);
        Assert.InRange(noon.R - noon.B, 0, 45);
        Assert.True(evening.R > evening.B + 80);
    }
}

public class BlindGridTests
{
    [Theory]
    [InlineData(68, 76)]
    [InlineData(34, 38)]
    [InlineData(24, 27)]
    [InlineData(12, 14)]
    public void A_slat_lets_light_through_its_slot_and_nowhere_else(int pitch, int gap)
    {
        var pixels = new BlindGrid(1920, 1080, pitch, gap, 986).Paint(new Rgb(0x1C, 0x29, 0x2E));
        string Row(int y) => string.Concat(Enumerable.Range(0, gap).Select(x => pixels[(y * gap + x) * 4 + 3] switch { 0 => ' ', 255 => '#', _ => '+' }));

        string slot = Row((int)(pitch * 0.825));
        Assert.Equal(slot, string.Concat(slot.Reverse()));
        Assert.Matches("^#+[+]? +[+]?#+$", slot);
        Assert.InRange(slot.Count(c => c == ' '), 0.65 * gap, 0.8 * gap);
        Assert.All(Enumerable.Range(0, pitch).Where(y => y < 0.65 * pitch), y => Assert.Equal(new string('#', gap), Row(y)));
    }

    /// <summary>In a contrast theme a number is made of thick bars, and the slats have exactly the colour they are given.</summary>
    [Theory]
    [InlineData(34, 38)]
    [InlineData(12, 14)]
    public void With_bars_the_light_is_thick_and_the_slats_have_no_shade(int pitch, int gap)
    {
        var pixels = (new BlindGrid(1920, 1080, pitch, gap, 986) { Bars = true }).Paint(new Rgb(0xFF, 0xFA, 0xEF));
        var rows = pixels.Chunk(4).Chunk(gap).ToList();

        Assert.All(rows, row => Assert.All(row, pixel => Assert.Equal(row[0], pixel)));
        Assert.InRange(rows.Count(row => row[0][3] == 0), 0.6 * pitch, 0.8 * pitch);
        Assert.All(rows.Where(row => row[0][3] == 255), row => Assert.Equal([0xEF, 0xFA, 0xFF, 255], row[0]));
    }

    [Fact]
    public void The_lowest_slat_stands_on_the_rail()
    {
        var grid = new BlindGrid(1920, 1080, 34, 38, 986);

        Assert.Equal(grid.Floor, grid.Top + grid.Rows * grid.Pitch);
        Assert.InRange(grid.Top, -33, 0);
        Assert.InRange(grid.Left, -37, 0);
        Assert.InRange(Math.Abs(grid.Left + (grid.Left + grid.Columns * grid.Gap - grid.Width)), 0, 1); // the same on both sides
    }
}

public class SlotLightTests
{
    private static readonly Stencil Block = new([.. Enumerable.Repeat((byte)255, 100)], 10, 10);

    private static string[] Lit(SlotLight light) =>
        [.. Enumerable.Range(0, light.Rows).Select(r => string.Concat(Enumerable.Range(0, light.Columns).Select(c => light[r, c] > 0.5 ? '#' : '.')))];

    [Fact]
    public void A_number_stands_on_the_rail_and_squats_with_its_feet_on_the_ground()
    {
        var light = new SlotLight(6, 5);
        light.Shine(Block, 2.5, high: 4, wide: 3, light: 1);
        Assert.Equal([".....", ".....", ".###.", ".###.", ".###.", ".###."], Lit(light));

        light.Clear();
        light.Shine(Block, 2.5, high: 2, wide: 5, light: 1);
        Assert.Equal([".....", ".....", ".....", ".....", "#####", "#####"], Lit(light));
    }

    [Fact]
    public void In_parts_everything_stays_where_it_is_and_gets_sharper()
    {
        var light = new SlotLight(3, 5, parts: 4);
        light.Shine(Block, 2.5, high: 2, wide: 2.5, light: 1);
        Assert.Equal(["....................", ".....##########.....", ".....##########....."], Lit(light));

        light.Clear();
        light.Surround(new Cells(Row: 1, Column: 2, Rows: 1, Columns: 1), 1);
        Assert.Equal(["....############....", "....####....####....", "....############...."], Lit(light));
    }

    /// <summary>Parts of slots are hardly larger than the pixels of the shape behind them.</summary>
    [Fact]
    public void An_even_shape_gets_even_light()
    {
        var half = new Stencil([.. Enumerable.Repeat((byte)128, 100 * 100)], 100, 100);

        var covered = Enumerable.Range(0, 80).Select(i => half.Covers(i / 80.0, 0.2, (i + 1) / 80.0, 0.3)).ToList();

        Assert.All(covered, c => Assert.Equal(0.502, c, 3));
        Assert.Equal(0.251, half.Covers(-0.1, 0.2, 0.1, 0.3), 3); // one half of it is next to the shape
    }

    [Fact]
    public void Light_goes_all_around_a_picture_even_at_the_edge()
    {
        var light = new SlotLight(5, 6);
        light.Surround(new Cells(Row: 0, Column: 1, Rows: 3, Columns: 3), 1);

        Assert.Equal(["#...#.", "#...#.", "#...#.", "#####.", "......"], Lit(light));
    }

    [Fact]
    public void The_slots_open_from_the_top()
    {
        var light = new SlotLight(40, 1);
        light.Open(0, 1);
        Assert.DoesNotContain("#", Lit(light));

        light.Open(0.5, 1);
        Assert.Equal("#", Lit(light)[0]);
        Assert.Equal(".", Lit(light)[^1]);

        light.Open(1, 1);
        Assert.All(Lit(light), row => Assert.Equal("#", row));
    }

    [Fact]
    public void Two_lights_are_never_more_than_one()
    {
        var light = new SlotLight(3, 3);
        light.Open(1, 0.6);
        light.Shine(Block, 1.5, 3, 3, 0.9);

        Assert.Equal(1, light[1, 1]);
    }
}

public class BlindLayoutTests
{
    [Theory]
    [MemberData(nameof(LookTests.Screens), MemberType = typeof(LookTests))]
    public void Nothing_overlaps_and_the_number_is_big(int width, int height, double _)
    {
        foreach (double text in new[] { 1, 1.5, 2.25 })
        {
            var layout = BlindLayout.For(width, height, text);
            var (grid, picture, words) = (layout.Grid, layout.Picture, layout.Words);
            double numberLeft = grid.Left + (layout.NumberMiddle - layout.NumberWide / 2) * grid.Gap, numberTop = grid.Floor - layout.NumberHigh * grid.Pitch;
            int left = grid.Left + picture.Column * grid.Gap, right = left + picture.Columns * grid.Gap, top = grid.Top + picture.Row * grid.Pitch;

            Assert.InRange(left, 0.02 * width, 0.25 * width);
            Assert.InRange(top, 0, height / 2);
            Assert.InRange(right, left, words.X + words.Width);
            Assert.InRange(words.X + words.Width, left, width);
            Assert.InRange(numberLeft + layout.NumberWide * grid.Gap, 0, width);
            if (height > width) Assert.True(numberTop >= words.Y + words.Height - 1);
            else Assert.True(numberLeft > words.X + words.Width + 1.5 * grid.Gap);
            Assert.InRange(layout.NumberHigh * grid.Pitch, height / (text > 1 ? 3.5 : 3), height);
            Assert.InRange((double)picture.Columns * grid.Gap / (picture.Rows * grid.Pitch), 1.6, 1.95); // like the picture of a camera
            Assert.True(words.Height > (250 + 80 * (text - 1)) * layout.Scale);
        }
    }

    [Fact]
    public void On_other_screens_the_number_is_in_the_middle() =>
        Assert.Equal(BlindLayout.For(1920, 1080).Grid.Columns / 2.0, BlindLayout.For(1920, 1080).Alone.NumberMiddle);
}
