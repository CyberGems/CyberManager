using CyberManager.Core.Engine;
using Xunit;

namespace CyberManager.Tests;

public class GpuMemoryTests
{
    private static readonly bool[] ExpectedRequests = [false, true, false];
    private const string Engine = "pid_42_luid_0x00000000_0x00000001_phys_0_eng_0_engtype_3D";
    private const string Memory = "luid_0x0_0x1_phys_0";

    [Fact]
    public void DedicatedMemoryIsA64BitAdapterGaugeAndOnlyRequestedForSummaries()
    {
        var source = new Source(new(GpuMetricsStatus.Ready, [new(Engine, 35)])
        { DedicatedMemory = [new(Memory, 6L * 1024 * 1024 * 1024)] });
        using var collector = new GpuMetricsCollector(source);
        var identities = new Dictionary<int, DateTime>();
        Assert.Empty(collector.Sample(identities).Adapters);
        var summary = collector.Sample(identities, includeAdapters: true);
        Assert.Equal(6UL * 1024 * 1024 * 1024, summary.Adapters[0].DedicatedVideoMemoryUsedBytes);
        Assert.Equal(35, summary.Adapters[0].Usage!.Percent);
        Assert.Empty(collector.Sample(identities).Adapters);
        Assert.Equal(ExpectedRequests, source.Requests);
    }

    [Theory]
    [InlineData(-1L, 0u)]
    [InlineData(200L, 5u)]
    public void InvalidMemoryDoesNotEraseValidGpuUtilization(long bytes, uint status)
    {
        using var collector = new GpuMetricsCollector(new Source(new(GpuMetricsStatus.Ready, [new(Engine, 35)])
        { DedicatedMemory = [new(Memory, bytes, status)] }));
        var summary = collector.Sample(new Dictionary<int, DateTime>(), includeAdapters: true);
        Assert.Null(summary.Adapters[0].DedicatedVideoMemoryUsedBytes);
        Assert.Equal(35, summary.Adapters[0].Usage!.Percent);
    }

    [Fact]
    public void DuplicateGaugesAreUnknownRatherThanSummedAndOtherAdaptersDoNotLeak()
    {
        using var collector = new GpuMetricsCollector(new Source(new(GpuMetricsStatus.Ready, [new(Engine, 35)])
        { DedicatedMemory = [new(Memory, 100), new(Memory + "#1", 100), new("luid_0x0_0x2_phys_0", 900)] }));
        Assert.Null(collector.Sample(new Dictionary<int, DateTime>(), includeAdapters: true).Adapters[0].DedicatedVideoMemoryUsedBytes);
    }

    [Fact]
    public void PhysicalNodesAreMatchedSeparatelyAndZeroIsAValidUsage()
    {
        using var collector = new GpuMetricsCollector(new Source(new(GpuMetricsStatus.Ready,
            [new(Engine, 35), new(Engine.Replace("_phys_0_", "_phys_1_"), 20)])
        { DedicatedMemory = [new(Memory, 0), new("luid_0x0_0x1_phys_1", 500), new("_Total", 1234)] }));
        var summary = collector.Sample(new Dictionary<int, DateTime>(), includeAdapters: true);
        Assert.Equal(0UL, summary.Adapters[0].DedicatedVideoMemoryUsedBytes);
        Assert.Equal(500UL, summary.Adapters[1].DedicatedVideoMemoryUsedBytes);
    }

    [Fact]
    public void MissingMemoryRemainsUnknownWhileGpuDataIsReady()
    {
        using var collector = new GpuMetricsCollector(new Source(new(GpuMetricsStatus.Ready, [new(Engine, 35)])));
        var summary = collector.Sample(new Dictionary<int, DateTime>(), includeAdapters: true);
        Assert.Equal(GpuMetricsStatus.Ready, summary.Status);
        Assert.Null(summary.Adapters[0].DedicatedVideoMemoryUsedBytes);
    }

    private sealed class Source(GpuCounterFrame frame) : IGpuCounterSource
    {
        public List<bool> Requests { get; } = [];
        public void ConfigureMemory(bool enabled) => Requests.Add(enabled);
        public GpuCounterFrame Read() => frame;
        public void Dispose() { }
    }
}
