using System.Diagnostics;
using System.Text.Json;
using CyberManager.Core.Engine;

var seconds = args.Length > 0 ? int.Parse(args[0], System.Globalization.CultureInfo.InvariantCulture) : 15;
var includeAdapters = args.Skip(1).Contains("--adapters", StringComparer.Ordinal);
var processes = new ProcessCollector().Collect();
var identities = processes.Where(p => p.Pid > 0).ToDictionary(p => p.Pid, p => p.StartTime);
using var collector = new GpuMetricsCollector();
var durations = new List<double>();
var intervals = new List<double>();
long previous = 0;
var ready = 0;
var failures = new Dictionary<uint, int>();
var maxInstances = 0;
var maxActiveProcesses = 0;
using var timer = new PeriodicTimer(GpuMetricsCollector.SampleInterval);
for (var i = 0; i < seconds; i++)
{
    await timer.WaitForNextTickAsync();
    var start = Stopwatch.GetTimestamp();
    if (previous != 0) intervals.Add(Stopwatch.GetElapsedTime(previous, start).TotalMilliseconds);
    previous = start;
    var frame = collector.Sample(identities, includeAdapters);
    var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    if (frame.Status == GpuMetricsStatus.Ready) { ready++; durations.Add(elapsed); }
    if (frame.Status == GpuMetricsStatus.Unavailable) failures[frame.ErrorCode] = failures.GetValueOrDefault(frame.ErrorCode) + 1;
    maxInstances = Math.Max(maxInstances, frame.EngineInstances);
    maxActiveProcesses = Math.Max(maxActiveProcesses, frame.Processes.Values.Count(p => p.Usage.Percent > 0));
    Console.WriteLine(JsonSerializer.Serialize(new { sample = i + 1, status = frame.Status.ToString(), frame.EngineInstances,
        matchedProcesses = frame.Processes.Count, activeProcesses = frame.Processes.Values.Count(p => p.Usage.Percent > 0),
        milliseconds = elapsed, error = $"0x{frame.ErrorCode:X8}",
        adapters = includeAdapters ? frame.Adapters.Select(adapter => new { model = adapter.Hardware?.Model,
            dedicatedVramBytes = adapter.Hardware?.DedicatedVideoMemoryBytes, usedVramBytes = adapter.DedicatedVideoMemoryUsedBytes,
            software = adapter.Hardware?.IsSoftware, adapter.PhysicalAdapter }) : null }));
}
durations.Sort();
Console.WriteLine(JsonSerializer.Serialize(new {
    summary = true, ready, seconds, maxInstances, maxActiveProcesses,
    medianSampleMs = durations.Count > 0 ? durations[durations.Count / 2] : (double?)null,
    maxSampleMs = durations.Count > 0 ? durations[^1] : (double?)null,
    minIntervalMs = intervals.Count > 0 ? intervals.Min() : (double?)null,
    maxIntervalMs = intervals.Count > 0 ? intervals.Max() : (double?)null,
    failures = failures.ToDictionary(p => $"0x{p.Key:X8}", p => p.Value)
}));
return ready > 0 ? 0 : 1;
