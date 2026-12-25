# The ways out of a break, taken like people take them: with Esc, with the mouse, with a finger, and without the camera. And where the
# keys go that somebody presses while the cover comes down. The keys and the clicks are real, so this is only for the computers that
# GitHub tests on.
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Pictures # a folder for pictures of the screen
)
if (-not $env:CI) { throw 'This would type and click on whatever is open.' }
. "$PSScriptRoot/checks.ps1"
$Exe = Resolve-Path $Exe
Add-Type @'
using System; using System.ComponentModel; using System.Runtime.InteropServices; using System.Text; using System.Threading;
public static class Hands
{
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, int flags, IntPtr extra);
    [DllImport("user32.dll")] private static extern void mouse_event(int what, int x, int y, int data, IntPtr extra);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr length, StringBuilder text);
    /// <summary>What is written in the only text box of a window.</summary>
    public static string Read(IntPtr window)
    {
        var text = new StringBuilder(5000);
        SendMessage(FindWindowEx(window, IntPtr.Zero, null, null), 0x0D, (IntPtr)text.Capacity, text);
        return text.ToString();
    }
    public static void Key(byte key, bool down) { keybd_event(key, 0, down ? 0 : 2, IntPtr.Zero); }
    public static void Mouse(int x, int y, bool down) { SetCursorPos(x, y); mouse_event(down ? 2 : 4, 0, 0, 0, IntPtr.Zero); }

    public struct Point { public int X, Y; }
    public struct Area { public int Left, Top, Right, Bottom; }
    public struct Pointer
    {
        public int Kind; public uint Id, Frame; public int Flags; public IntPtr Source, Target;
        public Point Pixel, Himetric, RawPixel, RawHimetric;
        public uint Time, History; public int Data; public uint Keys; public ulong Counter; public int Change;
    }
    public struct Touch { public Pointer Pointer; public int Flags, Mask; public Area Contact, RawContact; public uint Orientation, Pressure; }
    public struct Input { public int Kind; public Touch Touch; }
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr CreateSyntheticPointerDevice(int kind, uint fingers, int look);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool InjectSyntheticPointerInput(IntPtr device, [In] Input[] input, uint count);
    private const int Touching = 2;
    private static IntPtr screen;
    private static Thread finger;
    private static volatile bool lifted;
    private static Exception problem;

    /// <summary>From now on this computer has a touch screen.</summary>
    public static void AddTouchScreen()
    {
        screen = CreateSyntheticPointerDevice(Touching, 1, 1);
        if (screen == IntPtr.Zero) throw new Win32Exception();
    }
    private static void Touches(int x, int y, int flags)
    {
        var touch = new Touch { Pointer = new Pointer { Kind = Touching, Flags = flags, Pixel = new Point { X = x, Y = y } }, Mask = 1 };
        touch.Contact = new Area { Left = x - 4, Top = y - 4, Right = x + 4, Bottom = y + 4 };
        if (!InjectSyntheticPointerInput(screen, new[] { new Input { Kind = Touching, Touch = touch } }, 1)) throw new Win32Exception();
    }
    /// <summary>A finger that stays where it is. Windows forgets one that doesn't keep saying that it is still there.</summary>
    public static void Press(int x, int y)
    {
        lifted = false;
        Touches(x, y, 0x10006); // down
        finger = new Thread(() =>
        {
            try
            {
                while (!lifted) { Thread.Sleep(20); Touches(x, y, 0x20006); } // still there
                Touches(x, y, 0x40000); // up
            }
            catch (Exception ex) { problem = ex; }
        });
        finger.Start();
    }
    public static void Lift() { lifted = true; finger.Join(); if (problem != null) throw problem; }
}
'@

