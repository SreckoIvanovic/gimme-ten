# Runs one whole break in the real app, with recorded squats instead of the camera, and fails if it doesn't go as it should.
# It covers the screen for about 20 seconds.
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Pictures # a folder for pictures of the screen, one every second once it is covered
)
$ErrorActionPreference = 'Stop'
$data = Join-Path ([IO.Path]::GetTempPath()) "gimme-ten-$([guid]::NewGuid().ToString('n'))"
if ($Pictures) {
    Add-Type -AssemblyName System.Drawing, System.Windows.Forms
    New-Item -ItemType Directory -Force $Pictures | Out-Null
}

$clock = [Diagnostics.Stopwatch]::StartNew()
$app = Start-Process (Resolve-Path $Exe) -ArgumentList '--demo', '--no-camera', '--mute', '--data', "`"$data`"" -PassThru
$null = $app.Handle # without this there is no exit code later
for ($second = 1; -not $app.WaitForExit([int][Math]::Max(0, $second * 1000 - $clock.ElapsedMilliseconds)); $second++) {
    if ($second -gt 100) {
        Stop-Process -Id $app.Id -Force
        throw 'The break did not end by itself.'
    }
    if ($Pictures -and $second -gt 6) {
        $screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
        $picture = New-Object Drawing.Bitmap $screen.Width, $screen.Height
        $graphics = [Drawing.Graphics]::FromImage($picture)
        $graphics.CopyFromScreen($screen.Location, [Drawing.Point]::Empty, $screen.Size)
        $picture.Save((Join-Path (Resolve-Path $Pictures) ('{0:00}.png' -f $second)))
        $graphics.Dispose(); $picture.Dispose()
    }
}

$log = Get-Content (Join-Path $data 'log.txt') -Encoding utf8
Remove-Item $data -Recurse -Force
$log
if ($app.ExitCode -ne 0) { throw "The app ended with code $($app.ExitCode)." }
if (-not ($log -match 'Break ended: Completed, 3 squats')) { throw 'The break did not end with three squats.' }
if ($log -match 'error|Fatal') { throw 'The log mentions an error.' }
