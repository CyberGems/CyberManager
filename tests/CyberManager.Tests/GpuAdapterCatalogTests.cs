using System.Diagnostics;
using System.Runtime.InteropServices;
using CyberManager.Core.Engine;
using Xunit;

namespace CyberManager.Tests;

public class GpuAdapterCatalogTests
{
    [Theory]
    [InlineData("0x00000000_0x00000001", 1UL)]
    [InlineData("0XFFFFFFFF_0X00000002", 0xffffffff00000002UL)]
    [InlineData("0x0_0xabcdef", 0xabcdefUL)]
    public void CounterLuidMatchesTheNativeHighAndLowParts(string counter, ulong expected)
    {
        Assert.True(GpuAdapterCatalog.TryParseLuid(counter, out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("0x0_0x100000000")]
    [InlineData("not-an-adapter")]
    [InlineData("0x_0x1")]
    public void InvalidIdentifiersNeverTriggerDiscovery(string counter)
    {
        var calls = 0;
        var catalog = new GpuAdapterCatalog(() => { calls++; return []; });
        Assert.Null(catalog.Find(counter));
        Assert.Equal(0, calls);
    }

    [Fact]
    public void DiscoveryIsLazyCachedAndMatchesIdentityRatherThanEnumerationOrder()
    {
        var calls = 0;
        var catalog = new GpuAdapterCatalog(() =>
        {
            calls++;
            return [new(2, "CyberGems Integrated GPU", 128UL * 1024 * 1024),
                new(1, "CyberGems Dedicated GPU", 6UL * 1024 * 1024 * 1024)];
        });
        using var collector = new GpuMetricsCollector(new Source(), catalog);
        collector.Sample(new Dictionary<int, DateTime>());
        Assert.Equal(0, calls);
        var first = collector.Sample(new Dictionary<int, DateTime>(), includeAdapters: true);
        Assert.Equal("CyberGems Dedicated GPU", first.Adapters[0].Hardware!.Model);
        Assert.Equal(6UL * 1024 * 1024 * 1024, first.Adapters[0].Hardware!.DedicatedVideoMemoryBytes);
        Assert.Equal(128UL * 1024 * 1024, first.Adapters[1].Hardware!.DedicatedVideoMemoryBytes);
        collector.Sample(new Dictionary<int, DateTime>(), includeAdapters: true);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void MissingAdaptersAndDiscoveryFailuresRetryWithoutLosingUsage()
    {
        long now = 0;
        var calls = 0;
        var catalog = new GpuAdapterCatalog(() =>
        {
            if (++calls == 1) Marshal.ThrowExceptionForHR(unchecked((int)0x80004005));
            return [new(1, "CyberGems GPU", 8UL * 1024 * 1024 * 1024)];
        }, () => now);
        using var collector = new GpuMetricsCollector(new Source(), catalog);
        var failed = collector.Sample(new Dictionary<int, DateTime>(), includeAdapters: true);
        Assert.Equal(35, failed.Adapters[0].Usage!.Percent);
        Assert.Null(failed.Adapters[0].Hardware);
        Assert.Null(catalog.Find("0x0_0x1"));
        Assert.Equal(1, calls);
        now = 31 * Stopwatch.Frequency;
        Assert.Equal("CyberGems GPU", catalog.Find("0x0_0x1")!.Model);
        Assert.Null(catalog.Find("0x0_0x2"));
        Assert.Equal(2, calls);
        now = 62 * Stopwatch.Frequency;
        Assert.Null(catalog.Find("0x0_0x2"));
        Assert.Equal(3, calls);
    }

    [Fact]
    public void DxgiDescriptionRetainsNativePointerSizedMemoryFields()
    {
        Assert.Equal(312, Marshal.SizeOf<NativeGpuAdapterCatalog.AdapterDescription>());
        Assert.Equal(272, Marshal.OffsetOf<NativeGpuAdapterCatalog.AdapterDescription>("DedicatedVideoMemory").ToInt32());
        Assert.Equal(296, Marshal.OffsetOf<NativeGpuAdapterCatalog.AdapterDescription>("Luid").ToInt32());
        Assert.Equal(304, Marshal.OffsetOf<NativeGpuAdapterCatalog.AdapterDescription>("Flags").ToInt32());
    }

    private sealed class Source : IGpuCounterSource
    {
        public GpuCounterFrame Read() => new(GpuMetricsStatus.Ready,
            [new("pid_42_luid_0x00000000_0x00000001_phys_0_eng_0_engtype_3D", 35),
             new("pid_42_luid_0x00000000_0x00000002_phys_0_eng_0_engtype_3D", 0)]);
        public void Dispose() { }
    }
}
