# Turns on a contrast theme and larger letters for all of Windows, to see the app with them. This is for the computers that GitHub
# tests on, which are thrown away afterwards.
param([int]$TextSize = 150) # percent, 100 to 225
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'This would change how everything on this computer looks.' }

$key = 'HKCU:\Software\Microsoft\Accessibility'
if (-not (Test-Path $key)) { New-Item $key | Out-Null }
Set-ItemProperty $key TextScaleFactor $TextSize -Type DWord

# Opening a theme turns it on, and shows the settings.
Start-Process "$env:SystemRoot\Resources\Ease of Access Themes\hcwhite.theme"
Add-Type -AssemblyName System.Windows.Forms
for ($i = 0; -not [Windows.Forms.SystemInformation]::HighContrast; $i++) {
    if ($i -gt 60) { throw 'Windows did not turn the contrast theme on.' }
    Start-Sleep -Milliseconds 500
}
Start-Sleep 3
Get-Process SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force

# Asked in a new process, like the app will.
powershell -NoProfile -Command {
    $null = [Windows.UI.ViewManagement.UISettings, Windows.UI.ViewManagement, ContentType = WindowsRuntime]
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    $colours = 'Window', 'WindowText', 'Highlight', 'HighlightText' | ForEach-Object { "$_ #{0:X6}" -f ([Drawing.SystemColors]::$_.ToArgb() -band 0xFFFFFF) }
    "Contrast theme: $([Windows.Forms.SystemInformation]::HighContrast) ($($colours -join ', ')), text size $((New-Object Windows.UI.ViewManagement.UISettings).TextScaleFactor)"
}
