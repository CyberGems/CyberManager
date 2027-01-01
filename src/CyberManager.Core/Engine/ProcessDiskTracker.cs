using CyberManager.Common.Models;

namespace CyberManager.Core.Engine;

/// <summary>
/// Computes per-process read and write throughput from two NT process snapshots. The raw
/// IoCounters come from the same NtQuerySystemInformation buffer the CPU and memory values
/// already use, so disk throughput costs no extra syscall. Start time is part of the identity
/// so a reused PID cannot inherit the previous process's totals.
/// </summary>
public sealed class ProcessDiskTracker
{
    private readonly Dictionary<ProcessIdentity, TransferTotals> _previous = new();
    private long _previousTimestamp;

    public void Update(IList<ProcessInfo> processes, long timestamp, long timestampFrequency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(timestampFrequency);

        var elapsedTicks = _previousTimestamp > 0 ? timestamp - _previousTimestamp : 0;
        var elapsedSeconds = elapsedTicks > 0 ? (double)elapsedTicks / timestampFrequency : 0;
        var current = new Dictionary<ProcessIdentity, TransferTotals>(processes.Count);

        foreach (var process in processes)
        {
            var identity = ProcessIdentity.From(process);
            current[identity] = new TransferTotals(process.DiskReadTotalBytes, process.DiskWriteTotalBytes);
            process.DiskReadBytesPerSecond = 0;
            process.DiskWriteBytesPerSecond = 0;

            if (elapsedSeconds <= 0 ||
                !_previous.TryGetValue(identity, out var previous))
            {
                continue;
            }

            // A counter that went backwards means the process restarted on the same identity
            // window; treat the sample as a gap rather than a burst of negative bytes.
            var readDelta = process.DiskReadTotalBytes - previous.Read;
            var writeDelta = process.DiskWriteTotalBytes - previous.Write;
            if (readDelta > 0) process.DiskReadBytesPerSecond = readDelta / elapsedSeconds;
            if (writeDelta > 0) process.DiskWriteBytesPerSecond = writeDelta / elapsedSeconds;
        }

        _previous.Clear();
        foreach (var pair in current)
        {
            _previous[pair.Key] = pair.Value;
        }

        _previousTimestamp = timestamp;
    }

    private readonly record struct TransferTotals(long Read, long Write);

    private readonly record struct ProcessIdentity(int Pid, long StartTimeFileTime)
    {
        public static ProcessIdentity From(ProcessInfo process)
        {
            var startTime = process.StartTime == default
                ? 0
                : process.StartTime.ToFileTimeUtc();
            return new ProcessIdentity(process.Pid, startTime);
        }
    }
}
