using GimmeTen.Camera;

namespace GimmeTen;

/// <summary>Everything the app says during a break, in one place.</summary>
internal static class Texts
{
    private static readonly string[] Words =
        ["Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen", "Twenty"];

    /// <summary>"Ten squats"</summary>
    public static string Squats(int count) => $"{(count < Words.Length ? Words[count] : count)} {(count == 1 ? "squat" : "squats")}";

    public static string Card(int squats, int seconds) => $"{Squats(squats)} in {seconds} {(seconds == 1 ? "second" : "seconds")}";

    public static string Hint(BreakHint hint) => hint switch
    {
        BreakHint.StandUp => "Stand up and step back until your head fits the frame",
        BreakHint.NoFace => "I can't see your face. Step back, tilt the screen or turn on a light",
        BreakHint.StepBack => "A bit farther back, your squat won't fit",
        BreakHint.TiltUp => "Tilt the screen up a little, your head won't fit",
        BreakHint.TiltDown => "Tilt the screen down a little, your squat won't fit",
        BreakHint.StandStill => "Stand still for a moment",
        BreakHint.Ready => "Ready. Squat!",
        BreakHint.Deeper => "A little deeper",
        BreakHint.LastOne => "Last one",
        _ => "",
    };

    public static string OnYourHonor(int squats) => $"Do {Squats(squats).ToLowerInvariant()} on your honor";

    public static string Why(CameraProblem? problem) => problem switch
    {
        CameraProblem.Busy => "Another app is using the camera.",
        CameraProblem.Denied => "Windows doesn't let Gimme Ten use the camera.",
        CameraProblem.Missing => "There is no camera.",
        CameraProblem.Failed => "The camera doesn't respond.",
        _ => "Without the camera this time.",
    };

    public const string TryDone = "Done. That's how it works";

    // ---- outside of a break --------------------------------------------------------------------------------------

    /// <param name="reason">What the break is waiting for, from <c>BusyDetector</c>.</param>
    /// <param name="pausedUntil">Local time.</param>
    public static string Status(SchedulerState state, TimeSpan left, string? reason, DateTime pausedUntil, DateTime now) => state switch
    {
        SchedulerState.OnBreak => "On a break",
        SchedulerState.Paused => "Paused until " + (pausedUntil.Date == now.Date ? "" : "tomorrow, ") + pausedUntil.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
        SchedulerState.Waiting => reason is null ? "The break is waiting for you" : $"The break is waiting: {reason}",
        _ when left < TimeSpan.FromSeconds(59.5) => "Next break in less than a minute",
        _ => $"Next break in {Math.Round(left.TotalMinutes):0} min",
    };

    public static string Today(DayStats day) => day.Breaks == 0 ? "No breaks yet today"
        : $"{day.Breaks} {(day.Breaks == 1 ? "break" : "breaks")} and {day.Squats} squats today";

    public static string Done(int today) => today <= 1 ? "Done. That's the first one today" : $"Done. That's {today} today";
}
