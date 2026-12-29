using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using CyberManager.Common.Models;

namespace CyberManager.Core.Engine;

public enum GpuMetricsStatus { WarmingUp, Ready, Unavailable }
public sealed record GpuProcessMeasurement(DateTime StartTime, GpuUsage Usage);
public sealed record GpuAdapterMeasurement(string Adapter, int PhysicalAdapter, GpuUsage? Usage)
{
    public GpuHardwareInfo? Hardware { get; init; }
    public ulong? DedicatedVideoMemoryUsedBytes { get; init; }
}
public sealed record GpuTelemetrySnapshot(GpuMetricsStatus Status, long Timestamp,
    IReadOnlyDictionary<int, GpuProcessMeasurement> Processes, int EngineInstances = 0, uint ErrorCode = 0)
{
    public IReadOnlyList<GpuAdapterMeasurement> Adapters { get; init; } = [];
    public GpuUsage? ForProcess(ProcessInfo process) => Status == GpuMetricsStatus.Ready &&
        Stopwatch.GetElapsedTime(Timestamp) <= TimeSpan.FromSeconds(3) && process.Status != "Exited" &&
        Processes.TryGetValue(process.Pid, out var value) && value.StartTime == process.StartTime ? value.Usage : null;
}

internal sealed record GpuCounterValue(string Instance, double Percent, uint Status = 0);
internal sealed record GpuMemoryCounterValue(string Instance, long Bytes, uint Status = 0);
internal sealed record GpuCounterFrame(GpuMetricsStatus Status, IReadOnlyList<GpuCounterValue> Values, uint ErrorCode = 0)
{
    public IReadOnlyList<GpuMemoryCounterValue> DedicatedMemory { get; init; } = [];
}
internal interface IGpuCounterSource : IDisposable
{
    GpuCounterFrame Read();
    void ConfigureMemory(bool enabled) { }
}

/// <summary>One shared query. A PID must retain its start time across consecutive samples before it is attributed.</summary>
public sealed partial class GpuMetricsCollector : IDisposable
{
    public static readonly TimeSpan SampleInterval = TimeSpan.FromSeconds(1);
    private readonly IGpuCounterSource _source;
    private readonly GpuAdapterCatalog? _adapters;
    private bool _disposed;
    private Dictionary<int, DateTime> _previous = new();
    public GpuMetricsCollector() : this(new NativeGpuCounterSource(), GpuAdapterCatalog.Shared) { }
    internal GpuMetricsCollector(IGpuCounterSource source, GpuAdapterCatalog? adapters = null)
    { _source = source; _adapters = adapters; }

    public GpuTelemetrySnapshot Sample(IReadOnlyDictionary<int, DateTime> identities, bool includeAdapters = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _source.ConfigureMemory(includeAdapters);
        var frame = _source.Read();
        var timestamp = Stopwatch.GetTimestamp();
        var rates = new Dictionary<int, Dictionary<GpuEngineId, double>>();
        var invalid = new HashSet<int>();
        var adapterRates = new Dictionary<(string Adapter, int Physical), Dictionary<GpuEngineId, double>>();
        var invalidAdapters = new HashSet<(string Adapter, int Physical)>();
        foreach (var counter in frame.Values)
        {
            if (!TryParse(counter.Instance, out var pid, out var engine)) continue;
            var adapter = (engine!.Adapter, engine.PhysicalAdapter);
            if (includeAdapters && !adapterRates.ContainsKey(adapter)) adapterRates[adapter] = new();
            if (counter.Status > 1 || !double.IsFinite(counter.Percent) || counter.Percent < 0)
            { invalid.Add(pid); invalidAdapters.Add(adapter); continue; }
            if (includeAdapters) adapterRates[adapter][engine] = adapterRates[adapter].GetValueOrDefault(engine) + counter.Percent;
            if (!identities.ContainsKey(pid)) continue;
            if (!rates.TryGetValue(pid, out var engines)) rates[pid] = engines = new();
            engines[engine] = engines.GetValueOrDefault(engine) + counter.Percent;
        }
        var processes = new Dictionary<int, GpuProcessMeasurement>();
        if (frame.Status == GpuMetricsStatus.Ready)
        {
            foreach (var (pid, start) in identities)
            {
                if (pid <= 0 || start == default || invalid.Contains(pid) || !_previous.TryGetValue(pid, out var previous) || previous != start) continue;
                processes[pid] = new(start, rates.TryGetValue(pid, out var engines) ? new(engines) : GpuUsage.Idle);
            }
        }
        // Adapter-only samples pass no process identities; keeping the last process baseline
        // lets a switch back to the process tab attribute rows on the first sample.
        if (identities.Count > 0) _previous = new Dictionary<int, DateTime>(identities);
        var memory = includeAdapters ? ReadMemory(frame.DedicatedMemory) : new Dictionary<(ulong, int), ulong?>();
        return new(frame.Status, timestamp, processes, frame.Values.Count, frame.ErrorCode)
        {
            Adapters = frame.Status == GpuMetricsStatus.Ready
                ? adapterRates.OrderBy(pair => pair.Key.Adapter, StringComparer.Ordinal).ThenBy(pair => pair.Key.Physical)
                    .Select(pair => new GpuAdapterMeasurement(pair.Key.Adapter, pair.Key.Physical,
                        invalidAdapters.Contains(pair.Key) ? null : new GpuUsage(pair.Value))
                        {
                            Hardware = _adapters?.Find(pair.Key.Adapter),
                            DedicatedVideoMemoryUsedBytes = GpuAdapterCatalog.TryParseLuid(pair.Key.Adapter, out var luid)
                                ? memory.GetValueOrDefault((luid, pair.Key.Physical)) : null
                        }).ToArray()
                : []
        };
    }

    private static Dictionary<(ulong, int), ulong?> ReadMemory(IReadOnlyList<GpuMemoryCounterValue> counters)
    {
        var result = new Dictionary<(ulong, int), ulong?>();
        foreach (var counter in counters)
        {
            var match = MemoryInstancePattern().Match(counter.Instance);
            if (!match.Success || !GpuAdapterCatalog.TryParseLuid(match.Groups[1].Value, out var luid) ||
                !int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var physical)) continue;
            var key = (luid, physical);
            // A duplicate physical-adapter gauge is ambiguous; never sum VRAM gauges across processes or instances.
            result[key] = result.ContainsKey(key) || counter.Status > 1 || counter.Bytes < 0 ? null : (ulong)counter.Bytes;
        }
        return result;
    }

    [GeneratedRegex(@"^luid_(0x[0-9a-fA-F]+_0x[0-9a-fA-F]+)_phys_(\d+)(?:#\d+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex MemoryInstancePattern();

    internal static bool TryParse(string name, out int pid, out GpuEngineId? engine)
    {
        pid = 0; engine = null;
        var match = InstancePattern().Match(name);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out pid) || pid <= 0 ||
            !int.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var physical) ||
            !int.TryParse(match.Groups[4].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var index)) return false;
        engine = new(match.Groups[2].Value, physical, index, match.Groups[5].Value);
        return true;
    }

    [GeneratedRegex(@"^pid_(\d+)_luid_(0x[0-9a-fA-F]+_0x[0-9a-fA-F]+)_phys_(\d+)_eng_(\d+)_engtype_(.+?)(?:#\d+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex InstancePattern();
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _source.Dispose();
    }
}
