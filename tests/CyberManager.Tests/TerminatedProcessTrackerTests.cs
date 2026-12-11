using CyberManager.Common.Models;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

public class TerminatedProcessTrackerTests
{
    [Fact]
    public void SuccessfulTerminationStaysHiddenWhileWindowsStillReportsTheIdentity()
    {
        var tracker = new TerminatedProcessTracker();
        var process = CreateProcess(42, DateTime.UnixEpoch);
        tracker.Mark(process);
        // Each refresh returns a new object and may still report Running long after termination.
        for (var refresh = 0; refresh < 20; refresh++)
            Assert.Empty(tracker.FilterSnapshot([CreateProcess(process.Pid, process.StartTime)]));
    }

    [Fact]
    public void ReusedPidDoesNotHideANewProcess()
    {
        var tracker = new TerminatedProcessTracker();
        var old = CreateProcess(42, DateTime.UnixEpoch);
        tracker.Mark(old);
        var replacement = CreateProcess(old.Pid, old.StartTime.AddMinutes(1));
        Assert.Same(replacement, Assert.Single(tracker.FilterSnapshot([replacement])));
    }

    [Fact]
    public void MissingIdentityIsReleasedAndUnrelatedProcessesRemainVisible()
    {
        var tracker = new TerminatedProcessTracker();
        var old = CreateProcess(42, DateTime.UnixEpoch);
        var other = CreateProcess(43, DateTime.UnixEpoch);
        tracker.Mark(old);
        Assert.Same(other, Assert.Single(tracker.FilterSnapshot([old, other])));
        Assert.Empty(tracker.FilterSnapshot([]));
        Assert.Same(old, Assert.Single(tracker.FilterSnapshot([old])));
    }

    private static ProcessInfo CreateProcess(int pid, DateTime startTime) => new()
    {
        Pid = pid, StartTime = startTime, Name = "CyberGems.Sample.exe", Status = "Running"
    };
}
