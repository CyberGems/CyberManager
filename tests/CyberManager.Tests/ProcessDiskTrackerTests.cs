using CyberManager.Common.Models;
using CyberManager.Core.Engine;
using Xunit;

namespace CyberManager.Tests;

public class ProcessDiskTrackerTests
{
    [Fact]
    public void ComputesReadAndWriteRatesFromByteDeltas()
    {
        var tracker = new ProcessDiskTracker();
        var process = new ProcessInfo
        {
            Pid = 10,
            StartTime = DateTime.FromFileTimeUtc(1_000_000),
            DiskReadTotalBytes = 1_000,
            DiskWriteTotalBytes = 2_000
        };
        tracker.Update([process], timestamp: 1, timestampFrequency: 10);
        Assert.Equal(0, process.DiskReadBytesPerSecond);
        Assert.Equal(0, process.DiskWriteBytesPerSecond);

        process.DiskReadTotalBytes = 1_500;
        process.DiskWriteTotalBytes = 2_400;
        tracker.Update([process], timestamp: 11, timestampFrequency: 10);
        Assert.Equal(500, process.DiskReadBytesPerSecond, 6);
        Assert.Equal(400, process.DiskWriteBytesPerSecond, 6);
        Assert.Equal(900, process.DiskBytesPerSecond, 6);
    }

    [Fact]
    public void ReusedPidWithNewStartTimeDoesNotInheritPreviousTotals()
    {
        var tracker = new ProcessDiskTracker();
        var first = new ProcessInfo
        {
            Pid = 42,
            StartTime = DateTime.FromFileTimeUtc(1_000_000),
            DiskReadTotalBytes = 10_000_000
        };
        tracker.Update([first], timestamp: 1, timestampFrequency: 10);

        var reused = new ProcessInfo
        {
            Pid = 42,
            StartTime = DateTime.FromFileTimeUtc(2_000_000),
            DiskReadTotalBytes = 50_000_000
        };
        tracker.Update([reused], timestamp: 11, timestampFrequency: 10);
        Assert.Equal(0, reused.DiskReadBytesPerSecond);
        Assert.Equal(0, reused.DiskWriteBytesPerSecond);

        reused.DiskReadTotalBytes = 50_000_300;
        tracker.Update([reused], timestamp: 21, timestampFrequency: 10);
        Assert.Equal(300, reused.DiskReadBytesPerSecond, 6);
    }

    [Fact]
    public void CounterResetIsAGapInsteadOfNegativeBytes()
    {
        var tracker = new ProcessDiskTracker();
        var process = new ProcessInfo { Pid = 7, DiskReadTotalBytes = 5_000, DiskWriteTotalBytes = 5_000 };
        tracker.Update([process], timestamp: 1, timestampFrequency: 10);

        process.DiskReadTotalBytes = 100;
        process.DiskWriteTotalBytes = 5_600;
        tracker.Update([process], timestamp: 11, timestampFrequency: 10);
        Assert.Equal(0, process.DiskReadBytesPerSecond);
        Assert.Equal(600, process.DiskWriteBytesPerSecond, 6);
        Assert.True(process.DiskBytesPerSecond > 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void SameOrMissingIntervalProducesNoRates(long secondTimestamp)
    {
        var tracker = new ProcessDiskTracker();
        var process = new ProcessInfo { Pid = 7, DiskReadTotalBytes = 5_000 };
        tracker.Update([process], timestamp: secondTimestamp, timestampFrequency: 10);
        process.DiskReadTotalBytes = 6_000;
        tracker.Update([process], timestamp: secondTimestamp, timestampFrequency: 10);
        Assert.Equal(0, process.DiskReadBytesPerSecond);
    }

    [Fact]
    public void ProcessesThatExitDropTheirBaseline()
    {
        var tracker = new ProcessDiskTracker();
        var exited = new ProcessInfo { Pid = 99, DiskReadTotalBytes = 1_000 };
        var live = new ProcessInfo { Pid = 100, DiskReadTotalBytes = 1_000 };
        tracker.Update([exited, live], timestamp: 1, timestampFrequency: 10);

        live.DiskReadTotalBytes = 1_100;
        tracker.Update([live], timestamp: 11, timestampFrequency: 10);
        Assert.Equal(100, live.DiskReadBytesPerSecond, 6);
        // A new process reusing the old PID with the same start time still starts from zero.
        var fresh = new ProcessInfo { Pid = 99, DiskReadTotalBytes = 900_000 };
        tracker.Update([live, fresh], timestamp: 21, timestampFrequency: 10);
        Assert.Equal(0, fresh.DiskReadBytesPerSecond);
        Assert.Equal(0, live.DiskReadBytesPerSecond);
    }
}
