using Windows.Media.Control;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace GimmeTen.Services;

/// <summary>A video that is playing when the cover comes down waits until the break is over, so that nobody misses a part of it.</summary>
/// <param name="players">Those of all programs, the same ones that Windows shows next to the volume.</param>
internal sealed class Videos(Func<Task<IEnumerable<Videos.IPlayer>>> players)
{
    internal interface IPlayer
    {
        bool IsPlaying { get; }
        bool IsPaused { get; }
        Task Pause();
        Task GoOn();
    }

    private static readonly Task<List<IPlayer>> None = Task.FromResult(new List<IPlayer>());
    private Task<List<IPlayer>> _paused = None;

    public Videos() : this(Real) { }

    /// <summary>Nobody has to wait for it, and the break comes down whether it works or not.</summary>
    public Task Pause() => _paused = Task.Run(async () =>
    {
        List<IPlayer> paused = [];
        await Try(async () =>
        {
            foreach (var player in (await players()).Where(p => p.IsPlaying))
                await Try(async () => { await player.Pause(); paused.Add(player); });
        });
        if (paused.Count > 0) Log.Write("Paused the video");
        return paused;
    });

    /// <summary>Only what was paused above, and only if it still is.</summary>
    public async Task GoOn()
    {
        foreach (var player in await Interlocked.Exchange(ref _paused, None))
            await Try(async () => { if (player.IsPaused) await player.GoOn(); });
    }

    /// <summary>Whoever comes back later starts it again.</summary>
    public void LeavePaused() => _paused = None;

    private static async Task Try(Func<Task> what)
    {
        try { await what(); }
        catch (Exception ex) { Log.Write("Videos: " + ex.Message); }
    }

    private static async Task<IEnumerable<IPlayer>> Real() =>
        (await GlobalSystemMediaTransportControlsSessionManager.RequestAsync()).GetSessions().Select(s => new Player(s));

    private sealed class Player(GlobalSystemMediaTransportControlsSession session) : IPlayer
    {
        public bool IsPlaying => session.GetPlaybackInfo().PlaybackStatus == Status.Playing;
        public bool IsPaused => session.GetPlaybackInfo().PlaybackStatus == Status.Paused;
        public async Task Pause() => await session.TryPauseAsync();
        public async Task GoOn() => await session.TryPlayAsync();
    }
}
