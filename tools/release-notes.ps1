# Writes the text of a release: what CHANGELOG.md says about the version, how to install it, and the checksum of the file.
param(
    [Parameter(Mandatory)][string]$Exe,
    [switch]$Final # not only a try: CHANGELOG.md must no longer say that this version is not released yet
)
$ErrorActionPreference = 'Stop'
$version = (Get-Item $Exe).VersionInfo.ProductVersion -replace '\+.*$'

$changelog = Get-Content (Join-Path $PSScriptRoot '../CHANGELOG.md') -Raw -Encoding utf8
if ($changelog -notmatch "(?ms)^## $([regex]::Escape($version))(?![\d.])[^\n]*\n(.*?)(?=^## |\z)") { throw "CHANGELOG.md has nothing about $version." }
$changes = $Matches[1].Trim()
if ($Final -and $Matches[0] -match 'not released yet') { throw "CHANGELOG.md still says that $version is not released yet." }

@"
$changes

### Install

Download **GimmeTen.exe** below, put it where it can stay, and run it. It is a single file with everything in it, so nothing else has
to be installed. The app is not code-signed, so Windows may say *"Windows protected your PC"*. Click **More info**, then **Run anyway**.

The app never goes online, so it doesn't look for updates either. To get a new version, quit the app and replace the file.

It was built by GitHub from the code in this repository, not on somebody's computer. To check that, run
``gh attestation verify GimmeTen.exe -R SreckoIvanovic/gimme-ten``.

Requires Windows 10 (19041+) or Windows 11, x64.

**SHA-256** ``GimmeTen.exe``: ``$((Get-FileHash $Exe -Algorithm SHA256).Hash)``
"@
