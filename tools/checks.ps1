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
'@
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
if ($Pictures) {
    New-Item -ItemType Directory -Force $Pictures | Out-Null
    $Pictures = Resolve-Path $Pictures
}

function New-Folder {
    $folder = Join-Path ([IO.Path]::GetTempPath()) "gimme-ten-$([guid]::NewGuid().ToString('n'))"
    New-Item -ItemType Directory $folder | Out-Null
    $folder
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

# The camera stays off in all of them.
function Start-App([string[]]$Switches) {
    $app = Start-Process $Exe -ArgumentList ($Switches + '--no-camera', '--data', "`"$data`"") -PassThru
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

# Everything in a window that has a name like this one, the way a screen reader finds it.
function Find-Part($Window, [string]$Name) {
    $all = [Windows.Automation.AutomationElement]::FromHandle($Window).FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition)
    @($all | Where-Object { $_.Current.Name -like $Name })
}
