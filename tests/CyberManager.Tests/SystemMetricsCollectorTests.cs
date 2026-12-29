using System.Diagnostics;
using System.Reflection;
using CyberManager.Core.Engine;
using Xunit;

namespace CyberManager.Tests;

public class SystemMetricsCollectorTests
{
    [Fact]
    public void ProcessorInformationMatchesTheNativeUnionLayout()
    {
        var flags = System.Reflection.BindingFlags.NonPublic;
        var union = typeof(SystemMetricsCollector).GetNestedType("ProcessorCoreUnion", flags)!;
        var record = typeof(SystemMetricsCollector).GetNestedType("SYSTEM_LOGICAL_PROCESSOR_INFORMATION", flags)!;
        Assert.Equal(16, System.Runtime.InteropServices.Marshal.SizeOf(union));
        Assert.Equal(IntPtr.Size == 8 ? 16 : 8,
            System.Runtime.InteropServices.Marshal.OffsetOf(record, "Union").ToInt32());
        Assert.Equal(IntPtr.Size == 8 ? 32 : 24, System.Runtime.InteropServices.Marshal.SizeOf(record));
        var snapshot = new SystemMetricsCollector().Sample();
        Assert.InRange(snapshot.PhysicalCores, 1, snapshot.LogicalProcessors);
        Assert.InRange(snapshot.Sockets, 1, snapshot.PhysicalCores);
    }

    [Fact]
    public void Sample_ReturnsValidMetrics()
    {
        var collector = new SystemMetricsCollector();
        var sample1 = collector.Sample(100);
        Assert.NotNull(sample1);
        Assert.True(sample1.LogicalProcessors > 0);
        Assert.True(sample1.PhysicalCores > 0);
        Assert.True(sample1.TotalPhysicalBytes > 0);

        WaitForCpuActivity();
        var sample2 = collector.Sample(100);
        Assert.InRange(sample2.CpuTotalPercent, 0.0, 100.0);
        Assert.InRange(sample2.CpuKernelPercent, 0.0, 100.0);
        Assert.InRange(sample2.CpuUserPercent, 0.0, 100.0);
        Assert.InRange(sample2.MemoryLoadPercent, 0.0, 100.0);
    }

    [Fact]
    public void ConstructorPrimesCpuCountersAndTheFirstSampleMeasuresAnInterval()
    {
        var collector = new SystemMetricsCollector();
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var hasPrevTimes = typeof(SystemMetricsCollector).GetField("_hasPrevTimes", flags)!;
        var hasCpuReading = typeof(SystemMetricsCollector).GetField("_hasCpuReading", flags)!;

        Assert.True((bool)hasPrevTimes.GetValue(collector)!);
        Assert.False((bool)hasCpuReading.GetValue(collector)!);

        _ = collector.Sample(100);
        Assert.True((bool)hasCpuReading.GetValue(collector)!);
    }

    [Fact]
    public void GetCpuHistory_ReturnsFilledBuffers()
    {
        var collector = new SystemMetricsCollector();
        for (int i = 0; i < 5; i++)
        {
            collector.Sample(100);
        }

        var (total, kernel) = collector.GetCpuHistory();
        Assert.NotNull(total);
        Assert.NotNull(kernel);
        Assert.Equal(5, total.Length);
        Assert.Equal(5, kernel.Length);
    }

    [Fact]
    public void GetRamHistory_ReturnsValidRamValues()
    {
        var collector = new SystemMetricsCollector();
        collector.Sample(100);

        var (gb, pct) = collector.GetRamHistory();
        Assert.NotNull(gb);
        Assert.NotNull(pct);
        Assert.NotEmpty(gb);
        Assert.NotEmpty(pct);
        Assert.True(gb[0] > 0);
        Assert.InRange(pct[0], 1, 100);
    }

    /// <summary>
    /// The CPU percentage is a delta over a sample pair, so wait for the process's own CPU
    /// time to advance instead of sleeping a fixed interval that a loaded runner can miss.
    /// </summary>
    private static void WaitForCpuActivity(int timeoutMs = 2000)
    {
        using var current = Process.GetCurrentProcess();
        var before = current.TotalProcessorTime;
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < timeoutMs &&
               current.TotalProcessorTime - before < TimeSpan.FromMilliseconds(5))
        {
            Thread.SpinWait(1_000_000);
            current.Refresh();
        }
    }
}
