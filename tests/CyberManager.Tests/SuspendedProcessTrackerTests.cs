using CyberManager.Common.Models;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

public class SuspendedProcessTrackerTests
{
    [Fact]
    public void SuspendedStateSurvivesRefreshObjects()
    {
        var tracker = new SuspendedProcessTracker();
        var original = CreateProcess(42, DateTime.UnixEpoch);
        tracker.Mark(original);

        for (var refresh = 0; refresh < 5; refresh++)
        {
            var collected = CreateProcess(original.Pid, original.StartTime);
            tracker.Apply([collected]);
            Assert.Equal("Suspended", collected.Status);
        }
    }

    [Fact]
    public void ResumeClearsTheTrackedIdentity()
    {
        var tracker = new SuspendedProcessTracker();
        var process = CreateProcess(42, DateTime.UnixEpoch);
        tracker.Mark(process);
        tracker.Clear(process);

        var collected = CreateProcess(process.Pid, process.StartTime);
        tracker.Apply([collected]);
        Assert.Equal("Running", collected.Status);
    }

    [Fact]
    public void ReusedPidAndMissingProcessesAreReleased()
    {
        var tracker = new SuspendedProcessTracker();
        var old = CreateProcess(42, DateTime.UnixEpoch);
        tracker.Mark(old);

        var replacement = CreateProcess(old.Pid, old.StartTime.AddMinutes(1));
        tracker.Apply([replacement]);
        Assert.Equal("Running", replacement.Status);

        // The stale identity was pruned, so it cannot mark a future process with the old start time.
        var future = CreateProcess(old.Pid, old.StartTime);
        tracker.Apply([future]);
        Assert.Equal("Running", future.Status);
    }

    private static ProcessInfo CreateProcess(int pid, DateTime startTime) => new()
    {
        Pid = pid, StartTime = startTime, Name = "CyberGems.Sample.exe", Status = "Running"
    };
}
