# Tries the finished app: one whole break with recorded squats instead of the camera, then the windows it opens, and every theme
# in the settings. It fails if something doesn't go as it should. For about 20 seconds it covers the screen.
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Theme = 'Shutter', # for the break. All that the settings offer, so it may be a scene as well
    [string]$Pictures # a folder for pictures of the screen
)
. "$PSScriptRoot/checks.ps1"
$Exe = Resolve-Path $Exe

# Chooses one theme after the other.
function Test-Themes($Window) {
    $samples = Find-Part $Window 'Theme: *'
    if ([Windows.Forms.SystemInformation]::HighContrast) { # then the colours of Windows count, and there is nothing to choose
        if ($samples) { throw 'There are themes to choose from, and none of them would change anything.' }
        return
    }
    if ($samples.Count -lt 2) { throw 'There are no themes to choose from.' }
    foreach ($sample in $samples) {
        $name = $sample.Current.Name -replace '^Theme: '
        $sample.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Start-Sleep -Milliseconds 1500 # until it has come all the way in
        $kept = Get-Content (Join-Path $data 'settings.json') -Raw | ConvertFrom-Json
        $kept = if ($kept.Scene -eq 'Blind') { $kept.Theme } else { $kept.Scene }
        if ($kept -ne $name) { throw "$name was chosen, but the settings say $kept." }
        Save-Screen "settings-$name"
    }
    "Themes: $($samples.Count)"
}

# Four weeks of work, up to today.
function Save-Weeks {
    $days = [ordered]@{}
    for ($ago = 27; $ago -ge 0; $ago--) {
        $day = (Get-Date).Date.AddDays(-$ago)
        $breaks = if ($day.DayOfWeek -in 'Saturday', 'Sunday') { 0 } else { 3 + $ago * 5 % 6 }
        if ($breaks -or -not $ago) { $days[$day.ToString('yyyy-MM-dd')] = @{ Breaks = [Math]::Max(4, $breaks); Squats = 10 * [Math]::Max(4, $breaks) } }
    }
    $days | ConvertTo-Json | Set-Content (Join-Path $data 'stats.json')
}

# What the overview says before anybody points at a day.
function Test-Weeks($Window) {
    $overview = Find-Part $Window 'Squats per day. This week: *'
    if ($overview.Count -ne 1) { throw 'The overview of the last weeks is missing.' }
    if (-not (Find-Part $Window 'Each light is 10 squats')) { throw 'It does not say what a light means.' }
    "Overview: $($overview[0].Current.Name)"
}

# Runs a part with a folder of its own for the app, and shows afterwards what the app wrote into its log.
function Invoke-Part([string]$Name, [scriptblock]$Part) {
    "--- $Name"
    $script:data = New-Folder
    @{ Scene = $Theme; Theme = $Theme } | ConvertTo-Json | Set-Content (Join-Path $data 'settings.json') # an unknown name means the usual one
    try { & $Part }
    finally {
        try { Show-Log } finally { Remove-Item $data -Recurse -Force }
    }
}

Invoke-Part 'a break' {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $app = Start-App '--demo', '--mute'
    # It starts after five seconds. How it comes over a real desktop can only be seen here, so there are more pictures of that.
    for ($second = 5; -not $app.WaitForExit([int][Math]::Max(0, $second * 1000 - $clock.ElapsedMilliseconds)); $second += $(if ($second -lt 9) { 0.25 } else { 1 })) {
        if ($second -gt 100) {
            Stop-Process -Id $app.Id -Force
            throw 'The break did not end by itself.'
        }
        Save-Screen ('break-{0:00.00}' -f $second)
    }
    if ($app.ExitCode -ne 0) { throw "The app ended with code $($app.ExitCode)." }
    if (-not (Measure-Log 'Break ended: Completed, 3 squats')) { throw 'The break did not end with three squats.' }
    $expected = if ([Windows.Forms.SystemInformation]::HighContrast) { 'contrast' } else { $Theme }
    if (-not (Measure-Log "(Scene|Theme): $expected$")) { throw "The theme of the break was not $expected." }
}

Invoke-Part 'the windows' {
    Save-Weeks
    $app = Start-App
    try {
        $welcome = Wait-Window $app 'Gimme Ten' # the first start says what the app does
        Save-Screen 'welcome'
        Close-Window $welcome
        $second = Start-App # a second one opens the settings of the first
        if (-not $second.WaitForExit(15000)) { Stop-Process -Id $second.Id -Force; throw 'The app runs twice.' }
        $settings = Wait-Window $app 'Gimme Ten settings'
        Save-Screen 'settings'
        'The first start and the settings opened.'
        Test-Weeks $settings
        Test-Themes $settings
    }
    finally { if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force; $app.WaitForExit() } }
}
