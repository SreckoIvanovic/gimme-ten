namespace GimmeTen.Tests;

public class ToneTests
{
    private static short[] Samples(byte[] wav) => [.. Enumerable.Range(0, (wav.Length - 44) / 2).Select(i => BitConverter.ToInt16(wav, 44 + i * 2))];

    [Theory]
    [InlineData("ready")]
    [InlineData("done")]
    [InlineData("1 of 10")]
    [InlineData("20 of 20")]
    [InlineData("1 of 1")]
    public void Sounds_are_valid_and_neither_crackle_nor_click(string sound)
    {
        // By name: sounds that begin alike are the same test to xUnit, and it leaves out all but one of them.
        byte[] wav = sound switch
        {
            "ready" => Tone.Ready(),
            "done" => Tone.Done(),
            _ => sound.Split(" of ") is [var number, var total] ? Tone.Count(int.Parse(number), int.Parse(total)) : throw new ArgumentException(sound),
        };
        Assert.Equal("RIFF"u8.ToArray(), wav[..4]);
        Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
        Assert.Equal(wav.Length - 44, BitConverter.ToInt32(wav, 40));

        var samples = Samples(wav);
        Assert.InRange(samples.Max(s => Math.Abs((int)s)), 6000, 32000); // loud enough, not cut off
        Assert.InRange(Math.Abs((int)samples[0]), 0, 50);                // starts and ends in silence
        Assert.InRange(Math.Abs((int)samples[^1]), 0, 50);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(20)]
    public void The_notes_climb_two_octaves(int total)
    {
        var notes = Enumerable.Range(1, total).Select(n => Tone.Step((int)Math.Round(10.0 * (n - 1) / (total - 1)))).ToList();

        Assert.Equal(notes.Order(), notes);
        Assert.Equal(4, notes[^1] / notes[0], precision: 6);
    }
}
