using CyberManager.Common.Models;

namespace CyberManager.UI.Services;

/// <summary>Suppresses successfully terminated identities until the collector stops reporting them.</summary>
internal sealed class TerminatedProcessTracker
{
    private readonly HashSet<(int Pid, DateTime StartTime)> _terminated = [];

    internal void Mark(ProcessInfo process) => _terminated.Add((process.Pid, process.StartTime));

    internal List<ProcessInfo> FilterSnapshot(IReadOnlyCollection<ProcessInfo> snapshot)
    {
        var present = snapshot.Select(process => (process.Pid, process.StartTime)).ToHashSet();
        _terminated.IntersectWith(present);
        return snapshot.Where(process => !_terminated.Contains((process.Pid, process.StartTime))).ToList();
    }
}
