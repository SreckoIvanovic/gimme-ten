# The app as it comes from the Store: builds the package, installs it, tries out what works differently in there, and removes it
# again. For that, its own certificate has to be trusted, so this is only for the computers that GitHub tests on.
param([string]$Pictures) # a folder for pictures of the screen
if (-not $env:CI) { throw 'This would trust a certificate and install the package.' }
. "$PSScriptRoot/checks.ps1"
$root = Split-Path $PSScriptRoot
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Package
{
    [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivation { void ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string app, [MarshalAs(UnmanagedType.LPWStr)] string switches, int options, out int process); }
    [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")] private class Activation { }
    /// <summary>What the Start menu does, but with switches.</summary>
    public static int Start(string app, string switches)
    {
        int process;
        ((IActivation)new Activation()).ActivateApplication(app, switches, 0, out process);
        return process;
    }
}
'@

'--- the package'
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'store/Build-Msix.ps1')
Assert ($LASTEXITCODE -eq 0) 'The package was not built.'
$file = Get-Item (Join-Path $root 'store/out/*.msix')
$identity = ([xml](Get-Content (Join-Path $root 'store/AppxManifest.xml'))).Package.Identity
$certificate = New-SelfSignedCertificate -Type CodeSigningCert -Subject $identity.Publisher -CertStoreLocation Cert:\CurrentUser\My
$public = Join-Path (New-Folder) 'gimme-ten.cer'
$null = Export-Certificate -Cert $certificate -FilePath $public
$null = Import-Certificate -FilePath $public -CertStoreLocation Cert:\LocalMachine\TrustedPeople
$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" | Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
& $signtool.FullName sign /fd SHA256 /sha1 $certificate.Thumbprint $file.FullName
Assert ($LASTEXITCODE -eq 0) 'The package was not signed.'
Add-AppxPackage $file.FullName
$package = Get-AppxPackage $identity.Name
Assert ($null -ne $package) 'The package is not installed.'
"$($package.PackageFullName), $($package.SignatureKind)"
$data = Join-Path $env:LOCALAPPDATA "Packages\$($package.PackageFamilyName)\LocalState"
function Start-Packaged([string]$Switches) {
    $app = Get-Process -Id ([Package]::Start("$($package.PackageFamilyName)!GimmeTen", "--no-camera --mute $Switches"))
    $null = $app.Handle
    $app
}
function Invoke-Button($Window, [string]$Name) { (Find-Part $Window $Name)[0].GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }

# On a server nobody has said yet whether apps may use a camera at all, and that counts as a no. This one has no camera, but Windows
# shall ask about it like it does at home.
foreach ($hive in 'HKLM:', 'HKCU:') {
    $key = "$hive\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam"
    "$hive had $((Get-ItemProperty $key -ErrorAction SilentlyContinue).Value)"
    if (-not (Test-Path $key)) { $null = New-Item $key -Force }
    Set-ItemProperty $key Value Allow
}

