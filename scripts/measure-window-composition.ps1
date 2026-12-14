param(
    [Parameter(Mandatory)][int]$TargetPid,
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Label,
    [ValidateRange(10, 300)][int]$Seconds = 30
)
$ErrorActionPreference = 'Stop'
# Read-only diagnostics. Launch, warming, foreground activation and A/B order are
# deliberately separate, so this script cannot change the measured workload.
if (-not ('CompositionSampleNative' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class CompositionSampleNative {
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll", EntryPoint="GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    public static long[] SystemTimes() {
        long idle, kernel, user;
        if (!GetSystemTimes(out idle, out kernel, out user)) throw new InvalidOperationException("GetSystemTimes failed");
        return new[] { idle, kernel + user };
    }
}
'@
}
$target = Get-Process -Id $TargetPid
if ($target.ProcessName -ne 'CyberManager') { throw 'Target must be CyberManager.' }
$hwnd = $target.MainWindowHandle
if ($hwnd -eq [IntPtr]::Zero) { throw 'CyberManager must have a visible main window.' }
function Read-Geometry {
    $bounds = [CompositionSampleNative+Rect]::new()
    if (-not [CompositionSampleNative]::GetClientRect($hwnd, [ref]$bounds)) { throw 'GetClientRect failed.' }
    [pscustomobject]@{
        Dpi = [CompositionSampleNative]::GetDpiForWindow($hwnd)
        Width = $bounds.Right; Height = $bounds.Bottom
        Layered = ([CompositionSampleNative]::GetWindowLongPtr($hwnd, -20).ToInt64() -band 0x80000) -ne 0
    }
}
$geometry = Read-Geometry
$previousCpu = $target.TotalProcessorTime.TotalMilliseconds
$initialCpu = $previousCpu
$previousElapsed = 0
$system = [CompositionSampleNative]::SystemTimes()
$clock = [Diagnostics.Stopwatch]::StartNew()
$points = for ($i = 0; $i -lt $Seconds; $i++) {
    Start-Sleep -Seconds 1
    $target.Refresh()
    if ($target.HasExited) { throw 'CyberManager exited during sampling.' }
    $elapsed = $clock.Elapsed.TotalMilliseconds
    $cpu = $target.TotalProcessorTime.TotalMilliseconds
    $nextSystem = [CompositionSampleNative]::SystemTimes()
    $current = Read-Geometry
    [pscustomobject]@{
        Cpu = ($cpu - $previousCpu) / ($elapsed - $previousElapsed) / [Environment]::ProcessorCount * 100
        ResidentMiB = $target.WorkingSet64 / 1MB
        PrivateMiB = $target.PrivateMemorySize64 / 1MB
        SystemCpu = (1 - ($nextSystem[0] - $system[0]) / ($nextSystem[1] - $system[1])) * 100
        Foreground = [CompositionSampleNative]::GetForegroundWindow() -eq $hwnd
        Minimized = [CompositionSampleNative]::IsIconic($hwnd)
        GeometryStable = ($current | ConvertTo-Json -Compress) -eq ($geometry | ConvertTo-Json -Compress)
    }
    $previousCpu = $cpu; $previousElapsed = $elapsed; $system = $nextSystem
}
$clock.Stop()
$result = [pscustomobject]@{
    Label = $Label; Seconds = $Seconds; LogicalProcessors = [Environment]::ProcessorCount
    Geometry = $geometry
    Cpu = ($previousCpu - $initialCpu) / $previousElapsed / [Environment]::ProcessorCount * 100
    ResidentMiB = ($points.ResidentMiB | Measure-Object -Average).Average
    PrivateMiB = ($points.PrivateMiB | Measure-Object -Average).Average
    SystemCpu = ($points.SystemCpu | Measure-Object -Average).Average
    Foreground = @($points | Where-Object Foreground).Count / $Seconds
    Comparable = @($points | Where-Object { -not $_.Foreground -or $_.Minimized -or -not $_.GeometryStable }).Count -eq 0
    Points = $points
}
$outputDirectory = Join-Path $PSScriptRoot '../tests/CyberManager.Tests/TestResults/window-composition'
[void][System.IO.Directory]::CreateDirectory($outputDirectory)
$result | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $outputDirectory "$Label.json")
$result | Select-Object -ExcludeProperty Points | ConvertTo-Json -Depth 3
if (-not $result.Comparable) { Write-Warning 'Foreground, minimization or window geometry changed; do not use this sample for an A/B claim.' }
