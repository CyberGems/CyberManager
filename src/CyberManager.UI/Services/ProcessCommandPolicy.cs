using CyberManager.Common.Models;
using CyberManager.Core.Engine;

namespace CyberManager.UI.Services;

internal static class ProcessCommandPolicy
{
    internal static bool IncludesCurrentProcess(ProcessInfo process) =>
        process.Pid == Environment.ProcessId ||
        (process.IsGroupParent && process.Children.Any(child => child.Pid == Environment.ProcessId));

    internal static bool IsProtectedSystemProcess(ProcessInfo process) =>
        ProcessProtection.IsProtected(process) ||
        (process.IsGroupParent && process.Children.Any(ProcessProtection.IsProtected));

    /// <summary>Actions refused before touching the process: self and Windows-protected processes.</summary>
    internal static bool BlocksAction(ProcessInfo process) =>
        IncludesCurrentProcess(process) || IsProtectedSystemProcess(process);

    /// <summary>
    /// For a group, only the roots of the grouped parent chains need a tree kill: their
    /// descendants are grouped with them and die as part of the same tree. Killing the
    /// synthetic parent PID alone would leave every sibling alive.
    /// </summary>
    internal static List<int> ResolveKillTreeRoots(ProcessInfo process)
    {
        if (!process.IsGroupParent || process.Children.Count == 0)
            return [process.Pid];

        var childPids = process.Children.Select(child => child.Pid).ToHashSet();
        var roots = process.Children
            .Where(child => child.Pid == child.ParentPid || !childPids.Contains(child.ParentPid))
            .Select(child => child.Pid)
            .Distinct()
            .ToList();
        if (roots.Count > 0) return roots;

        // A cyclic parent chain inside the group has no natural root; try every child.
        return process.Children.Select(child => child.Pid).Distinct().ToList();
    }

    /// <summary>
    /// Marks the grouped children whose ancestor root was terminated with its full tree.
    /// A fallback result only killed the root, so its descendants are left untouched.
    /// </summary>
    internal static void ExpandKillTreeResults(
        ProcessInfo process,
        IReadOnlyCollection<int> roots,
        IDictionary<int, ProcessActions.ActionResult> results)
    {
        if (!process.IsGroupParent || process.Children.Count == 0) return;

        var byPid = new Dictionary<int, ProcessInfo>();
        foreach (var child in process.Children) byPid.TryAdd(child.Pid, child);

        var rootSet = roots.ToHashSet();
        foreach (var child in process.Children)
        {
            if (results.ContainsKey(child.Pid)) continue;

            var current = child;
            var visited = new HashSet<int>();
            while (visited.Add(current.Pid))
            {
                if (rootSet.Contains(current.Pid))
                {
                    if (results.TryGetValue(current.Pid, out var rootResult) &&
                        rootResult.Succeeded && !rootResult.UsedFallback)
                    {
                        results[child.Pid] = rootResult;
                    }
                    break;
                }

                if (!byPid.TryGetValue(current.ParentPid, out var parent)) break;
                current = parent;
            }
        }
    }
}
