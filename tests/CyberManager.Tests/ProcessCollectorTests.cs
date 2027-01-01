using CyberManager.Common.Models;
using CyberManager.Core.Engine;
using Xunit;

namespace CyberManager.Tests;

public class ProcessCollectorTests
{
    [Fact]
    public void Collect_ReturnsProcesses()
    {
        var collector = new ProcessCollector();
        var result = collector.Collect();
        Assert.NotNull(result);
        Assert.NotEmpty(result);
    }

    [Fact]
    public void Collect_ContainsCurrentProcess()
    {
        var collector = new ProcessCollector();
        var result = collector.Collect();
        var currentPid = Environment.ProcessId;
        Assert.Contains(result, p => p.Pid == currentPid);
    }

    [Fact]
    public void Collect_CpuPercent_IsWithinValidRange()
    {
        var collector = new ProcessCollector();
        var first = collector.Collect();

        // The percentage is a delta over wall time, so the sample pair needs the process's
        // own CPU time to move in between. Polling that observable replaces the wall-clock
        // sleep: a loaded runner cannot make the gap meaningless, and the deadline bounds
        // the wait on an idle one.
        using var current = System.Diagnostics.Process.GetCurrentProcess();
        var cpuBefore = current.TotalProcessorTime;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 2000 &&
               current.TotalProcessorTime - cpuBefore < TimeSpan.FromMilliseconds(5))
        {
            Thread.Sleep(10);
            current.Refresh();
        }

        var second = collector.Collect();
        foreach (var p in second)
        {
            Assert.InRange(p.CpuPercent, 0, 100);
        }
    }

    [Fact]
    public void Collect_CpuPercent_NoInflation()
    {
        var tracker = new ProcessCpuTracker();
        var processes = new List<ProcessInfo>
        {
            new() { Pid = 10, StartTime = DateTime.FromFileTimeUtc(1_000_000), CpuTimeTicks = 0 },
            new() { Pid = 11, StartTime = DateTime.FromFileTimeUtc(2_000_000), CpuTimeTicks = 0 }
        };

        tracker.Update(processes, timestamp: 1, timestampFrequency: 10, processorCount: 1);
        processes[0].CpuTimeTicks = 6_000_000;
        processes[1].CpuTimeTicks = 4_000_000;
        tracker.Update(processes, timestamp: 11, timestampFrequency: 10, processorCount: 1);

        Assert.Equal(100, processes.Sum(p => p.CpuPercent), precision: 6);
    }

    [Fact]
    public void ProcessCpuTracker_DoesNotReuseCpuDeltaAcrossPidReuse()
    {
        var tracker = new ProcessCpuTracker();
        var first = new List<ProcessInfo>
        {
            new() { Pid = 42, StartTime = DateTime.FromFileTimeUtc(1_000_000), CpuTimeTicks = 10_000_000 }
        };
        tracker.Update(first, timestamp: 1, timestampFrequency: 10, processorCount: 1);

        var replacement = new List<ProcessInfo>
        {
            new() { Pid = 42, StartTime = DateTime.FromFileTimeUtc(2_000_000), CpuTimeTicks = 20_000_000 }
        };
        tracker.Update(replacement, timestamp: 11, timestampFrequency: 10, processorCount: 1);

        Assert.Equal(0, replacement[0].CpuPercent);
    }

    [Fact]
    public void Collect_Pid_IsNonNegative()
    {
        var collector = new ProcessCollector();
        var result = collector.Collect();
        foreach (var p in result)
        {
            Assert.True(p.Pid >= 0, $"PID should be non-negative, got {p.Pid}");
        }
    }

    [Fact]
    public void Collect_Name_IsNotEmpty()
    {
        var collector = new ProcessCollector();
        var result = collector.Collect();
        foreach (var p in result)
        {
            Assert.False(string.IsNullOrEmpty(p.Name), "Process name should not be empty");
        }
    }

    [Fact]
    public async Task CollectAsync_ReturnsProcesses()
    {
        var collector = new ProcessCollector();
        var asyncResult = await collector.CollectAsync();
        Assert.NotNull(asyncResult);
        Assert.NotEmpty(asyncResult);
        var currentPid = Environment.ProcessId;
        Assert.Contains(asyncResult, p => p.Pid == currentPid);
    }

    [Fact]
    public void Collect_CancelledToken_ThrowsBeforeCollecting()
    {
        var collector = new ProcessCollector();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => collector.Collect(cts.Token));
    }

    [Fact]
    public void Collect_ReportsPerProcessDiskTotalsFromTheSameSnapshot()
    {
        var collector = new ProcessCollector();
        var first = collector.Collect().Single(process => process.Pid == Environment.ProcessId);

        // Writing a temporary file moves the process's own I/O byte counters; reading them
        // must not need a second syscall, because they travel in the process snapshot.
        var path = Path.Combine(Path.GetTempPath(), $"cybergems-disk-{Guid.NewGuid():N}.bin");
        try
        {
            File.WriteAllBytes(path, new byte[4 * 1024 * 1024]);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }

        var second = collector.Collect().Single(process => process.Pid == Environment.ProcessId);
        Assert.True(second.DiskWriteTotalBytes > first.DiskWriteTotalBytes,
            $"write total did not grow: {first.DiskWriteTotalBytes} -> {second.DiskWriteTotalBytes}");
        Assert.True(second.DiskReadTotalBytes >= first.DiskReadTotalBytes);
        Assert.True(second.DiskWriteBytesPerSecond > 0, "the disk tracker did not compute a write rate");
    }
}
