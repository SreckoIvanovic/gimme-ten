using GimmeTen.Services;

namespace GimmeTen.Tests;

// Only with invented players: a test must not pause what somebody is watching.
public class VideosTests
{
    private sealed class Player(bool playing = true) : Videos.IPlayer
    {
        public bool IsPlaying { get; set; } = playing;
        public bool IsPaused { get; set; } = !playing;
        public bool Listens { get; init; } = true;
        public Task Pause() => Turn(playing: false);
        public Task GoOn() => Turn(playing: true);

        private Task Turn(bool playing)
        {
            if (!Listens) throw new InvalidOperationException("it has just been closed");
            (IsPlaying, IsPaused) = (playing, !playing);
            return Task.CompletedTask;
        }
    }

    private static Videos With(params Player[] players) => new(() => Task.FromResult<IEnumerable<Videos.IPlayer>>(players));

    [Fact]
    public async Task What_is_playing_waits_until_the_break_is_over()
    {
        Player video = new(), other = new(playing: false);
        var videos = With(video, other);

        await videos.Pause();
        Assert.False(video.IsPlaying);
        await videos.GoOn();

        Assert.True(video.IsPlaying);
        Assert.False(other.IsPlaying); // it was paused by somebody else
    }

    [Fact]
    public async Task What_somebody_has_stopped_meanwhile_stays_stopped()
    {
        var video = new Player();
        var videos = With(video);

        await videos.Pause();
        video.IsPaused = false;
        await videos.GoOn();

        Assert.False(video.IsPlaying);
    }

    [Fact]
    public async Task A_break_without_a_video_starts_none()
    {
        var video = new Player();
        var videos = With(video);
        await videos.Pause();
        await videos.GoOn();
        await video.Pause(); // by hand, later

        await videos.GoOn();

        Assert.True(video.IsPaused);
    }

    [Fact]
    public async Task For_somebody_who_has_left_it_stays_paused()
    {
        var video = new Player();
        var videos = With(video);

        await videos.Pause();
        videos.LeavePaused();
        await videos.GoOn(); // after the next break

        Assert.True(video.IsPaused);
    }

    [Fact]
    public async Task One_that_does_not_listen_is_no_problem()
    {
        Player deaf = new() { Listens = false }, video = new();
        var videos = With(deaf, video);

        await videos.Pause();
        Assert.True(video.IsPaused);
        await videos.GoOn();
        Assert.True(video.IsPlaying);

        videos = new Videos(() => throw new InvalidOperationException("Windows doesn't say"));
        await videos.Pause();
        await videos.GoOn();
    }
}
