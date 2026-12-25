using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using CyberManager.UI.Views;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class GpuSummaryViewTests
{
    private static readonly string[] OtherTabs = ["Cpu", "Memory", "Io", "Disks"];
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task SummaryShowsAdapterValuesAndClearsUnknownOrExpiredSamples(AppTheme theme) => OnSta(() =>
    {
        var view = new GpuSummaryView();
        ThemeManager.FillResources(view.Resources, theme, AccentTints.DefaultId);
        var rows = (ItemsControl)view.FindName("AdapterRows");
        var status = (TextBlock)view.FindName("StatusText");
        var engine = new GpuEngineId("0x0_0x1", 0, 2, "VideoDecode");
        var usage = new GpuUsage(new Dictionary<GpuEngineId, double> { [engine] = 37.5 });
        var snapshot = new GpuTelemetrySnapshot(GpuMetricsStatus.Ready, Stopwatch.GetTimestamp(), new Dictionary<int, GpuProcessMeasurement>())
        { Adapters = [new("0x0_0x1", 0, usage) { Hardware = new(1, "CyberGems GPU", 6UL * 1024 * 1024 * 1024),
            DedicatedVideoMemoryUsedBytes = 2UL * 1024 * 1024 * 1024 }, new("0x0_0x2", 0, null)] };
        foreach (var language in Languages.All)
        {
            using var scope = Strings.UseLanguage(language);
            view.UpdateMetrics(null);
            Assert.Equal(Strings.T("GpuWarmingUp"), status.Text);
            Assert.Empty(rows.Items);
            view.UpdateMetrics(null, paused: true);
            Assert.Equal(Strings.T("GpuPaused"), status.Text);
            Assert.Empty(rows.Items);
            view.UpdateMetrics(snapshot with { Timestamp = Stopwatch.GetTimestamp() });
            Assert.Equal(Visibility.Collapsed, status.Visibility);
            Assert.Equal(2, rows.Items.Count);
            Assert.Equal($"{37.5:F1}%", ReadRow(rows, 0, "Percent"));
            Assert.Equal(Strings.T("GpuNumber", 0) + " · CyberGems GPU", ReadRow(rows, 0, "Label"));
            Assert.Equal(Strings.T("GpuDedicatedVramUsage", "2 GiB", "6 GiB"), ReadRow(rows, 0, "Memory"));
            Assert.Equal(Strings.T("GpuVramUnavailable"), ReadRow(rows, 1, "Memory"));
            Assert.Equal("VideoDecode", ReadRow(rows, 0, "Engine"));
            Assert.Equal("—", ReadRow(rows, 1, "Percent"));
            Assert.Equal(Strings.T("GpuUnavailable"), ReadRow(rows, 1, "Engine"));
            view.Measure(new Size(700, 200));
            view.Arrange(new Rect(0, 0, 700, 200));
            view.UpdateLayout();
            Assert.InRange(view.DesiredSize.Height, 1, 200);
            view.UpdateMetrics(snapshot with { Timestamp = Stopwatch.GetTimestamp() - 4 * Stopwatch.Frequency });
            Assert.Empty(rows.Items);
            Assert.Equal(Strings.T("GpuUnavailable"), status.Text);
            view.UpdateMetrics(snapshot with { Status = GpuMetricsStatus.Unavailable });
            Assert.Empty(rows.Items);
        }
    });

    [Fact]
    public Task MemoryUsageAndCapacityCanBeUnavailableIndependently() => OnSta(() =>
    {
        var view = new GpuSummaryView();
        var adapter = new GpuAdapterMeasurement("0x0_0x1", 0, GpuUsage.Idle)
        { Hardware = new(1, "CyberGems GPU", 6UL * 1024 * 1024 * 1024) };
        var snapshot = new GpuTelemetrySnapshot(GpuMetricsStatus.Ready, Stopwatch.GetTimestamp(), new Dictionary<int, GpuProcessMeasurement>());
        var rows = (ItemsControl)view.FindName("AdapterRows");
        view.UpdateMetrics(snapshot with { Adapters = [adapter] });
        Assert.Equal(Strings.T("GpuDedicatedVramUsage", "—", "6 GiB"), ReadRow(rows, 0, "Memory"));
        view.UpdateMetrics(snapshot with { Adapters = [adapter with { DedicatedVideoMemoryUsedBytes = 0 }] });
        Assert.Equal(Strings.T("GpuDedicatedVramUsage", "0 B", "6 GiB"), ReadRow(rows, 0, "Memory"));
        view.UpdateMetrics(snapshot with { Adapters = [adapter with { Hardware = null, DedicatedVideoMemoryUsedBytes = 2UL * 1024 * 1024 * 1024 }] });
        Assert.Equal(Strings.T("GpuDedicatedVramUsage", "2 GiB", "—"), ReadRow(rows, 0, "Memory"));
    });

    [Fact]
    public Task SoftwareAdaptersDoNotBecomePhysicalGpuRows() => OnSta(() =>
    {
        var view = new GpuSummaryView();
        var hardware = new GpuAdapterMeasurement("0x0_0x1", 0, GpuUsage.Idle) { Hardware = new(1, "CyberGems GPU", 8UL * 1024 * 1024 * 1024) };
        var software = new GpuAdapterMeasurement("0x0_0x2", 0, GpuUsage.Idle) { Hardware = new(2, "CyberGems Software Renderer", 0, IsSoftware: true) };
        var snapshot = new GpuTelemetrySnapshot(GpuMetricsStatus.Ready, Stopwatch.GetTimestamp(), new Dictionary<int, GpuProcessMeasurement>())
        { Adapters = [software, hardware] };
        view.UpdateMetrics(snapshot);
        var rows = (ItemsControl)view.FindName("AdapterRows");
        Assert.Single(rows.Items);
        Assert.Equal(Strings.T("GpuNumber", 0) + " · CyberGems GPU", ReadRow(rows, 0, "Label"));
        view.UpdateMetrics(snapshot with { Adapters = [software] });
        Assert.Empty(rows.Items);
        Assert.Equal(Visibility.Visible, ((TextBlock)view.FindName("StatusText")).Visibility);
    });

    [Fact]
    public Task LinkedGpuNodesDoNotDuplicateLogicalAdapterVram() => OnSta(() =>
    {
        var view = new GpuSummaryView();
        var info = new GpuHardwareInfo(1, "CyberGems Linked GPU", 16UL * 1024 * 1024 * 1024);
        view.UpdateMetrics(new(GpuMetricsStatus.Ready, Stopwatch.GetTimestamp(), new Dictionary<int, GpuProcessMeasurement>())
        { Adapters = [new("0x0_0x1", 0, GpuUsage.Idle) { Hardware = info }, new("0x0_0x1", 1, GpuUsage.Idle) { Hardware = info }] });
        var rows = (ItemsControl)view.FindName("AdapterRows");
        Assert.Equal(Strings.T("GpuVramUnavailable"), ReadRow(rows, 0, "Memory"));
        Assert.Equal(Strings.T("GpuVramUnavailable"), ReadRow(rows, 1, "Memory"));
    });

    [Theory]
    [InlineData(0UL, "0 B")]
    [InlineData(134217728UL, "128 MiB")]
    [InlineData(6442450944UL, "6 GiB")]
    public void VramCapacityKeepsBinaryUnitsAndValuesAboveFourGiB(ulong bytes, string expected) =>
        Assert.Equal(expected, GpuSummaryView.FormatMemory(bytes));

    [Fact]
    public Task SummaryActivityFollowsActivationAndSubTabSelection() => OnSta(() =>
    {
        var settings = typeof(App).GetProperty(nameof(App.Settings), BindingFlags.Static | BindingFlags.Public)!;
        var original = settings.GetValue(null);
        settings.SetValue(null, new AppSettings());
        try
        {
            var view = new PerformanceView();
            var changes = 0;
            view.GpuSummaryActivityChanged += () => changes++;
            Assert.False(view.IsGpuSummaryActive);
            view.Activate();
            Assert.True(view.IsGpuSummaryActive);
            foreach (var tab in OtherTabs)
            {
                view.SelectSubTab(tab);
                Assert.False(view.IsGpuSummaryActive);
                view.SelectSubTab("Summary");
                Assert.True(view.IsGpuSummaryActive);
            }
            view.Deactivate();
            Assert.False(view.IsGpuSummaryActive);
            view.SelectSubTab("Summary");
            Assert.False(view.IsGpuSummaryActive);
            Assert.True(changes >= 10);
        }
        finally { settings.SetValue(null, original); }
    });

    [Fact]
    public Task RepeatedUpdatesReuseRowsAndItemsSource() => OnSta(() =>
    {
        var view = new GpuSummaryView();
        var rows = (ItemsControl)view.FindName("AdapterRows");
        var adapter = new GpuAdapterMeasurement("0x0_0x1", 0, GpuUsage.Idle)
        {
            Hardware = new(1, "CyberGems GPU", 6UL * 1024 * 1024 * 1024),
            DedicatedVideoMemoryUsedBytes = 2UL * 1024 * 1024 * 1024
        };
        var snapshot = new GpuTelemetrySnapshot(
            GpuMetricsStatus.Ready,
            Stopwatch.GetTimestamp(),
            new Dictionary<int, GpuProcessMeasurement>());
        view.UpdateMetrics(snapshot with { Adapters = [adapter] });

        var source = rows.ItemsSource;
        var first = rows.Items[0];
        var usage = new GpuUsage(new Dictionary<GpuEngineId, double>
        {
            [new GpuEngineId("0x0_0x1", 0, 2, "3D")] = 62.5
        });
        view.UpdateMetrics(snapshot with
        {
            Timestamp = Stopwatch.GetTimestamp(),
            Adapters = [adapter with { Usage = usage }]
        });

        Assert.Same(source, rows.ItemsSource);
        Assert.Same(first, rows.Items[0]);
        Assert.Equal($"{62.5:F1}%", ReadRow(rows, 0, "Percent"));
    });

    [Fact]
    public Task PerformanceGraphTitlesResolveFromCatalog() => OnSta(() =>
    {
        var settings = typeof(App).GetProperty(nameof(App.Settings), BindingFlags.Static | BindingFlags.Public)!;
        var original = settings.GetValue(null);
        settings.SetValue(null, new AppSettings());
        try
        {
            var view = new PerformanceView();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(
                () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Assert.Equal(Strings.T("Cpu"), ((LargeHistoryGraphControl)view.FindName("SummaryCpuGraph")).Title);
            Assert.Equal(Strings.T("Ram"), ((LargeHistoryGraphControl)view.FindName("SummaryMemGraph")).Title);
            Assert.Equal($"{Strings.T("Cpu")} %", ((LargeHistoryGraphControl)view.FindName("FullCpuGraph")).Title);
            Assert.Equal($"{Strings.T("Ram")} %", ((LargeHistoryGraphControl)view.FindName("FullMemGraph")).Title);
        }
        finally { settings.SetValue(null, original); }
    });

    private static string ReadRow(ItemsControl rows, int index, string property) =>
        (string)rows.Items[index].GetType().GetProperty(property)!.GetValue(rows.Items[index])!;

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception exception) { completion.SetException(exception); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
