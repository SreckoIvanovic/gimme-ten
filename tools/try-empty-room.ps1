# The finished app when nobody is there: somebody gets up just before a break, comes back later, and then the screen goes dark. The
# camera must not go on looking at an empty room, and a dark screen has to stay dark. This moves the mouse, covers the screen and turns it
# off for about five minutes, so it is only for the computers that GitHub tests on.
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Pictures # a folder for pictures of the screen
)
if (-not $env:CI) { throw 'This would cover the screen and turn it off.' }
. "$PSScriptRoot/checks.ps1"
$Exe = Resolve-Path $Exe
$data = New-Folder
'{ "Welcomed": true, "IntervalMinutes": 1, "Squats": 3 }' | Set-Content (Join-Path $data 'settings.json')
Add-Type -Namespace Native -Name Room -MemberDefinition @'
[DllImport("user32.dll")] public static extern void mouse_event(int what, int x, int y, int data, IntPtr extra);
[DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr window, int message, IntPtr what, IntPtr how);
[DllImport("user32.dll")] public static extern bool LockSetForegroundWindow(int how);
'@

$here = $true # whether somebody touches the mouse
$Meanwhile = {
    if ($app.HasExited) { throw "The app ended with code $($app.ExitCode)." }
    if ($here) { foreach ($step in 1, -1) { [Native.Room]::mouse_event(1, $step, 0, 0, [IntPtr]::Zero) } }
    [Windows.Forms.Application]::DoEvents()
}
function Get-Time([string]$Text) { [datetime](@(Get-Log $Text)[-1] -split '  ')[0] }

$other = New-Object Windows.Forms.Form -Property @{ Text = 'Another app'; StartPosition = 'Manual'; Bounds = '0, 0, 400, 300' }
$other.Show()
function Stop-Screen { $null = [Native.Room]::SendMessage($other.Handle, 0x112, [IntPtr]0xF170, [IntPtr]2) }

$app = Start-App '--mute', '--no-camera=nobody'
try {
    '--- somebody gets up while the card is there, and another app does not let go of the keyboard'
    Wait-Log 'A card announces the break' 45
    [Windows.Forms.Cursor]::Position = '200, 150'
    foreach ($what in 2, 4) { [Native.Room]::mouse_event($what, 0, 0, 0, [IntPtr]::Zero) } # a click brings it to the front
    Wait-Seconds 1
    "It holds the keyboard: $([Native.Room]::LockSetForegroundWindow(1))"
    $here = $false
    Wait-Log 'Break: 3 squats' 40
    Wait-Seconds 6
    Save-Screen 'an empty room'
    Wait-Log 'Break ended: ' 320
    $took = ((Get-Time 'Break ended: ') - (Get-Time 'Break: ')).TotalSeconds
    "The camera looked at the empty room for $([int]$took) s. The app got the keyboard: $([bool](Measure-Log 'Keyboard taken'))"
    Assert (Measure-Log 'Break ended: TimedOut') 'The break ended in another way.'
    Assert ($took -lt 100) 'That was too long.'

    '--- nobody comes back for a while'
    Wait-Seconds 45
    Assert ((Measure-Log 'A card announces the break') -eq 1) 'A card came although nobody was there.'
    $here = $true
    Wait-Log 'A card announces the break' 10 -Times 2

    '--- the screen goes dark while the card is there'
    $here = $false
    Stop-Screen
    Wait-Log 'The screen is off' 10
    Wait-Seconds 45
    Assert ((Measure-Log 'Break: ') -eq 1) 'A break began on a dark screen.'
    Assert (-not (Measure-Log 'The screen is on again')) 'Something turned the screen on.'
    $here = $true
    Wait-Log 'The screen is on again' 10
    Wait-Log 'A card announces the break' 10 -Times 3

    '--- it goes dark in the middle of a break'
    Wait-Log 'Break: 3 squats' 40 -Times 2
    Wait-Seconds 4
    $here = $false
    Stop-Screen
    Wait-Log 'Break ended: Interrupted' 10
}
finally {
    $here = $true
    foreach ($step in 1, -1) { [Native.Room]::mouse_event(1, $step, 0, 0, [IntPtr]::Zero) }
    Save-Screen 'end'
    if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force; $app.WaitForExit() }
    '--- the log'
    try { Show-Log } finally { Remove-Item $data -Recurse -Force }
}
