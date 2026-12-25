# The finished app as it runs all day, but with a break every minute. First a card and a break. Then something fills the screen, and
# the app has to wait for it. After that the next break is started from the card. This moves the mouse and covers the screen for about
# four minutes, so it is only for the computers that GitHub tests on.
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Pictures # a folder for pictures of the screen
)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'This would cover the screen again and again.' }
$Exe = Resolve-Path $Exe
Add-Type -Namespace Native -Name Mouse -MemberDefinition '[DllImport("user32.dll")] public static extern void mouse_event(int what, int x, int y, int data, IntPtr extra);'
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
if ($Pictures) {
    New-Item -ItemType Directory -Force $Pictures | Out-Null
    $Pictures = Resolve-Path $Pictures
}
$data = Join-Path ([IO.Path]::GetTempPath()) "gimme-ten-$([guid]::NewGuid().ToString('n'))"
New-Item -ItemType Directory $data | Out-Null
'{ "Welcomed": true, "IntervalMinutes": 1, "Squats": 3 }' | Set-Content (Join-Path $data 'settings.json')

function Save-Screen([string]$Name) {
    if (-not $Pictures) { return }
    $screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = New-Object Drawing.Bitmap $screen.Width, $screen.Height
    $graphics = [Drawing.Graphics]::FromImage($picture)
    $graphics.CopyFromScreen($screen.Location, [Drawing.Point]::Empty, $screen.Size)
    $picture.Save((Join-Path $Pictures "$Name.png"))
    $graphics.Dispose(); $picture.Dispose()
}

function Get-Log([string]$Text = '') { Get-Content (Join-Path $data 'log.txt') -Encoding utf8 -ErrorAction SilentlyContinue | Where-Object { $_ -match $Text } }

# How often something is in the log.
function Measure-Log([string]$Text) { @(Get-Log $Text).Count }

# Somebody sits at the computer: without that there would be no breaks. The window that fills the screen has to stay alive too.
function Wait-Seconds([double]$Seconds, [scriptblock]$Until = { $false }) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    for ($i = 0; $clock.Elapsed.TotalSeconds -lt $Seconds; $i++) {
        if (& $Until) { return $true }
        if ($app.HasExited) { throw "The app ended with code $($app.ExitCode)." }
        [Native.Mouse]::mouse_event(1, $(if ($i % 2) { 1 } else { -1 }), 0, 0, [IntPtr]::Zero)
        [Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 200
    }
    $false
}

function Wait-Log([string]$Text, [int]$Times, [double]$Seconds) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    if (-not (Wait-Seconds $Seconds { (Measure-Log $Text) -ge $Times })) { throw "'$Text' was not in the log $Times times after $Seconds seconds." }
    '{0,5:0.0} s until: {1}' -f $clock.Elapsed.TotalSeconds, (@(Get-Log $Text)[$Times - 1] -replace '^\S+ \S+\s+')
}

$app = Start-Process $Exe -ArgumentList '--no-camera', '--mute', '--data', "`"$data`"" -PassThru
$null = $app.Handle # without this there is no exit code later
try {
    '--- the first round'
    Wait-Log 'less than a minute' 1 45
    $null = Wait-Seconds 2
    Save-Screen 'card'
    Wait-Log 'Break: 3 squats' 1 40
    $null = Wait-Seconds 6
    Save-Screen 'break'
    Wait-Log 'Break ended: Completed, 3 squats' 1 60

    '--- something fills the screen'
    $film = New-Object Windows.Forms.Form -Property @{ Text = 'A film'; FormBorderStyle = 'None'; BackColor = 'Navy'; StartPosition = 'Manual'; TopMost = $true; Bounds = [Windows.Forms.Screen]::PrimaryScreen.Bounds }
    $film.Show()
    $null = Wait-Seconds 1
    foreach ($what in 2, 4) { [Native.Mouse]::mouse_event($what, 0, 0, 0, [IntPtr]::Zero) } # a click brings it to the front
    Wait-Log 'The break is waiting: .+ fills the screen' 1 45
    $null = Wait-Seconds 45
    Save-Screen 'waiting'
    if ((Measure-Log 'Break: ') -ne 1 -or (Measure-Log 'less than a minute') -ne 1) { throw 'It did not wait.' }
    $film.Close()

    '--- the next round, started from the card'
    Wait-Log 'less than a minute' 2 75
    $null = Wait-Seconds 2
    $isApp = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::ProcessIdProperty), $app.Id
    $isStart = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), 'Start now'
    $card = [Windows.Automation.AutomationElement]::RootElement.FindFirst('Children', $isApp)
    if (-not $card) { throw 'There is no card.' }
    $card.FindFirst('Descendants', $isStart).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Wait-Log 'Break: 3 squats' 2 5
    Wait-Log 'Break ended: Completed, 3 squats' 2 60

    $days = Get-Content (Join-Path $data 'stats.json') -Raw | ConvertFrom-Json
    $day = @($days.PSObject.Properties.Value)[-1]
    "Statistics: $($day.Breaks) breaks, $($day.Squats) squats"
    if ($day.Breaks -ne 2 -or $day.Squats -ne 6) { throw 'The statistics are wrong.' }
    if (Measure-Log 'error|Fatal') { throw 'The log mentions an error.' }
}
finally {
    Save-Screen 'end'
    if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force; $app.WaitForExit() }
    '--- the log'
    Get-Log
    Remove-Item $data -Recurse -Force
}
