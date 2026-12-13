using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using CyberManager.Common.Models;
using CyberManager.Core.Engine;
using CyberManager.UI.ViewModels;
using Xunit;

namespace CyberManager.Tests;

public class GpuMetricsTests
{
    private static readonly DateTime Started = new(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc);
    private static readonly GpuEngineId Graphics = new("0x00000000_0x00000001", 0, 0, "3D");
    private static readonly GpuEngineId Video = new("0x00000000_0x00000001", 0, 1, "VideoDecode");
    private static string Instance(int pid, int engine = 0, string kind = "3D") => $"pid_{pid}_luid_0x00000000_0x00000001_phys_0_eng_{engine}_engtype_{kind}";
    private static GpuUsage Usage(double graphics, double video = 0) => new(new Dictionary<GpuEngineId, double> { [Graphics] = graphics, [Video] = video });
    private static Dictionary<int, DateTime> Identities(DateTime? start = null) => new() { [42] = start ?? Started, [43] = Started };

    [Theory]
    [InlineData("pid_42_luid_0x00000000_0x00000001_phys_0_eng_1_engtype_VideoDecode", true)]
    [InlineData("pid_42_luid_0x00000000_0x00000001_phys_0_eng_0_engtype_3D#1", true)]
    [InlineData("pid_0_luid_0x0_0x1_phys_0_eng_0_engtype_3D", false)]
    [InlineData("pid_999999999999999_luid_0x0_0x1_phys_0_eng_0_engtype_3D", false)]
    [InlineData("_Total", false)]
    public void InstanceNamesAreParsedWithoutConfusingPidAndAdapter(string name, bool valid)
    {
        Assert.Equal(valid, GpuMetricsCollector.TryParse(name, out var pid, out var engine));
        if (valid) { Assert.Equal(42, pid); Assert.Equal("0x00000000_0x00000001", engine!.Adapter); }
    }

    [Fact]
    public void GroupsSumMatchingEnginesBeforeChoosingTheMaximum()
    {
        var combined = GpuUsage.Combine([Usage(30, 70), Usage(35, 0)])!;
        Assert.Equal(70, combined.Percent);
        Assert.Equal(Video, combined.BusiestEngine);
        Assert.Equal(65, combined.Engines[Graphics]);
        Assert.Equal(100, GpuUsage.Combine([Usage(80), Usage(70)])!.Percent);
        Assert.Null(GpuUsage.Combine([Usage(30), null]));
        Assert.Equal(0, GpuUsage.Idle.Percent);
        Assert.Null(GpuUsage.Idle.BusiestEngine);
    }

    [Fact]
    public void WarmupMissingEnginesInvalidValuesAndPidReuseRemainDistinct()
    {
        using var collector = new GpuMetricsCollector(new FakeSource(
            new(GpuMetricsStatus.WarmingUp, []),
            new(GpuMetricsStatus.Ready, [new(Instance(42), 35), new(Instance(42, 1, "VideoDecode"), 60)]),
            new(GpuMetricsStatus.Ready, [new(Instance(42), 95)]),
            new(GpuMetricsStatus.Ready, [new(Instance(42), double.NaN)]),
            new(GpuMetricsStatus.Unavailable, [], 5)));
        Assert.Empty(collector.Sample(Identities()).Processes);
        var ready = collector.Sample(Identities());
        Assert.Equal(60, ready.Processes[42].Usage.Percent);
        Assert.Equal("VideoDecode", ready.Processes[42].Usage.BusiestEngine!.Kind);
        Assert.Equal(0, ready.Processes[43].Usage.Percent);
        var reused = collector.Sample(Identities(Started.AddMinutes(1)));
        Assert.False(reused.Processes.ContainsKey(42));
        Assert.False(collector.Sample(Identities(Started.AddMinutes(1))).Processes.ContainsKey(42));
        var unavailable = collector.Sample(Identities());
        Assert.Equal(5u, unavailable.ErrorCode);
        Assert.Empty(unavailable.Processes);
    }

    [Fact]
    public void SamplesCannotBeAppliedToAReusedPidOrAfterTheirFreshnessWindow()
    {
        var process = new ProcessInfo { Pid = 42, StartTime = Started };
        var measurements = new Dictionary<int, GpuProcessMeasurement> { [42] = new(Started, Usage(40)) };
        var snapshot = new GpuTelemetrySnapshot(GpuMetricsStatus.Ready, Stopwatch.GetTimestamp(), measurements);
        Assert.Equal(40, snapshot.ForProcess(process)!.Percent);
        process.StartTime = Started.AddSeconds(1);
        Assert.Null(snapshot.ForProcess(process));
        process.StartTime = Started;
        Assert.Null((snapshot with { Timestamp = Stopwatch.GetTimestamp() - Stopwatch.Frequency * 4 }).ForProcess(process));
        process.Status = "Exited";
        Assert.Null(snapshot.ForProcess(process));
    }

    [Fact]
    public void GroupingSortingAndReconciliationPreserveGpuMetrics()
    {
        var first = new ProcessInfo { Pid = 42, Name = "CyberGems.exe", GpuUsage = Usage(30, 70) };
        var second = new ProcessInfo { Pid = 43, Name = "CyberGems.exe", GpuUsage = Usage(35) };
        var query = new ProcessListQuery("", true, true, false, "GpuPercent", ListSortDirection.Descending, new HashSet<string>());
        var grouped = ProcessListViewModel.Build([first, second], query);
        Assert.Single(grouped);
        Assert.Equal(70, grouped[0].GpuPercent);
        var model = new ProcessListViewModel();
        model.Update(grouped);
        first.GpuUsage = Usage(90);
        model.Update(ProcessListViewModel.Build([first, second], query));
        Assert.Equal(100, model.Items[0].GpuPercent);
        var unknown = new ProcessInfo { Pid = 44, Name = "Other.exe" };
        var sorted = ProcessListViewModel.Build([unknown, first], query with { GroupProcesses = false });
        Assert.Equal(42, sorted[0].Pid);
        Assert.Null(sorted[1].GpuPercent);
    }

    [Fact]
    public void DisposedCollectorsCannotReopenTheNativeQuery()
    {
        var collector = new GpuMetricsCollector(new FakeSource(new GpuCounterFrame(GpuMetricsStatus.Ready, [])));
        collector.Dispose();
        collector.Dispose();
        Assert.Throws<ObjectDisposedException>(() => collector.Sample(Identities()));
    }

    [Fact]
    public void CounterArrayLayoutMatchesTheNativeDoubleUnion()
    {
        var source = typeof(GpuMetricsCollector).Assembly.GetType("CyberManager.Core.Engine.NativeGpuCounterSource")!;
        var value = source.GetNestedType("CounterValue", BindingFlags.NonPublic)!;
        var item = source.GetNestedType("CounterItem", BindingFlags.NonPublic)!;
        Assert.Equal(16, Marshal.SizeOf(value));
        Assert.Equal(8, Marshal.OffsetOf(value, "Number").ToInt32());
        Assert.Equal(24, Marshal.SizeOf(item));
    }

    private sealed class FakeSource(params GpuCounterFrame[] frames) : IGpuCounterSource
    {
        private int _index;
        public GpuCounterFrame Read() => frames[Math.Min(_index++, frames.Length - 1)];
        public void Dispose() { }
    }
}
