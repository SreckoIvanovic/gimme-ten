using GimmeTen.Camera;

namespace GimmeTen;

/// <summary>Everything the app says during a break, in one place.</summary>
internal static class Texts
{
    private static readonly string[] Words =
        ["Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen", "Twenty"];

    /// <summary>"Ten squats"</summary>
    public static string Squats(int count) => $"{(count < Words.Length ? Words[count] : count)} {(count == 1 ? "squat" : "squats")}";

    public static string Card(int squats) => $"Time for {Squats(squats).ToLowerInvariant()}";

    public static string CardTime(Scene scene, int seconds) => $"{scene.Begins} in {seconds} {(seconds == 1 ? "second" : "seconds")}";

    /// <summary>What to do now, short enough to be read from two metres.</summary>
    public static string Hint(BreakHint hint) => hint switch
    {
        BreakHint.StandUp => "Stand up and step back",
        BreakHint.NoFace => "Step back or turn on a light",
        BreakHint.StepBack => "A bit farther back",
        BreakHint.TiltUp => "Tilt the screen up a little",
        BreakHint.TiltDown => "Tilt the screen down a little",
        BreakHint.StandStill => "Stand still for a moment",
        BreakHint.Ready => "Ready. Squat!",
        BreakHint.Deeper => "A little deeper",
        BreakHint.LookUp => "Look at the screen",
        BreakHint.LastOne => "Last one",
        _ => "",
    };

    /// <summary>The rest of it, in smaller letters.</summary>
    public static string Reason(BreakHint hint) => hint switch
    {
        BreakHint.StandUp => "The camera has to see your head.",
        BreakHint.NoFace => "The camera can't see your face. Tilting the screen can help too.",
        BreakHint.StepBack => "Your squat doesn't fit in the picture yet.",
        BreakHint.TiltDown => "Your squat doesn't fit in the picture yet. Stepping back can help too.",
        BreakHint.TiltUp => "Your head doesn't fit in the picture yet. Stepping back can help too.",
        BreakHint.LookUp => "The camera loses your face on the way down.",
        _ => "",
    };

    /// <summary>Both of them for those who listen, with a pause in between.</summary>
    public static string Aloud(string hint, string reason) =>
        reason.Length == 0 ? hint : hint + (char.IsPunctuation(hint[^1]) ? " " : ". ") + reason;

    public static string ToGo(int squats) => $"{squats} to go";

    public static string OnYourHonor(int squats) => $"Do {Squats(squats).ToLowerInvariant()} on your honor";

    public static string Why(CameraProblem? problem, Scene scene) => problem switch
    {
        CameraProblem.Busy => "Another app is using the camera.",
        CameraProblem.Denied => "Windows doesn't let Gimme Ten use the camera.",
        CameraProblem.Missing => "There is no camera.",
        CameraProblem.Failed => "The camera doesn't respond.",
        _ => "Without the camera this time.",
    } + " " + scene.Follow;

    /// <summary>The first sentence, and the rest of it for smaller letters.</summary>
    public static (string Hint, string Reason) InTwo(string words) => words.Split(' ', 2) is [var first, var rest] ? (first, rest) : (words, "");

    public const string WithoutCamera = "Do them without the camera";
    public const string CameraSettings = "Open the camera settings";

    public const string TryDone = "Done. That's how it works";

    // ---- outside of a break --------------------------------------------------------------------------------------

    /// <param name="reason">What the break is waiting for, see <c>Busy</c>.</param>
    /// <param name="pausedUntil">Local time.</param>
    public static string Status(SchedulerState state, TimeSpan left, string? reason, DateTime pausedUntil, DateTime now) => state switch
    {
        SchedulerState.OnBreak => "On a break",
        SchedulerState.Paused => "Paused until " + (pausedUntil.Date == now.Date ? "" : "tomorrow, ") + pausedUntil.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
        SchedulerState.Waiting => reason is null ? "The break is waiting for you" : $"The break is waiting: {reason}",
        _ when left < TimeSpan.FromSeconds(59.5) => "Next break in less than a minute",
        _ => $"Next break in {Math.Round(left.TotalMinutes):0} min",
    };

    /// <summary>Right below the status, so "this" is what is written there.</summary>
    public const string NeverWait = "Never wait for this again";
    public static string NeverWaitWhen(string what) => $"Never wait when {what}";

    public static string Today(DayStats day) => day.Breaks == 0 ? "No breaks yet today"
        : $"{day.Breaks} {(day.Breaks == 1 ? "break" : "breaks")} and {day.Squats} squats today";

    public static string Done(int today) => today <= 1 ? "Done. That's the first one today" : $"Done. That's {today} today";
}
