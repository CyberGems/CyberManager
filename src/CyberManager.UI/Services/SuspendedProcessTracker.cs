using CyberManager.Common.Models;

namespace CyberManager.UI.Services;

/// <summary>Keeps the suspended state the collector cannot report across refreshes.</summary>
internal sealed class SuspendedProcessTracker
{
    private readonly HashSet<(int Pid, DateTime StartTime)> _suspended = [];

    internal void Mark(ProcessInfo process) => _suspended.Add((process.Pid, process.StartTime));

    internal void Clear(ProcessInfo process) => _suspended.Remove((process.Pid, process.StartTime));

    internal void Apply(IReadOnlyCollection<ProcessInfo> snapshot)
    {
        if (_suspended.Count == 0) return;

        var present = snapshot.Select(process => (process.Pid, process.StartTime)).ToHashSet();
        _suspended.IntersectWith(present);
        foreach (var process in snapshot)
        {
            if (_suspended.Contains((process.Pid, process.StartTime)))
                process.Status = "Suspended";
        }
    }
}
