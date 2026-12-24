# Removes the app, its shortcut, its settings and its statistics.
$ErrorActionPreference = 'SilentlyContinue'
$dest = Join-Path $env:LOCALAPPDATA 'Programs\GimmeTen'

Get-Process GimmeTen | Where-Object { $_.Path -eq (Join-Path $dest 'GimmeTen.exe') } | Stop-Process -Force
Start-Sleep -Milliseconds 800

Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'GimmeTen'
Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run' -Name 'GimmeTen'
Remove-Item (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Gimme Ten.lnk') -Force
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\GimmeTen' -Recurse -Force
Remove-Item (Join-Path $env:APPDATA 'GimmeTen') -Recurse -Force

# This script is in the folder too, so the folder goes a moment after the script has ended.
Start-Process cmd.exe -WindowStyle Hidden -ArgumentList "/c timeout /t 2 /nobreak >nul & rmdir /s /q `"$dest`""

Add-Type -AssemblyName PresentationFramework
[System.Windows.MessageBox]::Show('Gimme Ten has been uninstalled.', 'Gimme Ten') | Out-Null
