namespace GimmeTen;

/// <summary>What the computer is being used for right now, looked at once a second.</summary>
/// <param name="Now">Time that also runs while the computer sleeps.</param>
/// <param name="Idle">Since the last touch of the mouse or the keyboard.</param>
/// <param name="Locked">Or the screen is off. Either way there is nothing to see on it, and nobody works.</param>
/// <param name="Busy">A call, or something that fills the screen.</param>
/// <param name="Watching">A video is playing somewhere.</param>
public readonly record struct Activity(TimeSpan Now, TimeSpan Idle, bool Locked, bool Busy, bool Watching = false);

public enum SchedulerAction { None, ShowCard, HideCard, StartBreak }

public enum SchedulerState { Counting, Waiting, Card, OnBreak, Paused }

/// <summary>
/// Decides when it is time for a break. It counts the time spent at the computer; five minutes away from it are a break
/// too. Knows nothing about Windows: it is told what is going on once a second and answers with what to do.
/// </summary>
public sealed class BreakScheduler(TimeSpan interval, bool allowPostpone)
{
    /// <summary>Five minutes away from the computer: that was a break already.</summary>
    public static readonly TimeSpan NaturalBreak = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan CardTime = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan PostponeTime = TimeSpan.FromMinutes(5);
    /// <summary>After a call or a film, before the card may come.</summary>
    public static readonly TimeSpan AfterBusy = TimeSpan.FromMinutes(1);
    /// <summary>
    /// Nobody has touched anything for this long: maybe nobody is there. The cover and the camera wait for the next touch,
    /// and if it doesn't come it was a natural break.
    /// </summary>
    public static readonly TimeSpan MaybeAway = TimeSpan.FromMinutes(2);
    /// <summary>Longer than that nobody watches without touching anything. The video just goes on.</summary>
    public static readonly TimeSpan LongestVideo = TimeSpan.FromHours(3);
    /// <summary>A gap this long between two looks means that the computer was asleep.</summary>
    private static readonly TimeSpan Slept = TimeSpan.FromMinutes(1);

    private TimeSpan _interval = interval;
    private TimeSpan _left = interval;      // time at the computer until the break
    private TimeSpan? _last, _lastBusy, _lastWatched, _pausedUntil;
    private TimeSpan _away;                 // locked or asleep, without a stop
    private TimeSpan _cardEnds, _afterBusy;
    private bool _postponed, _busy;

    public SchedulerState State { get; private set; } = SchedulerState.Counting;

    /// <summary>Nobody has been at the computer for so long that the time starts over.</summary>
    public bool IsAway { get; private set; }

    /// <summary>Until the cover comes down, if nothing gets in the way.</summary>
    public TimeSpan Left => State switch
    {
        SchedulerState.Card => Max(_cardEnds - (_last ?? default), TimeSpan.Zero),
        SchedulerState.Waiting => _left + _afterBusy,
        _ => _left,
    };
    public TimeSpan PauseLeft => _pausedUntil is { } until ? Max(until - (_last ?? default), TimeSpan.Zero) : TimeSpan.Zero;
    public TimeSpan Interval => _interval;

    /// <summary>Whether "In 5 minutes" is on offer. Once per break.</summary>
    public bool CanPostpone => AllowPostpone && !_postponed && State == SchedulerState.Card;
    public bool AllowPostpone { get; set; } = allowPostpone;

    public SchedulerAction Look(Activity a)
    {
        var passed = _last is { } last ? Max(a.Now - last, TimeSpan.Zero) : TimeSpan.Zero;
        (_last, IsAway) = (a.Now, false);
        if (State == SchedulerState.OnBreak) return SchedulerAction.None;

        if (_pausedUntil is { } until)
        {
            if (a.Now < until) return SchedulerAction.None;
            _pausedUntil = null;
            StartOver();
            return SchedulerAction.None;
        }

        if (_busy && !a.Busy) _lastBusy = a.Now;
        _busy = a.Busy;
        if (a.Watching && a.Idle < LongestVideo) _lastWatched = a.Now;

        bool asleep = passed > Slept;
        _away = a.Locked || asleep ? _away + passed : TimeSpan.Zero;
        // Nobody touches anything during a film or while listening in a call, but they are still sitting there.
        var idle = a.Busy ? TimeSpan.Zero : _lastBusy is { } busy ? Min(a.Idle, a.Now - busy) : a.Idle;
        // The same with a video in a window. But that one may also be playing in an empty room, so the break waits for a touch.
        var gone = _lastWatched is { } watched ? Min(idle, a.Now - watched) : idle;
        IsAway = _away >= NaturalBreak || gone >= NaturalBreak;
        if (IsAway)
        {
            bool card = State == SchedulerState.Card;
            StartOver();
            return card ? SchedulerAction.HideCard : SchedulerAction.None;
        }

        if (State == SchedulerState.Card)
        {
            if (a.Locked || a.Busy || asleep)
            {
                _left = CardTime; // it comes back with its full time
                State = SchedulerState.Waiting;
                return SchedulerAction.HideCard;
            }
            if (a.Now < _cardEnds) return SchedulerAction.None;
            State = SchedulerState.OnBreak;
            return SchedulerAction.StartBreak;
        }

        if (!a.Locked && !asleep) _left -= passed;
        if (_left > CardTime) { State = SchedulerState.Counting; return SchedulerAction.None; }

        _left = CardTime;
        bool held = a.Locked || a.Busy || idle >= MaybeAway; // nobody knows for how long
        _afterBusy = !held && _lastBusy is { } ended ? Max(ended + AfterBusy - a.Now, TimeSpan.Zero) : TimeSpan.Zero;
        if (held || _afterBusy > TimeSpan.Zero) { State = SchedulerState.Waiting; return SchedulerAction.None; }
        State = SchedulerState.Card;
        _cardEnds = a.Now + CardTime;
        return SchedulerAction.ShowCard;
    }

    /// <summary>"Start now", from the card or the menu. Also works while paused.</summary>
    public bool StartNow()
    {
        if (State == SchedulerState.OnBreak) return false;
        State = SchedulerState.OnBreak;
        return true;
    }

    /// <summary>"In 5 minutes".</summary>
    public bool Postpone()
    {
        if (!CanPostpone) return false;
        _postponed = true;
        _left = PostponeTime;
        State = SchedulerState.Counting;
        return true;
    }

    /// <summary>However the break ended, the next one is a full interval away.</summary>
    public void BreakEnded() => StartOver();

    /// <param name="time">From now. Zero ends a pause.</param>
    /// <param name="now">On the same clock as <see cref="Activity.Now"/>.</param>
    public void Pause(TimeSpan time, TimeSpan now)
    {
        _last = now;
        _pausedUntil = time > TimeSpan.Zero ? now + time : null;
        if (State != SchedulerState.OnBreak) StartOver();
    }

    /// <summary>Time already spent at the computer still counts, but there is always a card first.</summary>
    public void SetInterval(TimeSpan value)
    {
        if (value == _interval) return;
        if (!_postponed) _left = Max(_left + value - _interval, CardTime);
        _interval = value;
    }

    private void StartOver()
    {
        (_left, _postponed, _away) = (_interval, false, TimeSpan.Zero);
        State = _pausedUntil != null ? SchedulerState.Paused : SchedulerState.Counting;
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;
}
