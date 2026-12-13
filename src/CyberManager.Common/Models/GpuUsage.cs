using System.Collections.ObjectModel;

namespace CyberManager.Common.Models;

public sealed record GpuEngineId(string Adapter, int PhysicalAdapter, int Engine, string Kind);

/// <summary>Per-engine rates, retained so a process group can sum matching engines before taking its maximum.</summary>
public sealed class GpuUsage
{
    public static GpuUsage Idle { get; } = new(new Dictionary<GpuEngineId, double>());
    public IReadOnlyDictionary<GpuEngineId, double> Engines { get; }
    public double Percent { get; }
    public GpuEngineId? BusiestEngine { get; }

    public GpuUsage(IReadOnlyDictionary<GpuEngineId, double> engines)
    {
        var copy = new Dictionary<GpuEngineId, double>();
        foreach (var (engine, value) in engines)
        {
            if (!double.IsFinite(value) || value < 0) continue;
            var clamped = Math.Clamp(value, 0, 100);
            copy[engine] = clamped;
            if (clamped > Percent || (clamped > 0 && clamped == Percent &&
                string.CompareOrdinal(engine.ToString(), BusiestEngine?.ToString()) < 0))
            {
                Percent = clamped;
                BusiestEngine = engine;
            }
        }
        Engines = new ReadOnlyDictionary<GpuEngineId, double>(copy);
    }

    public static GpuUsage? Combine(IEnumerable<GpuUsage?> usages)
    {
        var totals = new Dictionary<GpuEngineId, double>();
        foreach (var usage in usages)
        {
            if (usage is null) return null;
            foreach (var (engine, value) in usage.Engines) totals[engine] = totals.GetValueOrDefault(engine) + value;
        }
        return new(totals);
    }
}
