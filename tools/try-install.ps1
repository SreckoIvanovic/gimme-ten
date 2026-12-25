# The way of somebody who downloaded the source: installs the app, lets it start with Windows, installs it again while it runs, and
# removes everything. Only for the computers that GitHub tests on, because it is about the installed copy and its real settings.
param([string]$Pictures) # a folder for pictures of the screen
if (-not $env:CI) { throw 'This would replace the installed app and delete its settings.' }
. "$PSScriptRoot/checks.ps1"
$root = Split-Path $PSScriptRoot
$dest = Join-Path $env:LOCALAPPDATA 'Programs\GimmeTen'
$Exe = Join-Path $dest 'GimmeTen.exe'
$data = Join-Path $env:APPDATA 'GimmeTen'
$shortcut = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Gimme Ten.lnk'
$windows = 'HKCU:\Software\Microsoft\Windows\CurrentVersion'

function Assert([bool]$Fine, [string]$Problem) { if (-not $Fine) { throw $Problem } }
function Wait-Until([scriptblock]$Fine, [string]$Problem) {
    for ($i = 0; $i -lt 60; $i++) { if (& $Fine) { return }; Start-Sleep -Milliseconds 500 }
    throw $Problem
}
function Install { cmd.exe /c "$root\Install.cmd < nul" } # it waits for a key at the end
function Get-Installed { Get-Process GimmeTen -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe } }
function Get-Value([string]$Key, [string]$Name) { (Get-ItemProperty "$windows\$Key" -ErrorAction SilentlyContinue).$Name }
function Get-Files { Get-FileHash (Join-Path $data 'settings.json'), (Join-Path $data 'stats.json') | ForEach-Object Hash }

Assert (-not (Test-Path $dest) -and -not (Test-Path $data)) 'It is installed already.'
'--- from scratch'
Install
Wait-Until { Get-Installed } 'The installed app does not run.'
$app = Get-Installed
$window = Wait-Window $app 'Gimme Ten'
Save-Screen 'installed'
(Find-Part $window 'No, see you in 45 minutes')[0].GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
Wait-Until { (Get-Value 'Run' 'GimmeTen') -eq "`"$Exe`"" } 'It will not start with Windows.'
$target = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut).TargetPath
Assert ($target -eq $Exe) "The shortcut leads to '$target'."
"Installed apps: $(Get-Value 'Uninstall\GimmeTen' 'DisplayName') $(Get-Value 'Uninstall\GimmeTen' 'DisplayVersion'), $([int]((Get-Value 'Uninstall\GimmeTen' 'EstimatedSize') / 1KB)) MB"

'--- the next time somebody signs in'
Stop-Process -Id $app.Id -Force; $app.WaitForExit()
'{ "2026-12-24": { "Breaks": 7, "Squats": 70 } }' | Set-Content (Join-Path $data 'stats.json')
$app = Start-Process (Get-Value 'Run' 'GimmeTen').Trim('"') -PassThru
Start-Sleep 4
Assert (-not $app.HasExited) 'It ended right away.'
Assert ($app.MainWindowHandle -eq [IntPtr]::Zero) 'It opened a window by itself.'

'--- from the Start menu, while it runs'
Start-Process $shortcut
$window = Wait-Window $app 'Gimme Ten settings'
(Find-Part $window 'Theme: Lift')[0].GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
Wait-Until { (Get-Content (Join-Path $data 'settings.json') -Raw) -match '"Lift"' } 'The theme was not kept.'
Save-Screen 'installed-settings'
Assert (@(Get-Installed).Count -eq 1) 'There are two of them.'

'--- a newer one, while it runs'
$before = Get-Files
Install
Wait-Until { Get-Installed | Where-Object Id -ne $app.Id } 'The newer one does not run.'
Assert $app.HasExited 'The old one still runs.'
Start-Sleep 4
$app = Get-Installed
Assert (@($app).Count -eq 1 -and $app.MainWindowHandle -eq [IntPtr]::Zero) 'The newer one starts as if it had never been there.'
Assert ("$(Get-Files)" -eq "$before") 'The settings or the statistics have changed.'
Assert ((Get-Value 'Run' 'GimmeTen') -eq "`"$Exe`"") 'It no longer starts with Windows.'
'--- the log'
Show-Log

'--- removing it, with nobody there'
$removing = Start-Process cmd.exe -ArgumentList "/c $(Get-Value 'Uninstall\GimmeTen' 'QuietUninstallString')" -PassThru
Assert $removing.WaitForExit(60000) 'It waits for somebody.'
Wait-Until { -not (Test-Path $dest) } 'The app is still there.'
Assert $app.HasExited 'The app still runs.'
foreach ($what in $data, $shortcut, "$windows\Uninstall\GimmeTen") { Assert (-not (Test-Path $what)) "$what is still there." }
Assert ($null -eq (Get-Value 'Run' 'GimmeTen')) 'It still starts with Windows.'
'Nothing is left.'
