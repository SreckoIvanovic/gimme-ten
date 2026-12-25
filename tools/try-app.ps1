# Tries the finished app: one whole break with recorded squats instead of the camera, then the windows it opens, and every theme
# in the settings. It fails if something doesn't go as it should. For about 20 seconds it covers the screen.
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Theme = 'Shutter', # for the break. All that the settings offer, so it may be a scene as well
    [string]$Pictures # a folder for pictures of the screen
)
$ErrorActionPreference = 'Stop'
$Exe = Resolve-Path $Exe
Add-Type -Namespace Native -Name Windows -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
[DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr window, out int process);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
'@
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
if ($Pictures) {
    New-Item -ItemType Directory -Force $Pictures | Out-Null
    $Pictures = Resolve-Path $Pictures
}

function Save-Screen([string]$Name) {
    if (-not $Pictures) { return }
    $screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = New-Object Drawing.Bitmap $screen.Width, $screen.Height
    $graphics = [Drawing.Graphics]::FromImage($picture)
    $graphics.CopyFromScreen($screen.Location, [Drawing.Point]::Empty, $screen.Size)
    $picture.Save((Join-Path $Pictures "$Name.png"))
    $graphics.Dispose(); $picture.Dispose()
}

function Start-App([string[]]$Switches) {
    $app = Start-Process $Exe -ArgumentList ($Switches + '--no-camera', '--data', "`"$data`"") -PassThru
    $null = $app.Handle # without this there is no exit code later
    $app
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

# Chooses one theme after the other, the way a screen reader does it.
function Test-Themes($Window) {
    $isChoice = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::ControlTypeProperty), ([Windows.Automation.ControlType]::RadioButton)
    $samples = @([Windows.Automation.AutomationElement]::FromHandle($Window).FindAll('Descendants', $isChoice) | Where-Object { $_.Current.Name -like 'Theme: *' })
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
    $all = [Windows.Automation.AutomationElement]::FromHandle($Window).FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition)
    $overview = @($all | Where-Object { $_.Current.Name -like 'Squats per day. This week: *' })
    if ($overview.Count -ne 1) { throw 'The overview of the last weeks is missing.' }
    if (-not ($all | Where-Object { $_.Current.Name -eq 'Each light is 10 squats' })) { throw 'It does not say what a light means.' }
    "Overview: $($overview[0].Current.Name)"
}

# Runs a part with a folder of its own for the app, and shows afterwards what the app wrote into its log.
function Invoke-Part([string]$Name, [scriptblock]$Part) {
    "--- $Name"
    $script:data = Join-Path ([IO.Path]::GetTempPath()) "gimme-ten-$([guid]::NewGuid().ToString('n'))"
    New-Item -ItemType Directory $data | Out-Null
    @{ Scene = $Theme; Theme = $Theme } | ConvertTo-Json | Set-Content (Join-Path $data 'settings.json') # an unknown name means the usual one
    try { & $Part }
    finally {
        $script:log = Get-Content (Join-Path $data 'log.txt') -Encoding utf8
        Write-Host ($log -join "`n")
        Remove-Item $data -Recurse -Force
    }
    if ($log -match 'error|Fatal') { throw 'The log mentions an error.' }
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
}
if (-not ($log -match 'Break ended: Completed, 3 squats')) { throw 'The break did not end with three squats.' }
$expected = if ([Windows.Forms.SystemInformation]::HighContrast) { 'contrast' } else { $Theme }
if (-not ($log -match "(Scene|Theme): $expected$")) { throw "The theme of the break was not $expected." }

Invoke-Part 'the windows' {
    Save-Weeks
    $app = Start-App
    try {
        $welcome = Wait-Window $app 'Gimme Ten' # the first start says what the app does
        Save-Screen 'welcome'
        $null = [Native.Windows]::PostMessage($welcome, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) # WM_CLOSE: like the X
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
