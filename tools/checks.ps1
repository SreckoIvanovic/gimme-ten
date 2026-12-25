# What the checks of the finished app have in common. They are read into the script that uses them, which brings
#   $Exe        the app
#   $Pictures   a folder for pictures of the screen, or nothing
#   $data       the folder in which the app keeps its files
$ErrorActionPreference = 'Stop'
Add-Type -Namespace Native -Name Windows -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
[DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr window, out int process);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
[DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr how);
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int what);
[DllImport("user32.dll")] public static extern int GetWindowRect(IntPtr window, out Area area);
[DllImport("user32.dll")] public static extern int GetDpiForWindow(IntPtr window);
public struct Area { public int Left, Top, Right, Bottom; }
[StructLayout(LayoutKind.Sequential)] private struct Contrast { public int Size, Flags; public IntPtr Scheme; }
[DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] private static extern bool GetContrast(int action, int size, ref Contrast contrast, int flags);
/// <summary>Whether a contrast theme is on. SystemInformation remembers its last answer.</summary>
public static bool HasContrast()
{
    var contrast = new Contrast { Size = Marshal.SizeOf(typeof(Contrast)) };
    return GetContrast(0x42, contrast.Size, ref contrast, 0) && (contrast.Flags & 1) == 1;
}
'@
$null = [Native.Windows]::SetProcessDpiAwarenessContext([IntPtr](-4)) # real pixels, whatever the scale of the screen is
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
if ($Pictures) {
    New-Item -ItemType Directory -Force $Pictures | Out-Null
    $Pictures = Resolve-Path $Pictures
}

function Assert($Fine, [string]$Problem) { if (-not $Fine) { throw $Problem } } # anything will do that is not nothing

$Meanwhile = { } # what to do again and again while waiting
function Wait-Until([scriptblock]$Fine, [double]$Limit, [string]$Problem) {
    $waiting = [Diagnostics.Stopwatch]::StartNew()
    while (-not (& $Fine)) {
        if ($waiting.Elapsed.TotalSeconds -gt $Limit) { throw $Problem }
        & $Meanwhile
        Start-Sleep -Milliseconds 200
    }
}

function Wait-Seconds([double]$Seconds) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    Wait-Until { $clock.Elapsed.TotalSeconds -ge $Seconds } ($Seconds + 60) 'The clock stands still.'
}

# Until something is in the log this many times.
function Wait-Log([string]$Text, [double]$Seconds, [int]$Times = 1) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    Wait-Until { (Measure-Log $Text) -ge $Times } $Seconds "'$Text' was not in the log $Times times after $Seconds seconds."
    '{0,5:0.0} s until: {1}' -f $clock.Elapsed.TotalSeconds, (@(Get-Log $Text)[$Times - 1] -replace '^\S+ \S+\s+')
}

function New-Folder {
    $folder = Join-Path ([IO.Path]::GetTempPath()) "gimme-ten-$([guid]::NewGuid().ToString('n'))"
    New-Item -ItemType Directory $folder | Out-Null
    $folder
}

function Save-Screen([string]$Name) {
    if (-not $Pictures) { return }
    $picture = New-Object Drawing.Bitmap ([Native.Windows]::GetSystemMetrics(0)), ([Native.Windows]::GetSystemMetrics(1))
    $graphics = [Drawing.Graphics]::FromImage($picture)
    $graphics.CopyFromScreen([Drawing.Point]::Empty, [Drawing.Point]::Empty, $picture.Size)
    $picture.Save((Join-Path $Pictures "$Name.png"))
    $graphics.Dispose(); $picture.Dispose()
}

# The camera stays off in all of them. Somebody may only say what happens instead, like --no-camera=nobody.
function Start-App([string[]]$Switches) {
    if (-not ($Switches -match '^--no-camera')) { $Switches += '--no-camera' }
    $app = Start-Process $Exe -ArgumentList ($Switches + '--data', "`"$data`"") -PassThru
    $null = $app.Handle # without this there is no exit code later
    $app
}

# What the app wrote into its log, or only the lines with this text in them.
function Get-Log([string]$Text = '') {
    Get-Content (Join-Path $data 'log.txt') -Encoding utf8 -ErrorAction SilentlyContinue | Where-Object { $_ -match $Text }
}

function Measure-Log([string]$Text) { @(Get-Log $Text).Count }

# Shows the whole log, and fails if something went wrong.
function Show-Log {
    Write-Host ((Get-Log) -join "`n")
    if (Measure-Log 'error|Fatal') { throw 'The log mentions an error.' }
}

function Wait-Window($App, [string]$Title) {
    for ($i = 0; $i -lt 60; $i++) {
        if ($App.HasExited) { throw "The app ended with code $($App.ExitCode) instead of showing '$Title'." }
        $window = [IntPtr]::Zero
        while (($window = [Native.Windows]::FindWindowEx([IntPtr]::Zero, $window, [NullString]::Value, $Title)) -ne [IntPtr]::Zero) {
            $process = 0
            $null = [Native.Windows]::GetWindowThreadProcessId($window, [ref]$process)
            if ($process -eq $App.Id -and [Native.Windows]::IsWindowVisible($window)) {
                Start-Sleep 1 # until everything in it is drawn
                return $window
            }
        }
        Start-Sleep -Milliseconds 250
    }
    throw "There is no window '$Title'."
}

# Like the X.
function Close-Window($Window) { $null = [Native.Windows]::PostMessage($Window, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) }

# What Windows tells every program when somebody signs out, but only to this one.
function Invoke-SignOut($App) {
    $windows = @(); $window = [IntPtr]::Zero
    while (($window = [Native.Windows]::FindWindowEx([IntPtr]::Zero, $window, [NullString]::Value, [NullString]::Value)) -ne [IntPtr]::Zero) { $windows += $window }
    foreach ($window in $windows) {
        $process = 0
        $null = [Native.Windows]::GetWindowThreadProcessId($window, [ref]$process)
        if ($process -eq $App.Id) { $null = [Native.Windows]::PostMessage($window, 0x11, [IntPtr]::Zero, [IntPtr]::Zero) }
    }
}

# Everything in a window that has a name like this one, the way a screen reader finds it.
function Find-Part($Window, [string]$Name) {
    $all = [Windows.Automation.AutomationElement]::FromHandle($Window).FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition)
    @($all | Where-Object { $_.Current.Name -like $Name })
}