try {
    '--- signing out while the first window is open'
    $app = Start-Packaged
    $null = Wait-Window $app 'Gimme Ten'
    Invoke-SignOut $app
    Assert ($app.WaitForExit(10000)) 'It keeps running.'
    Wait-Log 'Exit \(code 0\)' 5
    Assert (-not (Measure-Log 'Asked for')) 'It asked for the camera while it was closing.'

    '--- the first start'
    $app = Start-Packaged
    $window = Wait-Window $app 'Gimme Ten'
    Save-Screen 'package-welcome'
    Wait-Log 'The camera is ' 10 -Times 2
    Assert (-not (Measure-Log 'Denied')) 'It lost the camera before anybody could say something about it.'
    Invoke-Button $window 'Try it with 3 squats'
    Wait-Log 'Start with Windows: on' 10
    if (Measure-Log 'The camera is UserPromptRequired') { # not on older versions of Windows
        Wait-Seconds 3
        Save-Screen 'package-camera'
        Assert (-not (Measure-Log 'Break: ')) 'The break has begun before the question was answered.'
        # Windows hides its question from other programs, but not from the keyboard. At first "No" is marked.
        [Windows.Forms.SendKeys]::SendWait('{TAB}')
        Start-Sleep 1
        Save-Screen 'package-camera-yes'
        [Windows.Forms.SendKeys]::SendWait('{ENTER}')
        Wait-Log 'Asked for the camera, now it is Allowed' 10
    }
    Wait-Log 'Break ended: Completed, 3 squats' 40
    Wait-Seconds 3
    Assert (Test-Path (Join-Path $data 'settings.json')) 'The settings are somewhere else.'
    Assert (-not (Test-Path (Join-Path $env:APPDATA 'GimmeTen'))) 'It wrote something outside of its package.'

    '--- the settings and a break'
    $second = Start-Packaged
    $window = Wait-Window $app 'Gimme Ten settings'
    Assert ($second.WaitForExit(10000)) 'It runs twice.'
    $switch = (Find-Part $window 'Start with Windows')[0].GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
    Assert ($switch.Current.ToggleState -eq 'On') 'The settings do not know that it starts with Windows.'
    Save-Screen 'package-settings'
    $switch.Toggle()
    Wait-Log 'Start with Windows: off' 10
    Invoke-Button $window 'Try 3 squats'
    Wait-Log 'Break ended: Completed, 3 squats' 40 -Times 2
    Wait-Seconds 3
    Stop-Process -Id $app.Id -Force; $app.WaitForExit()

    '--- it hangs in a break, and starts again'
    $app = Start-Packaged '--hang'
    $null = Start-Packaged
    Invoke-Button (Wait-Window $app 'Gimme Ten settings') 'Try 3 squats'
    Wait-Log 'Watchdog: ' 40
    Assert ($app.WaitForExit(10000)) 'It still hangs.'
    Wait-Log 'Started \(pid \d+\).*--again' 20
    $again = Get-Process GimmeTen
    Assert (@($again).Count -eq 1) 'It does not run again.'
    Wait-Until { (Get-Log)[-1] -match 'The camera is ' } 10 'It started outside of its package.' # only a package has that line
}
finally {
    '--- the log'
    Write-Host ((Get-Log) -join "`n")
}

'--- removing it'
Remove-AppxPackage $package.PackageFullName
Wait-Until { -not (Get-Process GimmeTen -ErrorAction SilentlyContinue) } 10 'It still runs.'
Wait-Until { -not (Test-Path $data) } 20 'Its files are still there.'
'Nothing is left.'

'--- what Microsoft checks when it gets the package (Windows App Certification Kit)'
$kit = "${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\appcert.exe"
$report = Join-Path $(if ($Pictures) { (New-Item -ItemType Directory -Force $Pictures).FullName } else { New-Folder }) 'certification.xml'
& $kit reset | Out-Null
& $kit test -appxpackagepath $file.FullName -reportoutputpath $report | Select-Object -Last 5
Assert (Test-Path $report) 'The kit wrote no report.'
# One optional test always fails: "Blocked executables" finds names like "bash" and "cdB" in GimmeTen.exe. They aren't in the code of the app,
# so they come from .NET, which is part of that file. The app only starts itself again and opens the settings of Windows.
$found = ([xml](Get-Content $report -Raw)).REPORT
foreach ($test in $found.SelectNodes('//TEST')) {
    $result = $test.SelectSingleNode('RESULT').InnerText.Trim()
    "$result  $($test.NAME)$(if ($test.OPTIONAL -eq 'TRUE') { ' (optional)' })"
    if ($result -ne 'PASS') { $test.SelectNodes('.//MESSAGE') | Select-Object -First 10 | ForEach-Object { "      $($_.TEXT)" } }
}
"All in all: $($found.OVERALL_RESULT)"
Assert ($found.OVERALL_RESULT -ne 'FAIL') 'Microsoft would not take the package.'
Get-Process GimmeTen -ErrorAction SilentlyContinue | Stop-Process -Force
