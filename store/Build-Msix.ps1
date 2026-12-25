# Builds the package for the Microsoft Store: store\out\GimmeTen-<version>-x64.msix
# It is not signed. Partner Center does that when the package is submitted.
#
#   powershell -ExecutionPolicy Bypass -File store\Build-Msix.ps1
$ErrorActionPreference = 'Stop'
$root   = Split-Path $PSScriptRoot -Parent
$out    = Join-Path $PSScriptRoot 'out'
$layout = Join-Path $out 'layout'
$source = Join-Path $root 'src\GimmeTen'

# 1.2.3 becomes 1.2.3.0, because the Store wants to have the last part for itself.
[xml]$project = Get-Content (Join-Path $source 'GimmeTen.csproj')
$version = "$(($project.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version).0"

# The tools of the newest Windows SDK on this computer
$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
    Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1 -ExpandProperty DirectoryName
if (-not $sdk) { throw 'There is no makeappx.exe: install the Windows SDK.' }
function Invoke-Tool([string]$Name) {
    $said = & (Join-Path $sdk $Name) @args
    if ($LASTEXITCODE -ne 0) { throw "$Name failed:`n$($said -join "`n")" }
}

Write-Host "Building Gimme Ten $version..." -ForegroundColor Cyan
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
& dotnet publish (Join-Path $source 'GimmeTen.csproj') -c Release -r win-x64 -o (Join-Path $out 'publish') --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

New-Item -ItemType Directory -Force (Join-Path $layout 'Assets') | Out-Null
Copy-Item (Join-Path $out 'publish\GimmeTen.exe') $layout
(Get-Content (Join-Path $PSScriptRoot 'AppxManifest.xml') -Raw).Replace('$VERSION$', $version) | Set-Content (Join-Path $layout 'AppxManifest.xml') -Encoding UTF8

# The logos, for every scale of the screen. The small ones are in the icon already, drawn pixel by pixel, each as a PNG of its own.
Add-Type -AssemblyName System.Drawing
$large = [Drawing.Image]::FromFile((Join-Path $PSScriptRoot 'Logo.png'))
$small = @{}
$icon = [IO.File]::ReadAllBytes((Join-Path $source 'Assets\GimmeTen.ico'))
for ($i = 0; $i -lt [BitConverter]::ToUInt16($icon, 4); $i++) {
    $length, $start = [BitConverter]::ToInt32($icon, 14 + 16 * $i), [BitConverter]::ToInt32($icon, 18 + 16 * $i)
    $image = [Drawing.Image]::FromStream((New-Object IO.MemoryStream $icon, $start, $length))
    if ($image.Width -le 48) { $small[$image.Width] = $image }
}
function New-Logo([string]$Name, [int]$Width, [int]$Height, [double]$Part = 1) {
    $size = [int]([Math]::Min($Width, $Height) * $Part)
    $logo = New-Object Drawing.Bitmap $Width, $Height
    $graphics = [Drawing.Graphics]::FromImage($logo)
    $graphics.InterpolationMode = 'HighQualityBicubic'
    $graphics.PixelOffsetMode = 'HighQuality'
    $image = if ($small.ContainsKey($size)) { $small[$size] } else { $large }
    $graphics.DrawImage($image, [int](($Width - $size) / 2), [int](($Height - $size) / 2), $size, $size)
    $graphics.Dispose()
    $logo.Save((Join-Path $layout "Assets\$Name.png"))
    $logo.Dispose()
}
foreach ($scale in 100, 125, 150, 200, 400) {
    $by = $scale / 100
    New-Logo "StoreLogo.scale-$scale" (50 * $by) (50 * $by)
    New-Logo "Square44x44Logo.scale-$scale" (44 * $by) (44 * $by)
    New-Logo "Square150x150Logo.scale-$scale" (150 * $by) (150 * $by) 0.66
    New-Logo "Wide310x150Logo.scale-$scale" (310 * $by) (150 * $by) 0.66
}
foreach ($size in 16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256) {
    foreach ($form in '', '_altform-unplated', '_altform-lightunplated') { New-Logo "Square44x44Logo.targetsize-$size$form" $size $size }
}
$large.Dispose()

# An index of them, so that Windows finds the right one.
$settings = Join-Path $out 'priconfig.xml'
Invoke-Tool 'makepri.exe' createconfig /cf $settings /dq en-US /o
[xml]$index = Get-Content $settings
$null = $index.resources.RemoveChild($index.resources.packaging) # or it would expect the larger ones in packages of their own
$index.Save($settings)
Invoke-Tool 'makepri.exe' new /pr $layout /cf $settings /of (Join-Path $layout 'resources.pri') /o

$package = Join-Path $out "GimmeTen-$version-x64.msix"
Invoke-Tool 'makeappx.exe' pack /d $layout /p $package /o
Write-Host "Ready: $package ($([int]((Get-Item $package).Length / 1MB)) MB)" -ForegroundColor Green
