# What happens to a break when the screen changes in the middle of it: another resolution, another scale, and at the end the computer
# is locked. That is about the whole computer and nobody can unlock it again, so it is only for the ones that GitHub tests on.
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Theme = 'Shutter', # or a scene
    [string]$Pictures # a folder for pictures of the screen
)
if (-not $env:CI) { throw 'This would change the resolution and then lock the computer.' }
. "$PSScriptRoot/checks.ps1"
$Exe = Resolve-Path $Exe
Add-Type -Namespace Native -Name Display -MemberDefinition @'
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
public struct Mode
{
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    public short SpecVersion, DriverVersion, Size, DriverExtra;
    public int Fields, X, Y, Orientation, FixedOutput;
    public short Color, Duplex, YResolution, TTOption, Collate;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form;
    public short LogPixels;
    public int Bits, Width, Height, Flags, Frequency, ICMMethod, ICMIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
}
[DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplaySettingsW(string device, int number, ref Mode mode);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int ChangeDisplaySettingsW(ref Mode mode, int flags);
[DllImport("user32.dll")] private static extern bool SystemParametersInfoW(int action, int number, IntPtr nothing, int flags);
[DllImport("user32.dll")] public static extern bool LockWorkStation();
public static bool Resize(int width, int height)
{
    var mode = new Mode { Size = (short)Marshal.SizeOf(typeof(Mode)) };
    for (int i = 0; EnumDisplaySettingsW(null, i, ref mode); i++)
        if (mode.Width == width && mode.Height == height && mode.Bits == 32) return ChangeDisplaySettingsW(ref mode, 0) == 0;
    return false;
}
/// <summary>What the list of scales in Windows does: so many steps up from the one that it recommends.</summary>
public static bool Scale(int steps) { return SystemParametersInfoW(0x009F, steps, IntPtr.Zero, 1); }
'@

function Get-Size { '{0}x{1}' -f [Native.Windows]::GetSystemMetrics(0), [Native.Windows]::GetSystemMetrics(1) }

# Every screen has to have a cover that is exactly as large, and there may be no others.
function Test-Covers($App, [string[]]$Screens = "$(Get-Size) at 0,0") {
    $covers = @()
    $window = [IntPtr]::Zero
    while (($window = [Native.Windows]::FindWindowEx([IntPtr]::Zero, $window, [NullString]::Value, 'Gimme Ten')) -ne [IntPtr]::Zero) {
        $process = 0
        $null = [Native.Windows]::GetWindowThreadProcessId($window, [ref]$process)
        if ($process -ne $App.Id -or -not [Native.Windows]::IsWindowVisible($window)) { continue }
        $area = New-Object Native.Windows+Area
        $null = [Native.Windows]::GetWindowRect($window, [ref]$area)
        $covers += '{0}x{1} at {2},{3}' -f ($area.Right - $area.Left), ($area.Bottom - $area.Top), $area.Left, $area.Top
        $scale = [Native.Windows]::GetDpiForWindow($window) / 96
    }
    "The screen is $(Get-Size), and covered by $(($covers | Sort-Object) -join ' and '), at $('{0:p0}' -f $scale)"
    Assert ("$($covers | Sort-Object)" -eq "$($Screens | Sort-Object)") 'The covers do not fit.'
}

# A break in which something happens after three seconds.
function Invoke-Break([string]$Name, [string]$End, [scriptblock]$Change, [string[]]$Switches = @()) {
    "--- $Name"
    $script:data = New-Folder
    @{ Scene = $Theme; Theme = $Theme } | ConvertTo-Json | Set-Content (Join-Path $data 'settings.json')
    $app = Start-App (@('--demo', '--mute') + $Switches)
    try {
        Wait-Log 'Keyboard taken' 15
        Wait-Seconds 3
        . $Change
        Wait-Until { $app.HasExited } 60 'The break did not end.'
        Assert ((Measure-Log "Break ended: $End") -eq 1) "The break did not end as '$End'."
        Assert ((Measure-Log 'Camera off') -eq 1) 'The camera stayed on.'
        Assert ($app.ExitCode -eq 0) "The app ended with code $($app.ExitCode)."
    }
    finally {
        if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force; $app.WaitForExit() }
        try { Show-Log } finally { Remove-Item $data -Recurse -Force }
    }
}

"The screen is $(Get-Size) at first."
Invoke-Break 'a larger screen' 'Completed, 3 squats' {
    Save-Screen 'screens-1-before'
    Test-Covers $app
    Assert ([Native.Display]::Resize(1920, 1080)) 'This computer has no such resolution.'
    Wait-Log 'Covering 1920x1080 at 0,0' 5
    Wait-Seconds 2
    Save-Screen 'screens-2-larger'
    Test-Covers $app
}
Invoke-Break 'the same one as two screens' 'Completed, 3 squats' {
    Save-Screen 'screens-3-two'
    Test-Covers $app '960x1080 at 0,0', '960x1080 at 960,0'
} -Switches '--two-screens'
Invoke-Break 'everything half as large again' 'Completed, 3 squats' {
    Assert ([Native.Display]::Scale(2)) 'Windows does not change the scale.'
    Wait-Seconds 3
    Save-Screen 'screens-4-scaled'
    Test-Covers $app
}
Invoke-Break 'a smaller screen, and the usual scale' 'Completed, 3 squats' {
    Assert ([Native.Display]::Scale(0)) 'Windows does not change the scale.'
    Assert ([Native.Display]::Resize(1280, 720)) 'This computer has no such resolution.'
    Wait-Seconds 3
    Save-Screen 'screens-5-smaller'
    Test-Covers $app
}
Invoke-Break 'locking the computer' 'Interrupted, \d squats' {
    Assert ([Native.Display]::LockWorkStation()) 'Windows does not lock the computer.'
    Wait-Log 'Break ended: Interrupted' 5
}
