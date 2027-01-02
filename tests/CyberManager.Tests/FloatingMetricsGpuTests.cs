using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Linq;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class FloatingMetricsGpuTests
{
    [Fact]
    public Task GpuAggregatesBusiestHardwareAdapterAndResetsHistory() => OnSta(() =>
    {
        using var scope = Strings.UseLanguage(Lang.English);
        var settings = new AppSettings { WidgetAlwaysOnTop = false, WidgetShowGpu = true };
        var window = new FloatingMetricsWindow(settings, CreateResources(AppTheme.CyberManager));
        try
        {
            window.SetLayoutMode(WidgetLayout.Expanded);
            var gpuLabel = (TextBlock)window.FindName("GpuLabel");
            var gpuValue = (TextBlock)window.FindName("GpuValueText");
            var gpuSpark = (SparklineControl)window.FindName("GpuSparkline");
            var ring = (UsageRingControl)window.FindName("GpuRing");
            var ringValue = (TextBlock)window.FindName("GpuRingValueText");
            var barFill = (FrameworkElement)window.FindName("GpuBarFill");
            var barValue = (TextBlock)window.FindName("GpuBarValue");
            var gpuRow = (FrameworkElement)window.FindName("GpuRow");
            var ringColumn = (FrameworkElement)window.FindName("GpuRingColumn");
            Assert.Equal("GPU", gpuLabel.Text);

            // Before the first sample the GPU row reads as unavailable, not as zero usage.
            Assert.Equal("—", gpuValue.Text);
            Assert.Equal(Strings.T("GpuWarmingUp"), ReadTip(gpuRow).Detail);

            var first = Ready(
                Adapter("CyberGems GPU", 12.3),
                Adapter("CyberGems Software Renderer", 99, software: true, luid: "0x0_0x3"),
                Adapter("CyberGems Studio GPU", 64.5, luid: "0x0_0x2"));
            window.UpdateGpuMetrics(first);
            Assert.Equal($"{64.5:F1}%", gpuValue.Text);
            Assert.Equal(64.5, ring.Percent, 1);
            Assert.Equal($"{64.5:F1}%", ringValue.Text);
            Assert.Equal(64.5 * 0.64, barFill.Height, 1);
            Assert.Equal($"{64.5:F0}%", barValue.Text);
            Assert.Equal(64.5f, Assert.Single(gpuSpark.Values!));
            var tip = ReadTip(gpuRow);
            Assert.Equal("GPU", tip.Title);
            Assert.Equal($"{64.5:F1}%", tip.Value);
            Assert.Contains($"GPU 0 · CyberGems GPU: {12.3:F1}%", tip.Detail, StringComparison.Ordinal);
            Assert.Contains($"GPU 1 · CyberGems Studio GPU: {64.5:F1}%", tip.Detail, StringComparison.Ordinal);
            Assert.DoesNotContain("Software Renderer", tip.Detail, StringComparison.Ordinal);
            Assert.Contains("1", tip.Hint, StringComparison.Ordinal);
            var ringTip = ReadTip(ringColumn);
            Assert.Equal(tip.Detail, ringTip.Detail);
            Assert.Equal(string.Empty, ringTip.Hint);

            // The same snapshot rendered twice must not duplicate the sample.
            window.UpdateGpuMetrics(first);
            Assert.Single(gpuSpark.Values!);
            Assert.Equal(2, ReadTip(gpuRow).Detail.Split('\n').Length);

            for (var index = 0; index < 65; index++)
                window.UpdateGpuMetrics(Ready(Adapter("CyberGems GPU", index)));
            var history = Assert.IsType<float[]>(gpuSpark.Values);
            Assert.Equal(60, history.Length);
            Assert.Equal(64f, history[^1]);
            Assert.Equal(5f, history[0]);
            window.UpdateGpuMetrics(new GpuTelemetrySnapshot(
                GpuMetricsStatus.Unavailable, Stopwatch.GetTimestamp(), new Dictionary<int, GpuProcessMeasurement>()));
            Assert.Equal("—", gpuValue.Text);
            Assert.Equal(0, ring.Percent);
            Assert.Equal(0, barFill.Height);
            Assert.Equal("—", barValue.Text);
            Assert.Empty(gpuSpark.Values);
            Assert.Equal(Strings.T("GpuUnavailable"), ReadTip(gpuRow).Detail);

            window.UpdateGpuMetrics(Ready(Adapter("CyberGems GPU", 30)), paused: true);
            Assert.Equal("—", gpuValue.Text);
            Assert.Empty(gpuSpark.Values);
            Assert.Equal(Strings.T("GpuPaused"), ReadTip(gpuRow).Detail);

            window.UpdateGpuMetrics(Ready(Stopwatch.GetTimestamp() - Stopwatch.Frequency * 4, Adapter("CyberGems GPU", 30)));
            Assert.Equal("—", gpuValue.Text);
            Assert.Empty(gpuSpark.Values);
            Assert.Equal(Strings.T("GpuUnavailable"), ReadTip(gpuRow).Detail);

            window.UpdateGpuMetrics(Ready(Adapter("CyberGems Software Renderer", 80, software: true)));
            Assert.Equal("—", gpuValue.Text);
            Assert.Empty(gpuSpark.Values);
            Assert.Equal(Strings.T("GpuUnavailable"), ReadTip(gpuRow).Detail);

            window.UpdateGpuMetrics(Ready(Adapter("CyberGems GPU", 33)));
            Assert.Equal($"{33:F1}%", gpuValue.Text);
            Assert.Equal(33f, Assert.Single(gpuSpark.Values!));
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task GpuFitsEachLayoutInEveryLanguageWithThemeTokens(AppTheme theme) => OnSta(() =>
    {
        var resources = CreateResources(theme);
        var settings = new AppSettings { WidgetAlwaysOnTop = false, WidgetShowGpu = true };
        var window = new FloatingMetricsWindow(settings, resources);
        try
        {
            var card = (FrameworkElement)window.FindName("WidgetCard");
            var gpuButtonFromName = new Dictionary<WidgetLayout, string>
            {
                [WidgetLayout.Expanded] = "GpuMetricButton",
                [WidgetLayout.Compact] = "GpuRingButton",
                [WidgetLayout.Minimal] = "GpuBarButton"
            };
            foreach (var language in Languages.All)
            {
                using var scope = Strings.UseLanguage(language);
                window.ApplyLocalization();
                Assert.Equal(Strings.T("Gpu"), ((TextBlock)window.FindName("GpuLabel")).Text);
                Assert.Equal(Strings.T("Gpu"), ((TextBlock)window.FindName("GpuRingLabel")).Text);
                Assert.Equal(Strings.T("Gpu"), ((TextBlock)window.FindName("GpuBarLabel")).Text);
                foreach (var layout in Enum.GetValues<WidgetLayout>())
                {
                    window.SetLayoutMode(layout);
                    window.UpdateMetrics(28.4, 20, 8.4, [0, 28.4f], [0, 8.4f], 46.2, [0, 46.2f], 7.4, 8.6, 16, "CyberGems CPU",
                        new object(), TimeSpan.FromMilliseconds(800));
                    window.UpdateDiskMetrics(new DiskTelemetrySnapshot { Status = DiskMetricsStatus.Ready, Combined = new DiskMetrics { ActivePercent = 15.5 } });
                    window.UpdateGpuMetrics(Ready(Adapter("CyberGems GPU", 63.4)));
                    card.Measure(new Size(window.Width, double.PositiveInfinity));
                    card.Arrange(new Rect(0, 0, window.Width, card.DesiredSize.Height));
                    card.UpdateLayout();

                    var expectedWidth = layout switch
                    {
                        WidgetLayout.Expanded => 330d,
                        WidgetLayout.Compact => 342d,
                        _ => 180d
                    };
                    Assert.Equal(expectedWidth, window.Width, 1);
                    var panel = (FrameworkElement)window.FindName(layout == WidgetLayout.Expanded ? "ExpandedPanel" : layout == WidgetLayout.Compact ? "CompactPanel" : "MinimalPanel");
                    var bounds = panel.TransformToAncestor(card).TransformBounds(new Rect(panel.RenderSize));
                    Assert.True(bounds.Right <= window.Width + 0.5, $"GPU {layout} overflows in {language.Code}: {bounds.Right} > {window.Width}");

                    var gpuButton = (Button)window.FindName(gpuButtonFromName[layout]);
                    Assert.Equal(Visibility.Visible, gpuButton.Visibility);
                    Assert.Equal(Strings.T("OpenGpuPerformance"), System.Windows.Automation.AutomationProperties.GetName(gpuButton));
                    Assert.Equal($"{63.4:F1}%", ((TextBlock)window.FindName(layout == WidgetLayout.Compact ? "GpuRingValueText" : "GpuValueText")).Text);
                }
            }

            var gpuBrushColor = ((SolidColorBrush)resources["GpuBrush"]).Color;
            var gpuSparkline = (SparklineControl)window.FindName("GpuSparkline")!;
            var gpuRing = (UsageRingControl)window.FindName("GpuRing")!;
            var gpuBarFill = (Border)window.FindName("GpuBarFill")!;
            Assert.Equal(gpuBrushColor, ((SolidColorBrush)gpuSparkline.StrokeBrush).Color);
            Assert.Equal(((SolidColorBrush)resources["GpuFillBrush"]).Color, ((SolidColorBrush)gpuSparkline.FillBrush!).Color);
            Assert.Equal(gpuBrushColor, ((SolidColorBrush)gpuRing.AccentBrush!).Color);
            Assert.Equal(gpuBrushColor, ((SolidColorBrush)gpuBarFill.Background).Color);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task GpuMenuToggleChangesWidthsAndMeters() => OnSta(() =>
    {
        using var scope = Strings.UseLanguage(Lang.English);
        var settings = new AppSettings { WidgetAlwaysOnTop = false };
        var window = new FloatingMetricsWindow(settings, CreateResources(AppTheme.CyberManager));
        try
        {
            var gpuItem = (MenuItem)window.FindName("WidgetGpuMeterItem");
            var gpuRow = (FrameworkElement)window.FindName("GpuMetricButton");
            var gpuRing = (FrameworkElement)window.FindName("GpuRingButton");
            var gpuBar = (FrameworkElement)window.FindName("GpuBarButton");
            var gpuSparkline = (SparklineControl)window.FindName("GpuSparkline");
            var ram = (FrameworkElement)window.FindName("RamMetricButton");
            var cpu = (FrameworkElement)window.FindName("CpuMetricButton");
            var disk = (FrameworkElement)window.FindName("DiskGraph");
            var ramTop = (FrameworkElement)window.FindName("RamTopSeparator");
            var gpuTop = (FrameworkElement)window.FindName("GpuTopSeparator");
            var diskTop = (FrameworkElement)window.FindName("DiskTopSeparator");

            Assert.False(settings.WidgetShowGpu);
            Assert.False(gpuItem.IsChecked);
            foreach (var layout in Enum.GetValues<WidgetLayout>())
            {
                window.SetLayoutMode(layout);
                Assert.True(window.Width <= 330);
                Assert.Equal(Visibility.Collapsed, gpuRow.Visibility);
                Assert.Equal(Visibility.Collapsed, gpuRing.Visibility);
                Assert.Equal(Visibility.Collapsed, gpuBar.Visibility);
            }

            settings.WidgetShowGpu = true;
            window.RefreshMetricVisibility();
            Assert.True(gpuItem.IsChecked);
            window.SetLayoutMode(WidgetLayout.Expanded);
            Assert.Equal(330, window.Width, 1);
            Assert.Equal(Visibility.Visible, gpuRow.Visibility);
            Assert.Equal(Visibility.Visible, gpuTop.Visibility);
            Assert.Equal(Visibility.Visible, diskTop.Visibility);
            window.SetLayoutMode(WidgetLayout.Compact);
            Assert.Equal(342, window.Width, 1);
            Assert.Equal(Visibility.Visible, gpuRing.Visibility);
            window.SetLayoutMode(WidgetLayout.Minimal);
            Assert.Equal(180, window.Width, 1);
            Assert.Equal(Visibility.Visible, gpuBar.Visibility);

            // Separators only sit above a visible row, even when a row in between is hidden.
            settings.WidgetShowGpu = false;
            window.SetLayoutMode(WidgetLayout.Expanded);
            settings.SetWidgetMetricVisible(WidgetMetric.Ram, false);
            settings.SetWidgetMetricVisible(WidgetMetric.Gpu, true);
            window.RefreshMetricVisibility();
            Assert.Equal(Visibility.Collapsed, ramTop.Visibility);
            Assert.Equal(Visibility.Visible, gpuTop.Visibility);
            Assert.Equal(Visibility.Visible, diskTop.Visibility);
            settings.SetWidgetMetricVisible(WidgetMetric.Cpu, false);
            settings.SetWidgetMetricVisible(WidgetMetric.Disk, false);
            window.RefreshMetricVisibility();
            Assert.True(cpu.Visibility == Visibility.Collapsed && ram.Visibility == Visibility.Collapsed && disk.Visibility == Visibility.Collapsed);
            Assert.Equal(Visibility.Collapsed, gpuTop.Visibility);
            Assert.Equal(Visibility.Collapsed, diskTop.Visibility);
            Assert.False(settings.SetWidgetMetricVisible(WidgetMetric.Gpu, false));
            Assert.True(settings.WidgetShowGpu);
            Assert.True(gpuSparkline.Values is null || gpuSparkline.Values.Length == 0);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task EnablingGpuNearScreenEdgeReclampsTheWidget() => OnSta(() =>
    {
        using var scope = Strings.UseLanguage(Lang.English);
        var area = MonitorPlacement.PrimaryWorkArea;
        var settings = new AppSettings
        {
            WidgetAlwaysOnTop = false,
            WidgetLayoutMode = WidgetLayout.Compact,
            WidgetBoundsSaved = true,
            WidgetLeft = area.Right - 244,
            WidgetTop = area.Bottom - 170
        };
        var window = new FloatingMetricsWindow(settings, CreateResources(AppTheme.CyberManager)) { ShowActivated = false };
        try
        {
            window.Show();
            window.UpdateLayout();
            Assert.Equal(244, window.Width, 1);
            settings.WidgetShowGpu = true;
            window.RefreshMetricVisibility();
            window.UpdateLayout();
            Assert.True(Math.Abs(window.Width - 342) <= 2, $"unexpected width {window.Width}, actual {window.ActualWidth}");
            Assert.True(window.Left + window.ActualWidth <= area.Right + 1,
                $"widget escaped the work area: {window.Left} + {window.ActualWidth} > {area.Right}");
        }
        finally { window.Close(); }
    });

    private static GpuTelemetrySnapshot Ready(params GpuAdapterMeasurement[] adapters) =>
        Ready(Stopwatch.GetTimestamp(), adapters);

    private static GpuTelemetrySnapshot Ready(long timestamp, params GpuAdapterMeasurement[] adapters) =>
        new(GpuMetricsStatus.Ready, timestamp, new Dictionary<int, GpuProcessMeasurement>()) { Adapters = adapters };

    private static GpuAdapterMeasurement Adapter(string model, double percent, bool software = false, string luid = "0x0_0x1")
    {
        var engine = new GpuEngineId(luid, 0, 0, "3D");
        return new GpuAdapterMeasurement(luid, 0, new GpuUsage(new Dictionary<GpuEngineId, double> { [engine] = percent }))
        {
            Hardware = new GpuHardwareInfo(1, model, 8UL * 1024 * 1024 * 1024, software)
        };
    }

    private static (string Title, string Value, string Detail, string Hint) ReadTip(FrameworkElement owner)
    {
        var toolTip = Assert.IsType<ToolTip>(owner.ToolTip);
        var content = Assert.IsType<MetricToolTipContent>(toolTip.Content);
        string Read(string name) => ((TextBlock)content.FindName(name)!).Text;
        return (Read("TitleText"), Read("ValueText"), Read("DetailText"), Read("HintText"));
    }

    private static ResourceDictionary CreateResources(AppTheme theme)
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["ModernMenuItem"] = new Style(typeof(MenuItem)),
            ["ModernMenuSeparator"] = new Style(typeof(Separator))
        };
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "src/CyberManager.UI/App.xaml"))) directory = directory.Parent;
        Assert.NotNull(directory);
        var document = XDocument.Load(Path.Combine(directory.FullName, "src/CyberManager.UI/App.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var menuStyle = document.Descendants(presentation + "Style").Single(element => (string?)element.Attribute(x + "Key") == "ModernContextMenu");
        var dictionary = new XElement(presentation + "ResourceDictionary", new XAttribute(XNamespace.Xmlns + "x", x), new XElement(menuStyle));
        resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(dictionary.ToString()));
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
        return resources;
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() => { try { action(); completion.SetResult(); } catch (Exception error) { completion.SetException(error); } }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(45));
    }
}
