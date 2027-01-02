using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Xml.Linq;
using System.IO;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class FloatingMetricsLayoutTests
{
    private static readonly double[] Percentages = [0, 9.9, 100];
    private static readonly Point[] ButtonPoints = [new(3, 3), new(11, 11), new(19, 19), new(3, 19), new(19, 3)];

    [Fact]
    public Task RoundedCardUsesAntiAliasedEdges() => OnSta(() =>
    {
        var window = new FloatingMetricsWindow(new AppSettings { WidgetAlwaysOnTop = false }, CreateResources(AppTheme.CyberManager));
        Assert.False(window.UseLayoutRounding, "Layout rounding breaks the rounded card border at scaled DPI.");
        Assert.False(window.SnapsToDevicePixels, "Pixel snapping turns the rounded card border into dotted arcs.");
    });

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task RoundedCardKeepsVisibleBorder(AppTheme theme) => OnSta(() =>
    {
        var resources = CreateResources(theme);
        var window = new FloatingMetricsWindow(new AppSettings { WidgetAlwaysOnTop = false }, resources);
        try
        {
            var card = (Border)window.FindName("WidgetCard")!;
            Assert.Same(resources["BorderLightBrush"], card.BorderBrush);
            Assert.Equal(new Thickness(1), card.BorderThickness);
            var cardColor = ((SolidColorBrush)resources["CardBrush"]).Color;
            var borderColor = ((SolidColorBrush)resources["BorderLightBrush"]).Color;
            Assert.True(RelativeLuminanceDifference(cardColor, borderColor) > 0.04,
                $"The widget border is too close to {theme}'s card color and vanishes on the rounded arcs.");
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task AllLayoutsFitAndKeepMetricBoundsStable(AppTheme theme) => OnSta(() =>
    {
        var resources = CreateResources(theme);
        var window = new FloatingMetricsWindow(new AppSettings { WidgetAlwaysOnTop = false }, resources);
        try
        {
            var card = (FrameworkElement)window.FindName("WidgetCard");
            foreach (var language in Languages.All)
            {
                using var scope = Strings.UseLanguage(language);
                window.ApplyLocalization();
                foreach (var layout in Enum.GetValues<WidgetLayout>())
                {
                    window.SetLayoutMode(layout);
                    Rect? previous = null;
                    foreach (var value in Percentages)
                    {
                        window.UpdateMetrics(value, value, 0, [0, (float)value], [0, 0], value, [0, (float)value], 8, 8, 16, "CyberGems CPU", new object(), TimeSpan.FromSeconds(1));
                        window.UpdateDiskMetrics(new DiskTelemetrySnapshot { Status = DiskMetricsStatus.Ready, Combined = new DiskMetrics { ActivePercent = value } });
                        card.Measure(new Size(window.Width, double.PositiveInfinity));
                        card.Arrange(new Rect(0, 0, window.Width, card.DesiredSize.Height)); card.UpdateLayout();
                        var brand = (FrameworkElement)window.FindName("Brand");
                        var more = (FrameworkElement)window.FindName("MoreButton");
                        var brandBounds = brand.TransformToAncestor(card).TransformBounds(new Rect(brand.RenderSize));
                        var moreBounds = more.TransformToAncestor(card).TransformBounds(new Rect(more.RenderSize));
                        var menu = (ContextMenu)window.FindName("WidgetMenu");
                        Assert.True(menu.VerticalOffset >= 0, "The popup's transparent margin must not cover its 22-DIP owner button.");
                        foreach (var point in ButtonPoints)
                        {
                            DependencyObject? hit = VisualTreeHelper.HitTest(more, point)?.VisualHit;
                            while (hit != null && !ReferenceEquals(hit, more)) hit = VisualTreeHelper.GetParent(hit);
                            Assert.Same(more, hit);
                        }
                        Assert.True(brandBounds.Right < moreBounds.Left, $"Header overlap: {language.Code}, {layout}");
                        var metric = (FrameworkElement)window.FindName(layout == WidgetLayout.Minimal ? "MinimalPanel" : layout == WidgetLayout.Compact ? "CompactPanel" : "ExpandedPanel");
                        var bounds = metric.TransformToAncestor(card).TransformBounds(new Rect(metric.RenderSize));
                        Assert.True(bounds.Right <= window.Width);
                        if (previous is { } baseline) Assert.Equal(baseline, bounds);
                        previous = bounds;
                        Assert.Equal(layout == WidgetLayout.Expanded ? Visibility.Visible : Visibility.Collapsed, ((FrameworkElement)window.FindName("BrandName")).Visibility);
                        Assert.Equal(layout == WidgetLayout.Compact ? Visibility.Visible : Visibility.Collapsed, ((FrameworkElement)window.FindName("DiskActivityLed")).Visibility);
                        if (layout == WidgetLayout.Minimal)
                            Assert.Equal(value * 0.64, ((FrameworkElement)window.FindName("DiskBarFill")).Height, 5);
                    }
                }
            }
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task MoreKeepsItsPlateWhileTheMenuIsOpenWithoutPointerHover(AppTheme theme) => OnSta(() =>
    {
        var resources = CreateResources(theme);
        var window = new FloatingMetricsWindow(new AppSettings { WidgetAlwaysOnTop = false }, resources);
        var menu = (ContextMenu)window.FindName("WidgetMenu");
        try
        {
            var button = (Button)window.FindName("MoreButton");
            button.ApplyTemplate();
            // Keep the popup invisible and uncaptured: only its real open-state binding is under test.
            menu.Visibility = Visibility.Collapsed;
            menu.StaysOpen = true;
            menu.IsOpen = true;
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert.True(menu.IsOpen);
            Assert.False(button.IsMouseOver);
            Assert.Same(resources["CardSecondaryBrush"], button.Background);
            var plate = (Border)button.Template.FindName("Bd", button);
            Assert.Same(button.Background, plate.Background);
            menu.IsOpen = false;
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert.Equal((byte)0, Assert.IsType<SolidColorBrush>(button.Background).Color.A);
        }
        finally { menu.IsOpen = false; window.Close(); }
    });

    private static double RelativeLuminanceDifference(Color first, Color second) =>
        Math.Abs(RelativeLuminance(first) - RelativeLuminance(second));

    private static double RelativeLuminance(Color color)
    {
        static double Channel(byte value)
        {
            var srgb = value / 255.0;
            return srgb <= 0.04045 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    [Fact]
    public Task LargeWidgetDiskRowAlignsAndMatchesCpuAndRamTypography() => OnSta(() =>
    {
        var window = new FloatingMetricsWindow(new AppSettings { WidgetAlwaysOnTop = false }, CreateResources(AppTheme.CyberManager));
        try
        {
            window.SetLayoutMode(WidgetLayout.Expanded);
            var card = (FrameworkElement)window.FindName("WidgetCard");
            card.Measure(new Size(window.Width, double.PositiveInfinity));
            card.Arrange(new Rect(0, 0, window.Width, card.DesiredSize.Height));
            card.UpdateLayout();
            var cpuLabel = (TextBlock)window.FindName("CpuLabel");
            var ramLabel = (TextBlock)window.FindName("RamLabel");
            var cpuValue = (TextBlock)window.FindName("CpuValueText");
            var ramValue = (TextBlock)window.FindName("RamValueText");
            var cpuSpark = (FrameworkElement)window.FindName("CpuSparkline");
            var diskGraph = (CyberManager.UI.Controls.DiskMetricDisplay)window.FindName("DiskGraph");
            var diskLabel = (TextBlock)diskGraph.FindName("FullLabel");
            var diskValue = (TextBlock)diskGraph.FindName("FullValue");
            var diskSpark = (FrameworkElement)diskGraph.FindName("ActivityGraph");
            var led = (CyberManager.UI.Controls.DiskActivityLed)diskGraph.FindName("FullActivityLed");
            Assert.Equal(cpuLabel.FontSize, diskLabel.FontSize);
            Assert.Equal(ramLabel.FontSize, diskLabel.FontSize);
            Assert.Equal(cpuLabel.FontWeight, diskLabel.FontWeight);
            Assert.Equal(ramLabel.FontWeight, diskLabel.FontWeight);
            Assert.Equal(11, diskLabel.FontSize, 1);
            Assert.True(led.LensSize > 8, "the disk lamp did not grow with the caption");
            Assert.Equal(8.4 / 11, led.LensSize / diskLabel.FontSize, 2);

            Assert.Equal(cpuValue.FontSize, diskValue.FontSize);
            Assert.Equal(ramValue.FontSize, diskValue.FontSize);
            Assert.Equal(19, diskValue.FontSize, 1);
            Assert.Equal(cpuValue.FontWeight, diskValue.FontWeight);
            Assert.Equal(ramValue.FontWeight, diskValue.FontWeight);

            Rect Bounds(FrameworkElement element) =>
                element.TransformToAncestor(card).TransformBounds(new Rect(element.RenderSize));
            var cpuLabelBounds = Bounds(cpuLabel);
            var ramLabelBounds = Bounds(ramLabel);
            var diskLabelBounds = Bounds(diskLabel);
            var cpuValueBounds = Bounds(cpuValue);
            var ramValueBounds = Bounds(ramValue);
            var diskValueBounds = Bounds(diskValue);
            var cpuSparkBounds = Bounds(cpuSpark);
            var diskSparkBounds = Bounds(diskSpark);
            Assert.Equal(cpuLabelBounds.Left, ramLabelBounds.Left, 1);
            Assert.Equal(cpuLabelBounds.Left, diskLabelBounds.Left, 1);
            Assert.Equal(cpuValueBounds.Left, ramValueBounds.Left, 1);
            Assert.Equal(cpuValueBounds.Left, diskValueBounds.Left, 1);
            Assert.Equal(cpuValueBounds.Top - cpuLabelBounds.Top, diskValueBounds.Top - diskLabelBounds.Top, 1);
            Assert.Equal(cpuSparkBounds.Left, diskSparkBounds.Left, 1);
            Assert.Equal(cpuSparkBounds.Height, diskSparkBounds.Height, 1);
            Assert.Equal(34, diskSparkBounds.Height, 1);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task EveryMetricOpensItsCorrespondingPerformanceViewInEverySize() => OnSta(() =>
    {
        var settings = new AppSettings { WidgetAlwaysOnTop = false, WidgetShowGpu = true };
        var window = new FloatingMetricsWindow(settings, CreateResources(AppTheme.CyberManager));
        var actions = new List<WidgetMenuAction>();
        window.MenuActionRequested += actions.Add;
        try
        {
            var style = window.FindResource("WidgetMetricButton");
            foreach (var language in Languages.All)
            {
                using var scope = Strings.UseLanguage(language);
                window.ApplyLocalization();
                foreach (var layout in Enum.GetValues<WidgetLayout>())
                {
                    window.SetLayoutMode(layout);
                    var cpu = (Button)window.FindName(layout == WidgetLayout.Expanded ? "CpuMetricButton" : layout == WidgetLayout.Compact ? "CpuRingButton" : "CpuBarButton");
                    var ram = (Button)window.FindName(layout == WidgetLayout.Expanded ? "RamMetricButton" : layout == WidgetLayout.Compact ? "RamRingButton" : "RamBarButton");
                    var gpu = (Button)window.FindName(layout == WidgetLayout.Expanded ? "GpuMetricButton" : layout == WidgetLayout.Compact ? "GpuRingButton" : "GpuBarButton");
                    var disk = layout == WidgetLayout.Minimal ? (Button)window.FindName("DiskBarButton")
                        : (Button)((UserControl)window.FindName(layout == WidgetLayout.Expanded ? "DiskGraph" : "DiskActivityLed")).FindName("ActivityButton");
                    Assert.Equal(Strings.T("OpenCpuPerformance"), System.Windows.Automation.AutomationProperties.GetName(cpu));
                    Assert.Equal(Strings.T("OpenMemoryPerformance"), System.Windows.Automation.AutomationProperties.GetName(ram));
                    Assert.Equal(Strings.T("OpenGpuPerformance"), System.Windows.Automation.AutomationProperties.GetName(gpu));
                    foreach (var button in new[] { cpu, ram, gpu, disk })
                    {
                        Assert.True(Assert.IsType<CyberManager.UI.Controls.DraggableWidgetButton>(button).IsWindowDragEnabled);
                        Assert.Same(style, button.Style);
                        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    Assert.Equal(WidgetMenuAction.CpuPerformance, actions[^4]);
                    Assert.Equal(WidgetMenuAction.MemoryPerformance, actions[^3]);
                    Assert.Equal(WidgetMenuAction.GpuPerformance, actions[^2]);
                    Assert.Equal(WidgetMenuAction.DiskPerformance, actions[^1]);
                }
            }
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task HiddenMetersCollapseEveryLayoutAndKeepOneVisible(AppTheme theme) => OnSta(() =>
    {
        using var scope = Strings.UseLanguage(Lang.English);
        var settings = new AppSettings { WidgetAlwaysOnTop = false };
        var window = new FloatingMetricsWindow(settings, CreateResources(theme));
        try
        {
            var cpuRow = (FrameworkElement)window.FindName("CpuMetricButton");
            var ramRow = (FrameworkElement)window.FindName("RamMetricButton");
            var diskRow = (FrameworkElement)window.FindName("DiskGraph");
            var ramTopSeparator = (FrameworkElement)window.FindName("RamTopSeparator");
            var gpuTopSeparator = (FrameworkElement)window.FindName("GpuTopSeparator");
            var diskTopSeparator = (FrameworkElement)window.FindName("DiskTopSeparator");
            var cpuRing = (FrameworkElement)window.FindName("CpuRingButton");
            var ramRing = (FrameworkElement)window.FindName("RamRingButton");
            var diskLed = (FrameworkElement)window.FindName("DiskActivityLed");
            var cpuBar = (FrameworkElement)window.FindName("CpuBarButton");
            var ramBar = (FrameworkElement)window.FindName("RamBarButton");
            var diskBar = (FrameworkElement)window.FindName("DiskBarButton");
            var cpuItem = (MenuItem)window.FindName("WidgetCpuMeterItem");
            var ramItem = (MenuItem)window.FindName("WidgetRamMeterItem");
            var gpuItem = (MenuItem)window.FindName("WidgetGpuMeterItem");
            var diskItem = (MenuItem)window.FindName("WidgetDiskMeterItem");

            foreach (var layout in Enum.GetValues<WidgetLayout>())
            {
                window.SetLayoutMode(layout);
                foreach (var element in new[] { cpuRow, ramRow, diskRow, cpuRing, ramRing, cpuBar, ramBar, diskBar })
                    Assert.Equal(Visibility.Visible, element.Visibility);
                Assert.Equal(Visibility.Collapsed, ((FrameworkElement)window.FindName("GpuMetricButton")).Visibility);
                Assert.Equal(Visibility.Collapsed, gpuTopSeparator.Visibility);
                Assert.Equal(layout == WidgetLayout.Compact ? Visibility.Visible : Visibility.Collapsed, diskLed.Visibility);
                Assert.True(cpuItem.IsChecked && ramItem.IsChecked && diskItem.IsChecked);
                Assert.False(gpuItem.IsChecked);
                Assert.True(cpuItem.IsEnabled && ramItem.IsEnabled && gpuItem.IsEnabled && diskItem.IsEnabled);

                // The menu path hides a meter, refreshes the layout and persists through the shared settings.
                ramItem.IsChecked = false;
                ramItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.False(settings.WidgetShowRam);
                Assert.True(settings.SetWidgetMetricVisible(WidgetMetric.Disk, false));
                window.RefreshMetricVisibility();

                Assert.Equal(Visibility.Visible, cpuRow.Visibility);
                Assert.Equal(Visibility.Collapsed, ramRow.Visibility);
                Assert.Equal(Visibility.Collapsed, diskRow.Visibility);
                Assert.Equal(Visibility.Collapsed, ramTopSeparator.Visibility);
                Assert.Equal(Visibility.Collapsed, gpuTopSeparator.Visibility);
                Assert.Equal(Visibility.Collapsed, diskTopSeparator.Visibility);
                Assert.Equal(Visibility.Collapsed, ramRing.Visibility);
                Assert.Equal(Visibility.Collapsed, diskLed.Visibility);
                Assert.Equal(Visibility.Collapsed, ramBar.Visibility);
                Assert.Equal(Visibility.Collapsed, diskBar.Visibility);
                Assert.Equal(Visibility.Visible, cpuBar.Visibility);
                Assert.True(cpuItem.IsChecked);
                Assert.False(cpuItem.IsEnabled);
                Assert.NotNull(cpuItem.ToolTip);
                Assert.False(settings.SetWidgetMetricVisible(WidgetMetric.Cpu, false));
                Assert.True(settings.WidgetShowCpu);

                Assert.True(settings.SetWidgetMetricVisible(WidgetMetric.Ram, true));
                Assert.True(settings.SetWidgetMetricVisible(WidgetMetric.Disk, true));
                window.RefreshMetricVisibility();
                Assert.True(cpuItem.IsEnabled && ramItem.IsEnabled && gpuItem.IsEnabled && diskItem.IsEnabled);
                Assert.Null(cpuItem.ToolTip);
            }
        }
        finally { window.Close(); }
    });

    private static ResourceDictionary CreateResources(AppTheme theme)
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["ModernMenuItem"] = new Style(typeof(MenuItem)),
            ["ModernMenuSeparator"] = new Style(typeof(Separator))
        };
        // Use the production popup geometry: its transparent shadow margin caused the
        // original center-click failure and cannot be replaced by a plain test style.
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
