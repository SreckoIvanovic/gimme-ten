# All of Windows gets another look while the app runs: a contrast theme and larger letters come while the settings are open, and go
# away again in the middle of a break. This is only for the computers that GitHub tests on, like easier-to-see.ps1.
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Pictures # a folder for pictures of the screen
)
if (-not $env:CI) { throw 'This would change how everything on this computer looks.' }
. "$PSScriptRoot/checks.ps1"
$Exe = Resolve-Path $Exe
Add-Type -Namespace Native -Name Colours -MemberDefinition '[DllImport("user32.dll")] public static extern int GetSysColor(int what);'

# How much of the left edge of a window has exactly the colour that Windows has for windows. The app has colours of its own, except
# with a contrast theme.
function Measure-Edge($Window) {
    $area = New-Object Native.Windows+Area
    $null = [Native.Windows]::GetWindowRect($Window, [ref]$area)
    $strip = New-Object Drawing.Bitmap 1, ($area.Bottom - $area.Top - 200)
    $graphics = [Drawing.Graphics]::FromImage($strip)
    $graphics.CopyFromScreen(($area.Left + 24), ($area.Top + 150), 0, 0, $strip.Size)
    $wanted = [Drawing.ColorTranslator]::FromWin32([Native.Colours]::GetSysColor(5)).ToArgb()
    $same = @(0..($strip.Height - 1) | Where-Object { $strip.GetPixel(0, $_).ToArgb() -eq $wanted }).Count
    $graphics.Dispose()
    $same / $strip.Height
}

function Test-Look([string]$Name, [bool]$Contrast) {
    Start-App '--mute' | Wait-Process # brings the settings to the front
    Start-Sleep 2
    Save-Screen $Name
    $part = Measure-Edge $window
    "$Name`: $('{0:p0}' -f $part) of the edge has the colour of Windows"
    if ($Contrast) { Assert ($part -gt 0.7) 'The settings do not have the colours of the contrast theme.' }
    else { Assert ($part -lt 0.1) 'The settings do not have their own colours.' }
}

$data = New-Folder
@{ Welcomed = $true } | ConvertTo-Json | Set-Content (Join-Path $data 'settings.json') -Encoding utf8
$app = Start-App '--mute'
try {
    Wait-Until { Measure-Log 'Started' } 20 'The app does not start.'
    Start-App '--mute' | Wait-Process
    $window = Wait-Window $app 'Gimme Ten settings'
    Test-Look 'colours-1-usual' $false

    '--- a contrast theme and larger letters, while the settings are open'
    & "$PSScriptRoot/easier-to-see.ps1"
    Test-Look 'colours-2-contrast' $true

    '--- and away again, in the middle of a break'
    (Find-Part $window '*Try 3 squats')[0].GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Wait-Log 'Keyboard taken' 20
    Wait-Seconds 1
    Save-Screen 'colours-3-break'
    Set-ItemProperty 'HKCU:\Software\Microsoft\Accessibility' TextScaleFactor 100
    Start-Process "$env:SystemRoot\Resources\Themes\aero.theme"
    Wait-Until { -not [Windows.Forms.SystemInformation]::HighContrast } 30 'Windows keeps the contrast theme.'
    Wait-Seconds 1
    Save-Screen 'colours-4-break-goes-on'
    Assert (-not (Measure-Log 'Break ended')) 'That was too late to say anything.'
    Wait-Log 'Break ended: Completed, 3 squats' 40
    Wait-Seconds 4
    Get-Process SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force
    Test-Look 'colours-5-usual-again' $false
}
finally {
    Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
    $app.WaitForExit()
    try { Show-Log } finally { Remove-Item $data -Recurse -Force }
}
