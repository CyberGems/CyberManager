using System.Collections.Specialized;
using CyberManager.Common.Models;
using CyberManager.UI.ViewModels;
using Xunit;

namespace CyberManager.Tests;

public class ProcessListReconciliationTests
{
    private static readonly DateTime Started = new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc);
    private static ProcessInfo Process(int pid, double cpu = 0) => new() { Pid = pid, StartTime = Started, Name = $"CyberGems-{pid}", CpuPercent = cpu };

    [Fact]
    public void SortingMovesExistingRowsWithoutReplacingBindingsOrSelectionTargets()
    {
        var model = new ProcessListViewModel();
        var original = Enumerable.Range(1, 100).Select(pid => Process(pid)).ToArray();
        model.Update(original);
        var actions = new List<NotifyCollectionChangedAction>();
        model.Items.CollectionChanged += (_, args) => actions.Add(args.Action);
        var next = Enumerable.Range(1, 100).Reverse().Select(pid => Process(pid, pid)).ToArray();
        model.Update(next);
        for (var index = 0; index < original.Length; index++)
        {
            Assert.Same(original[99 - index], model.Items[index]);
            Assert.Equal(100 - index, model.Items[index].CpuPercent);
        }
        Assert.NotEmpty(actions);
        Assert.All(actions, action => Assert.Equal(NotifyCollectionChangedAction.Move, action));
    }

    [Fact]
    public void PidReuseReplacesOnlyTheReusedIdentityWhileOtherRowsSurvive()
    {
        var model = new ProcessListViewModel();
        var first = Process(1); var stable = Process(2);
        model.Update([first, stable]);
        var reused = Process(1); reused.StartTime = Started.AddMinutes(1);
        model.Update([Process(2, 10), reused, Process(3)]);
        Assert.Same(stable, model.Items[0]);
        Assert.Same(reused, model.Items[1]);
        Assert.DoesNotContain(first, model.Items);
        Assert.Equal(10, stable.CpuPercent);
    }

    [Fact]
    public void GroupRowSurvivesRepresentativePidChangesAndExpandedChildrenStayDistinct()
    {
        var model = new ProcessListViewModel();
        var group = Process(1); group.Name = "CyberGems"; group.IsGroupParent = true;
        var child = Process(1); child.IsGroupChild = true;
        model.Update([group, child]);
        var replacement = Process(2, 20); replacement.Name = "CyberGems"; replacement.IsGroupParent = true;
        var updatedChild = Process(1, 5); updatedChild.IsGroupChild = true;
        model.Update([replacement, updatedChild]);
        Assert.Same(group, model.Items[0]);
        Assert.Same(child, model.Items[1]);
        Assert.Equal(2, group.Pid);
        Assert.Equal(20, group.CpuPercent);
        Assert.Equal(5, child.CpuPercent);
    }
}
