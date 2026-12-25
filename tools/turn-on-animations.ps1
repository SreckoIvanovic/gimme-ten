# Turns on animations in Windows. A server doesn't have them, but everybody else does. This is for the computers that GitHub tests on,
# which are thrown away afterwards.
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'This would change a setting of this computer.' }

Add-Type -Namespace Native -Name Look -MemberDefinition '[DllImport("user32.dll")] public static extern bool SystemParametersInfo(int action, int value, IntPtr on, int flags);'
if (-not [Native.Look]::SystemParametersInfo(0x1043, 0, [IntPtr]1, 0)) { throw 'Windows refused.' } # SPI_SETCLIENTAREAANIMATION
