using System.Media;

namespace GimmeTen.Services;

public sealed class Sounds(Func<bool> on)
{
    private SoundPlayer? _playing; // kept alive while it plays

    public void Count(int number, int total) => Play(() => Tone.Count(number, total));
    public void Ready() => Play(Tone.Ready);
    public void Done() => Play(Tone.Done);

    private void Play(Func<byte[]> sound)
    {
        if (!on()) return;
        try
        {
            _playing = new SoundPlayer(new MemoryStream(sound()));
            _playing.Play();
        }
        catch (Exception ex) { Log.Write("Sound: " + ex.Message); } // no speakers, no sound
    }
}
