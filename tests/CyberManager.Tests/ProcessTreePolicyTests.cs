using CyberManager.Common.Models;
using CyberManager.Core.Engine;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

public class ProcessTreePolicyTests
{
    [Fact]
    public void GroupKillTreeTargetsOnlyTheRootsOfTheGroupedChains()
    {
        var group = CreateGroup(
            (100, 50), // root instance
            (101, 100), // child of instance 100
            (102, 60), // second root instance
            (103, 102)); // child of instance 102

        Assert.Equal([100, 102], ProcessCommandPolicy.ResolveKillTreeRoots(group));
    }

    [Fact]
    public void NonGroupKillTreeTargetsTheSelectedProcess()
    {
        var process = new ProcessInfo { Pid = 77, Name = "Sample.exe" };
        Assert.Equal([77], ProcessCommandPolicy.ResolveKillTreeRoots(process));
    }

    [Fact]
    public void SuccessfulTreeResultsMarkGroupedDescendantsButFallbackAndFailuresDoNot()
    {
        var group = CreateGroup(
            (100, 50),
            (101, 100),
            (102, 60),
            (103, 102));
        var roots = ProcessCommandPolicy.ResolveKillTreeRoots(group);
        var results = new Dictionary<int, ProcessActions.ActionResult>
        {
            [100] = new(true),
            [102] = new(true, "root only", UsedFallback: true)
        };

        ProcessCommandPolicy.ExpandKillTreeResults(group, roots, results);

        Assert.True(results[101].Succeeded);
        Assert.False(results[101].UsedFallback);
        Assert.False(results.ContainsKey(103));
    }

    [Fact]
    public void FailedTreeResultDoesNotMarkItsDescendants()
    {
        var group = CreateGroup((100, 50), (101, 100));
        var roots = ProcessCommandPolicy.ResolveKillTreeRoots(group);
        var results = new Dictionary<int, ProcessActions.ActionResult>
        {
            [100] = new(false, "Access denied")
        };

        ProcessCommandPolicy.ExpandKillTreeResults(group, roots, results);

        Assert.False(results.ContainsKey(101));
    }

    private static ProcessInfo CreateGroup(params (int Pid, int ParentPid)[] children) => new()
    {
        Pid = children[0].Pid,
        Name = "Sample.exe",
        IsGroupParent = true,
        Children = children.Select(child => new ProcessInfo
        {
            Pid = child.Pid,
            ParentPid = child.ParentPid,
            Name = "Sample.exe"
        }).ToList()
    };
}
