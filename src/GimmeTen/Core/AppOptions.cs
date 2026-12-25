namespace GimmeTen;

/// <summary>What happens instead of opening the camera when the app is started with --no-camera.</summary>
public enum FakeCamera
{
    /// <summary>Plays recorded squats.</summary>
    Squats,
    /// <summary>A camera that works but never sees a face.</summary>
    Nobody,
    /// <summary>The same with a black picture, as if the lens were covered.</summary>
    Dark,
    /// <summary>A camera that starts but never sends a picture.</summary>
    Silent,
    Busy, Denied, Missing,
}

/// <summary>Command line switches. They are for development; people who use the app never need them.</summary>
public sealed record AppOptions
{
    /// <summary>One break after a few seconds, with three squats. The cover leaves by itself after 90 seconds at the latest.</summary>
    public bool Demo { get; init; }
    /// <summary>Set: the camera is never opened, whatever else happens.</summary>
    public FakeCamera? NoCamera { get; init; }
    /// <summary>Opens the window for trying out the camera.</summary>
    public bool CameraCheck { get; init; }
    /// <summary>Leaves the speakers alone: no sounds, and whatever others play goes on during a break.</summary>
    public bool Mute { get; init; }
    /// <summary>Freezes the app in the middle of a break, to see that the cover goes away anyway.</summary>
    public bool Hang { get; init; }
    /// <summary>From the middle of a break on, something goes wrong in every frame. The cover has to go away then too.</summary>
    public bool Fail { get; init; }
    /// <summary>As if animations were turned off in Windows.</summary>
    public bool NoAnimations { get; init; }
    /// <summary>As if the two halves of the screen were two screens.</summary>
    public bool TwoScreens { get; init; }
    /// <summary>Keeps settings, statistics and the log in this folder instead of the usual one.</summary>
    public string? DataFolder { get; init; }
    /// <summary>
    /// Not for development: this is how the app starts itself again after it hung. It holds the id of the process that is about to end.
    /// </summary>
    public int? After { get; init; }
    public IReadOnlyList<string> Unknown { get; init; } = [];

    public static AppOptions Parse(IReadOnlyList<string> args)
    {
        var options = new AppOptions();
        var unknown = new List<string>();
        for (int i = 0; i < args.Count; i++)
        {
            string[] parts = args[i].Split('=', 2);
            string name = parts[0].ToLowerInvariant();
            string? value = parts.Length > 1 ? parts[1] : null;
            switch (name)
            {
                case "--demo": options = options with { Demo = true }; break;
                case "--camera-check": options = options with { CameraCheck = true }; break;
                case "--mute": options = options with { Mute = true }; break;
                case "--hang": options = options with { Hang = true }; break;
                case "--fail": options = options with { Fail = true }; break;
                case "--no-animations": options = options with { NoAnimations = true }; break;
                case "--two-screens": options = options with { TwoScreens = true }; break;
                case "--no-camera":
                    // A typo must never end in opening the camera.
                    if (!Enum.TryParse(value ?? nameof(FakeCamera.Squats), ignoreCase: true, out FakeCamera fake)) unknown.Add(args[i]);
                    options = options with { NoCamera = fake };
                    break;
                case "--data" when (value ?? args.ElementAtOrDefault(i + 1)) is { Length: > 0 } folder:
                    if (value == null) i++;
                    options = options with { DataFolder = folder };
                    break;
                case "--after" when int.TryParse(value, out int process): options = options with { After = process }; break;
                default: unknown.Add(args[i]); break;
            }
        }
        return options with { Unknown = unknown };
    }
}
