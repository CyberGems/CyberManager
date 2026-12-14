using CyberManager.Common.Models;
using CyberManager.Core.Engine;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

public class ProcessSelfActionTests
{
    [Fact]
    public void LifecycleActionsRefuseTheHostingProcessBeforeOpeningHandlesOrLaunchingAnything()
    {
        var pid = Environment.ProcessId;
        ProcessActions.ActionResult[] results =
        [
            ProcessActions.TryKill(pid), ProcessActions.TryKillTree(pid),
            ProcessActions.TrySuspend(pid), ProcessActions.TryResume(pid),
            ProcessActions.TryRestart(pid, "")
        ];
        Assert.All(results, result =>
        {
            Assert.False(result.Succeeded);
            Assert.Equal(EngineErrorCodes.SelfActionUnavailable, result.ErrorCode);
        });
    }

    [Fact]
    public void SelfDetectionUsesPidAndIncludesAggregatedChildren()
    {
        var self = new ProcessInfo { Pid = Environment.ProcessId, Name = "Renamed.exe" };
        var other = new ProcessInfo { Pid = -1, Name = "CyberManager.exe" };
        Assert.True(ProcessCommandPolicy.IncludesCurrentProcess(self));
        Assert.False(ProcessCommandPolicy.IncludesCurrentProcess(other));
        other.Children = [self];
        Assert.False(ProcessCommandPolicy.IncludesCurrentProcess(other));
        other.IsGroupParent = true;
        Assert.True(ProcessCommandPolicy.IncludesCurrentProcess(other));
    }
}