# Another program, in which somebody is typing. It also shows an Esc, as "!".
$other = Start-Process powershell.exe -PassThru -NoNewWindow -ArgumentList '-NoProfile', '-EncodedCommand', ([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes(@'
Add-Type -AssemblyName System.Windows.Forms
$form = New-Object Windows.Forms.Form -Property @{ Text = 'A letter'; Width = 700; Height = 400; StartPosition = 'CenterScreen'; KeyPreview = $true }
$text = New-Object Windows.Forms.TextBox -Property @{ Multiline = $true; Dock = 'Fill'; Text = 'Hello' }
$form.Controls.Add($text)
$form.add_KeyDown({ if ($_.KeyCode -eq 'Escape') { $text.AppendText('!') } })
[Windows.Forms.Application]::Run($form)
'@)))
$letter = Wait-Window $other 'A letter'
Assert ([Hands]::Read($letter) -eq 'Hello') 'The letter can not be read.'

# Where the middle of something is on the cover.
function Get-Place([string]$Name) {
    $cover = Wait-Window $app 'Gimme Ten'
    $part = @(Find-Part $cover $Name)
    Assert ($part.Count -eq 1) "There is no '$Name' on the cover."
    $area = $part[0].Current.BoundingRectangle
    [int]($area.X + $area.Width / 2), [int]($area.Y + $area.Height / 2)
}

# A break of the finished app, and what somebody does in it.
function Invoke-Break([string]$Name, [string]$End, [scriptblock]$Act, [string]$Camera = '--no-camera') {
    "--- $Name"
    $script:data = New-Folder
    $area = New-Object Native.Windows+Area
    $null = [Native.Windows]::GetWindowRect($letter, [ref]$area)
    foreach ($down in $true, $false) { [Hands]::Mouse(($area.Left + $area.Right) / 2, ($area.Top + $area.Bottom) / 2, $down) }
    Wait-Until { [Hands]::GetForegroundWindow() -eq $letter } 10 'The other program is not in front.'
    $before = [Hands]::Read($letter)
    $app = Start-App '--demo', '--mute', $Camera
    try {
        . $Act
        Assert ($app.WaitForExit(20000)) 'The break did not end.'
        Assert ((Measure-Log "Break ended: $End") -eq 1) "The break did not end as '$End'."
        Assert ($app.ExitCode -eq 0) "The app ended with code $($app.ExitCode)."
        Assert ([Hands]::GetForegroundWindow() -eq $letter) 'The other program did not get the keyboard back.'
        Assert (-not [Hands]::Read($letter).Contains('!')) 'It got an Esc that was meant for the break.'
        'The other program has the keyboard again.'
    }
    finally {
        if (-not $app.HasExited) { Stop-Process -Id $app.Id -Force; $app.WaitForExit() }
        try { Show-Log } finally { Remove-Item $data -Recurse -Force }
    }
}

# Holds something down until the break ends, and a moment longer. That has to take three seconds.
function Wait-Skip([scriptblock]$Hold, [string]$Picture) {
    $Meanwhile = $Hold
    $clock = [Diagnostics.Stopwatch]::StartNew()
    Wait-Seconds 2
    Save-Screen $Picture
    Assert (-not (Measure-Log 'Break ended')) 'It ended too soon.'
    Wait-Log 'Break ended: Skipped' 4
    'Held for {0:0.0} s.' -f $clock.Elapsed.TotalSeconds
    Wait-Seconds 1
}

$escape = 0x1B
try {
    Invoke-Break 'typing when the cover comes, and then Esc' 'Skipped' {
        $typed = New-Object Collections.Generic.List[DateTime]
        for ($after = 0; $after -lt 40 -and $typed.Count -lt 500; ) {
            foreach ($down in $true, $false) { [Hands]::Key(0x58, $down) }
            $typed.Add((Get-Date))
            if (Measure-Log 'Keyboard taken') { $after++ }
            Start-Sleep -Milliseconds 30
        }
        $begin, $taken = foreach ($line in 'Break: 3 squats', 'Keyboard taken') { [DateTime]::Parse((@(Get-Log $line)[0]).Substring(0, 23), [Globalization.CultureInfo]::InvariantCulture) }
        $arrived = [Hands]::Read($letter).Length - $before.Length
        $sooner, $until = foreach ($time in $begin, $taken) { @($typed | Where-Object { $_ -lt $time }).Count }
        "$($typed.Count) letters: $sooner before the break and $($until - $sooner) until it had the keyboard. $arrived arrived."
        Assert ($arrived -ge $sooner - 1) 'Even before the break not all of them arrived.'
        Assert ($arrived -le $until + 1) 'Letters went into the program below the cover.'

        '  Esc, but only for two seconds'
        $Meanwhile = { [Hands]::Key($escape, $true) } # a key that is held down repeats itself
        Wait-Seconds 2
        $Meanwhile = { }
        [Hands]::Key($escape, $false)
        Wait-Seconds 1
        Assert (-not (Measure-Log 'Break ended')) 'Two seconds were enough.'

        '  Esc for as long as it takes'
        try { Wait-Skip { [Hands]::Key($escape, $true) } 'out-escape' } finally { [Hands]::Key($escape, $false) }
    }
    Invoke-Break 'the mouse' 'Skipped' {
        Wait-Log 'Keyboard taken' 15
        Wait-Seconds 2
        $x, $y = Get-Place 'Hold Esc to skip'
        [Hands]::Mouse($x, $y, $true)
        try { Wait-Skip { } 'out-mouse' } finally { [Hands]::Mouse($x, $y, $false) }
    }
    # Windows for servers doesn't care about fingers until this service runs. Everybody else has it running.
    foreach ($service in Get-Service TabletInputService, TextInputManagementService -ErrorAction SilentlyContinue) {
        "$($service.Name): $($service.Status), $($service.StartType)"
        if ($service.Status -ne 'Running') { $service | Set-Service -StartupType Manual -PassThru | Start-Service }
    }
    [Hands]::AddTouchScreen()
    Invoke-Break 'a finger' 'Skipped' {
        Wait-Log 'Keyboard taken' 15
        Wait-Seconds 2
        $x, $y = Get-Place 'Hold Esc to skip'
        [Hands]::Press($x, $y)
        try { Wait-Skip { } 'out-finger' } finally { [Hands]::Lift() }
    }
    Invoke-Break 'nobody in the picture, so without the camera' 'OnHonor, 3 squats' -Camera '--no-camera=nobody' {
        Wait-Log 'Keyboard taken' 15
        Wait-Until { @(Find-Part (Wait-Window $app 'Gimme Ten') 'Do them without the camera').Count -eq 1 } 25 'The squats were not offered without the camera.'
        Wait-Seconds 1
        Save-Screen 'out-offer'
        foreach ($key in 0x09, 0x0D) { # Tab and Enter
            foreach ($down in $true, $false) { [Hands]::Key($key, $down) }
            Wait-Seconds 0.5
        }
        Wait-Log 'Camera off' 3
        Wait-Seconds 2
        Save-Screen 'out-without-camera'
        Wait-Log 'Break ended: OnHonor' 25
    }
}
finally { Stop-Process -Id $other.Id -Force -ErrorAction SilentlyContinue }
