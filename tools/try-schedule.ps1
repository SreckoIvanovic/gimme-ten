# The finished app as it runs all day, but with a break every minute. First a card and a break. Then something fills the screen, and
# the app has to wait for it. After that the next break is started from the card. This moves the mouse and covers the screen for about
# four minutes, so it is only for the computers that GitHub tests on.
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Pictures # a folder for pictures of the screen
)
if (-not $env:CI) { throw 'This would cover the screen again and again.' }
. "$PSScriptRoot/checks.ps1"
$Exe = Resolve-Path $Exe
$data = New-Folder
'{ "Welcomed": true, "IntervalMinutes": 1, "Squats": 3 }' | Set-Content (Join-Path $data 'settings.json')
Add-Type -Namespace Native -Name Mouse -MemberDefinition '[DllImport("user32.dll")] public static extern void mouse_event(int what, int x, int y, int data, IntPtr extra);'

# Somebody sits at the computer: without that there would be no breaks. The window that fills the screen has to stay alive too.
$Meanwhile = {
    if ($app.HasExited) { throw "The app ended with code $($app.ExitCode)." }
    foreach ($step in 1, -1) { [Native.Mouse]::mouse_event(1, $step, 0, 0, [IntPtr]::Zero) }
    [Windows.Forms.Application]::DoEvents()
}

$app = Start-App '--mute'
try {
    '--- the first round'
    Wait-Log 'A card announces the break' 45
    Wait-Seconds 2
    Save-Screen 'card'
    Wait-Log 'Break: 3 squats' 40
    Wait-Seconds 6
    Save-Screen 'break'
    Wait-Log 'Break ended: Completed, 3 squats' 60

    '--- something fills the screen'
    $film = New-Object Windows.Forms.Form -Property @{ Text = 'A film'; FormBorderStyle = 'None'; BackColor = 'Navy'; StartPosition = 'Manual'; TopMost = $true; Bounds = [Windows.Forms.Screen]::PrimaryScreen.Bounds }
    $film.Show()
    Wait-Seconds 1
    foreach ($what in 2, 4) { [Native.Mouse]::mouse_event($what, 0, 0, 0, [IntPtr]::Zero) } # a click brings it to the front
    Wait-Log 'The break is waiting: .+ fills the screen' 45
    Wait-Seconds 45
    Save-Screen 'waiting'
    Assert ((Measure-Log 'Break: ') -eq 1 -and (Measure-Log 'A card announces the break') -eq 1) 'It did not wait.'
    $film.Close()

    '--- the next round, started from the card'
    Wait-Log 'A card announces the break' 75 -Times 2
    Wait-Seconds 2
    $isApp = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::ProcessIdProperty), $app.Id
    $isStart = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), 'Start now'
    $card = [Windows.Automation.AutomationElement]::RootElement.FindFirst('Children', $isApp)
    Assert $card 'There is no card.'
    $card.FindFirst('Descendants', $isStart).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Wait-Log 'Break: 3 squats' 5 -Times 2
    Wait-Log 'Break ended: Completed, 3 squats' 60 -Times 2

    # They are written when the blind is up again.
    function Get-Today { @((Get-Content (Join-Path $data 'stats.json') -Raw | ConvertFrom-Json).PSObject.Properties.Value)[-1] }
    Wait-Until { (Get-Today).Breaks -eq 2 } 10 'The second break is missing in the statistics.'
    "Statistics: $((Get-Today).Breaks) breaks, $((Get-Today).Squats) squats"
    Assert ((Get-Today).Squats -eq 6) 'The squats in the statistics are wrong.'
}
finally {
    Save-Screen 'end'
    if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force; $app.WaitForExit() }
    '--- the log'
    try { Show-Log } finally { Remove-Item $data -Recurse -Force }
}
