param(
    [ValidateRange(5, 60)][int]$WarmupSeconds = 15,
    [ValidateRange(10, 120)][int]$SampleSeconds = 30,
    [string]$OutputPath = 'tests/CyberManager.Tests/TestResults/gpu-prototype-ab.json',
    [ValidateSet(0, 1)][int[]]$Sequence = @(0, 1, 1, 0, 0, 1),
    [switch]$WaitForForeground
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$appPath = Join-Path $repoRoot 'src/CyberManager.UI/bin/Debug/net10.0-windows/CyberManager.exe'
$resultPath = [IO.Path]::GetFullPath((Join-Path $repoRoot $OutputPath))
$resultDirectory = Split-Path $resultPath -Parent
if (-not $resultPath.StartsWith((Join-Path $repoRoot 'tests/CyberManager.Tests/TestResults/'), [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Measurements must stay in the existing ignored TestResults directory.'
}
New-Item -ItemType Directory -Path $resultDirectory -Force | Out-Null
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class GpuBenchmarkClock {
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    public static long[] Read() {
        long idle, kernel, user;
        if (!GetSystemTimes(out idle, out kernel, out user)) throw new InvalidOperationException("GetSystemTimes failed");
        return new[] { idle, kernel + user };
    }
}
'@
function Stop-ReviewInstance {
    $existing = Get-CimInstance Win32_Process | Where-Object { $_.Name -eq 'CyberManager.exe' -and $_.ExecutablePath -eq $appPath }
    foreach ($instance in $existing) {
        $parent = Get-CimInstance Win32_Process -Filter "ProcessId=$($instance.ParentProcessId)"
        Stop-Process -Id $instance.ProcessId -Force
        Wait-Process -Id $instance.ProcessId -Timeout 10 -ErrorAction SilentlyContinue
        if ($parent.Name -eq 'dotnet.exe' -and $parent.CommandLine -like '*CyberManager.UI*') {
            Stop-Process -Id $parent.ProcessId -Force -ErrorAction SilentlyContinue
        }
    }
    $deadline = [DateTime]::UtcNow.AddSeconds(10)
    do {
        $remaining = @(Get-Process -Name CyberManager -ErrorAction SilentlyContinue)
        if ($remaining.Count -eq 0) { return }
        Start-Sleep -Milliseconds 200
    } while ([DateTime]::UtcNow -lt $deadline)
    throw 'A CyberManager instance remains; do not launch a second copy.'
}

$oldPrototype = $env:CYBERMANAGER_GPU_PROTOTYPE
$runs = [Collections.Generic.List[object]]::new()
$completed = $false
try {
    # Balanced ordering reduces monotonic warm-cache and workload trends. One instance at a time.
    for ($round = 0; $round -lt $Sequence.Count; $round++) {
        Stop-ReviewInstance
        $env:CYBERMANAGER_GPU_PROTOTYPE = [string]$Sequence[$round]
        Write-Output "ROUND $($round + 1)/$($Sequence.Count) GPU=$($Sequence[$round]) starting"
        $launch = Start-Process -FilePath dotnet -ArgumentList 'run --project src/CyberManager.UI/CyberManager.UI.csproj' -WorkingDirectory $repoRoot -WindowStyle Hidden -PassThru
        $deadline = [DateTime]::UtcNow.AddSeconds(60)
        $target = $null
        do {
            $target = Get-Process -Name CyberManager -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $appPath -and $_.MainWindowHandle -ne 0 } | Select-Object -First 1
            if ($target) { break }
            if ($launch.HasExited) { throw 'The exact review command exited before showing a usable window.' }
            Start-Sleep -Milliseconds 300
        } while ([DateTime]::UtcNow -lt $deadline)
        if (-not $target) { throw 'The review build did not reach a visible window.' }
        if ($WaitForForeground -and [GpuBenchmarkClock]::GetForegroundWindow() -ne $target.MainWindowHandle) {
            Write-Output "WAITING FOR FOREGROUND window=$($target.MainWindowHandle) pid=$($target.Id) before warmup"
            $focusDeadline = [DateTime]::UtcNow.AddSeconds(90)
            while ([GpuBenchmarkClock]::GetForegroundWindow() -ne $target.MainWindowHandle) {
                if ([DateTime]::UtcNow -gt $focusDeadline) { throw 'The review window never reached the foreground.' }
                Start-Sleep -Milliseconds 250
            }
        }
        Start-Sleep -Seconds $WarmupSeconds
        $target.Refresh()
        $startCpu = $previousCpu = $target.TotalProcessorTime.TotalMilliseconds
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $previousElapsed = 0
        $system = [GpuBenchmarkClock]::Read()
        $points = [Collections.Generic.List[object]]::new()
        $processCount = @(Get-Process).Count
        for ($second = 0; $second -lt $SampleSeconds; $second++) {
            Start-Sleep -Seconds 1
            $target.Refresh()
            if ($target.HasExited -or -not $target.Responding) { throw 'The measured window exited or stopped responding.' }
            $elapsed = $clock.Elapsed.TotalMilliseconds
            $cpu = $target.TotalProcessorTime.TotalMilliseconds
            $nextSystem = [GpuBenchmarkClock]::Read()
            $systemDelta = $nextSystem[1] - $system[1]
            $points.Add([pscustomobject]@{
                CpuPercent = ($cpu - $previousCpu) / ($elapsed - $previousElapsed) / [Environment]::ProcessorCount * 100
                WorkingSetMiB = $target.WorkingSet64 / 1MB
                PrivateCommitMiB = $target.PrivateMemorySize64 / 1MB
                SystemCpuPercent = $(if ($systemDelta -gt 0) { (1 - ($nextSystem[0] - $system[0]) / $systemDelta) * 100 } else { $null })
                Foreground = [GpuBenchmarkClock]::GetForegroundWindow() -eq $target.MainWindowHandle
            })
            $previousCpu = $cpu; $previousElapsed = $elapsed; $system = $nextSystem
        }
        $result = [pscustomobject]@{
            Round = $round + 1; GpuEnabled = [bool]$Sequence[$round]; DurationSeconds = $clock.Elapsed.TotalSeconds
            CpuPercent = ($previousCpu - $startCpu) / $previousElapsed / [Environment]::ProcessorCount * 100
            WorkingSetMiB = ($points | Measure-Object WorkingSetMiB -Average).Average
            PrivateCommitMiB = ($points | Measure-Object PrivateCommitMiB -Average).Average
            SystemCpuPercent = ($points | Measure-Object SystemCpuPercent -Average).Average
            ProcessCount = $processCount; Samples = $points.ToArray()
            ForegroundFraction = @($points | Where-Object Foreground).Count / $points.Count
        }
        $runs.Add($result)
        [pscustomobject]@{ LogicalProcessors = [Environment]::ProcessorCount; WarmupSeconds = $WarmupSeconds;
            SampleSeconds = $SampleSeconds; Command = 'dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj';
            Runs = $runs.ToArray() } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $resultPath -Encoding utf8
        Write-Output ("ROUND {0} complete GPU={1} CPU={2:F3}% WS={3:F1}MiB Private={4:F1}MiB SystemCPU={5:F1}%" -f $result.Round, $result.GpuEnabled, $result.CpuPercent, $result.WorkingSetMiB, $result.PrivateCommitMiB, $result.SystemCpuPercent)
    }
    $completed = $true
    Write-Output "RESULT $resultPath"
    Write-Output "The last measured instance (GPU=$($Sequence[-1])) remains visible with the normal profile."
}
finally {
    $env:CYBERMANAGER_GPU_PROTOTYPE = $oldPrototype
    if (-not $completed) { Stop-ReviewInstance }
}
