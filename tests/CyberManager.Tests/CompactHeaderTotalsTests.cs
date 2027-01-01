using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Compact column headers: the CPU and RAM columns carry the machine-wide total under their
/// label, so the totals must stay inside their own column at every width, locale and zoom,
/// never clip and keep the sort arrow clear. Compact mode lets every column be hidden.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class CompactHeaderTotalsTests
{
    private const double HeaderHeight = 36;
    private static readonly double[] Widths = [500, 560, 700];
    private static readonly double[] Percentages = [0, 9.9, 10, 79.9, 80, 99.9, 100];
    private static readonly string[] TotalColumns = ["CpuPercent", "WorkingSetBytes", "DiskBytesPerSecond"];
    private static readonly string[] MenuColumnKeys = ["Process", "Pid", "Cpu", "Ram", "DiskLedLabel"];
    private static readonly Color CpuFallback = Color.FromRgb(0x10, 0xB9, 0x81);
    private static readonly Color RamFallback = Color.FromRgb(0x24, 0xA6, 0xB5);
    private static readonly Color DiskFallback = Color.FromRgb(0xA7, 0x8B, 0xFA);

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task TotalsSitInsideTheirOwnColumnAndFollowTheHeatRamp(AppTheme theme) => OnSta(() =>
    {
        var previousLanguage = Strings.Current;
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            var view = CreateView(theme);
            var grid = (DataGrid)view.FindName("CompactGrid");
            var cpu = (MetricHeaderContent)view.FindName("CpuHeader");
            var ram = (MetricHeaderContent)view.FindName("RamHeader");
            var disk = (DiskHeaderContent)view.FindName("DiskHeader");

            foreach (var language in Languages.All)
            {
                using var languageScope = Strings.UseLanguage(language);
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language.Code);
                view.ApplyLanguage();

                Assert.Equal(Strings.T("Cpu"), cpu.Label);
                Assert.Equal(Strings.T("Ram"), ram.Label);
                Assert.Equal(Strings.T("DiskLedLabel"), disk.Label);
                // The column menu lists headers by text, so the two-line header reads as its label.
                Assert.Equal(Strings.T("Ram"), ram.ToString());
                Assert.Equal(Strings.T("DiskLedLabel"), disk.ToString());

                foreach (var width in Widths)
                {
                    Rect[]? baseline = null;
                    foreach (var value in Percentages)
                    {
                        view.SetSystemMetrics(value, value, 8, "CyberGems", 16);
                        view.UpdateDiskMetrics(new DiskTelemetrySnapshot { Status = DiskMetricsStatus.Ready, Combined = new DiskMetrics { ActivePercent = value } });
                        Layout(view, width);
                        var label = $"{language.Code} width={width} value={value}";

                        // Two header rows: the DataGrid reports the height the list fit relies on.
                        Assert.Equal(HeaderHeight, grid.ColumnHeaderHeight);
                        Assert.Equal(HeaderHeight, HeaderOf(grid, "CpuPercent").ActualHeight, 1);

                        Assert.Equal($"{value:F1}%", cpu.Total);
                        Assert.Equal($"{value:F1}%", ram.Total);
                        Assert.Equal($"{value:F1}%", disk.Total);
                        var expectedCpu = UsageHeat.ColorFor(value, UsageHeat.FromResource("CpuColor", CpuFallback));
                        var expectedRam = UsageHeat.ColorFor(value, UsageHeat.FromResource("RamColor", RamFallback));
                        var expectedDisk = UsageHeat.ColorFor(value, UsageHeat.FromResource("DiskColor", DiskFallback));
                        Assert.Equal(expectedCpu, ((SolidColorBrush)cpu.TotalBrush).Color);
                        Assert.Equal(expectedRam, ((SolidColorBrush)ram.TotalBrush).Color);
                        Assert.Equal(expectedDisk, ((SolidColorBrush)disk.TotalBrush).Color);

                        // The columns keep their place while only the digits change; the totals hang
                        // from the left padding under their label.
                        var cpuBounds = Bounds(cpu, view);
                        var ramBounds = Bounds(ram, view);
                        var cpuColumn = Bounds(HeaderOf(grid, "CpuPercent"), view);
                        var ramColumn = Bounds(HeaderOf(grid, "WorkingSetBytes"), view);
                        baseline ??= [cpuColumn, ramColumn, cpuBounds, ramBounds];
                        Assert.Equal(baseline[0].X, cpuColumn.X, 0.5);
                        Assert.Equal(baseline[0].Width, cpuColumn.Width, 0.5);
                        Assert.Equal(baseline[1].X, ramColumn.X, 0.5);
                        Assert.Equal(baseline[1].Width, ramColumn.Width, 0.5);
                        Assert.Equal(baseline[2].X, cpuBounds.X, 0.5);
                        Assert.Equal(baseline[3].X, ramBounds.X, 0.5);
                        Assert.True(cpuColumn.Right <= ramColumn.Left, $"{label}: CPU column overlaps RAM column");

                        AssertInsideHeader(view, grid, cpu, "CpuPercent", label);
                        AssertInsideHeader(view, grid, ram, "WorkingSetBytes", label);
                        AssertInsideHeader(view, grid, disk, "DiskBytesPerSecond", label);
                        AssertFits(cpu.TotalElement, label);
                        AssertFits(ram.TotalElement, label);
                        AssertFits(disk.TotalElement, label);
                    }
                }
            }

            // The ramp turns the total red once usage is critical, whatever the metric colour.
            view.SetSystemMetrics(10, 10, 8, "CyberGems", 16);
            var calm = ((SolidColorBrush)cpu.TotalBrush).Color;
            view.SetSystemMetrics(95, 95, 8, "CyberGems", 16);
            var hot = ((SolidColorBrush)cpu.TotalBrush).Color;
            Assert.NotEqual(calm, hot);
        }
        finally { Strings.Current = previousLanguage; CultureInfo.CurrentCulture = previousCulture; }
    });

    [Fact]
    public Task SortArrowStaysClearOfTheTotalAndTheLabelKeepsTheHeaderForeground() => OnSta(() =>
    {
        var view = CreateView(AppTheme.CyberManager);
        var grid = (DataGrid)view.FindName("CompactGrid");
        view.SetSystemMetrics(100, 100, 8, "CyberGems", 16);
        Layout(view, 500);

        var cpuColumn = grid.Columns.Single(column => column.SortMemberPath == "CpuPercent");
        cpuColumn.SortDirection = System.ComponentModel.ListSortDirection.Descending;
        Layout(view, 500);

        var header = HeaderOf(grid, "CpuPercent");
        header.ApplyTemplate();
        var arrow = Assert.IsType<System.Windows.Shapes.Path>(header.Template.FindName("SortArrow", header));
        Assert.Equal(Visibility.Visible, arrow.Visibility);
        var cpu = (MetricHeaderContent)view.FindName("CpuHeader");
        Assert.True(Bounds(cpu, view).Right + 0.5 <= Bounds(arrow, view).Left, "sort arrow overlaps the total");
        Assert.True(Bounds(arrow, view).Right <= Bounds(header, view).Right + 0.5, "sort arrow leaves the column");
    });

    [Theory]
    [InlineData(11)]
    [InlineData(13)]
    [InlineData(17)]
    public Task TotalColumnsNeverNarrowBelowTheirHeader(double fontSize) => OnSta(() =>
    {
        var view = CreateView(AppTheme.CyberManager);
        view.RowFontSize = fontSize;
        var grid = (DataGrid)view.FindName("CompactGrid");
        foreach (var width in Widths)
        {
            view.SetSystemMetrics(100, 100, 8, "CyberGems", 16);
            view.UpdateDiskMetrics(new DiskTelemetrySnapshot { Status = DiskMetricsStatus.Ready, Combined = new DiskMetrics { ActivePercent = 100 } });
            Layout(view, width);
            foreach (var sortPath in TotalColumns)
            {
                var column = grid.Columns.Single(c => c.SortMemberPath == sortPath);
                column.SortDirection = System.ComponentModel.ListSortDirection.Ascending;
                Layout(view, width);
                Assert.True(column.MinWidth >= 64, $"{sortPath} can shrink under its total at {fontSize}px");
                Assert.True(column.ActualWidth + 0.5 >= column.MinWidth, $"{sortPath} is narrower than its minimum at {fontSize}px");
                var header = HeaderOf(grid, sortPath);
                header.ApplyTemplate();
                var total = (MetricHeaderContent)column.Header;
                var arrow = (System.Windows.Shapes.Path)header.Template.FindName("SortArrow", header);
                Assert.True(Bounds(total, view).Right + 0.5 <= Bounds(arrow, view).Left,
                    $"{sortPath}: total overlaps the sort arrow at {fontSize}px, width {width}");
                Assert.True(Bounds(arrow, view).Right <= Bounds(header, view).Right + 0.5,
                    $"{sortPath}: sort arrow is clipped at {fontSize}px, width {width}");
            }
        }
    });

    [Theory]
    [InlineData(11, 12)]
    [InlineData(12, 13)]
    [InlineData(13, 14)]
    [InlineData(17, 18)]
    public Task TotalsAreSlightlyLargerThanRowTextAndScaleWithZoom(double fontSize, double expectedTotal) => OnSta(() =>
    {
        var view = CreateView(AppTheme.CyberManager);
        view.RowFontSize = fontSize;
        view.SetSystemMetrics(100, 100, 8, "CyberGems", 16);
        view.UpdateDiskMetrics(new DiskTelemetrySnapshot { Status = DiskMetricsStatus.Ready, Combined = new DiskMetrics { ActivePercent = 100 } });
        var grid = (DataGrid)view.FindName("CompactGrid");
        var totals = new (string SortPath, MetricHeaderContent Header)[]
        {
            ("CpuPercent", (MetricHeaderContent)view.FindName("CpuHeader")),
            ("WorkingSetBytes", (MetricHeaderContent)view.FindName("RamHeader")),
            ("DiskBytesPerSecond", (DiskHeaderContent)view.FindName("DiskHeader"))
        };

        foreach (var width in Widths)
        {
            foreach (var column in grid.Columns.Where(c => TotalColumns.Contains(c.SortMemberPath)))
                column.SortDirection = System.ComponentModel.ListSortDirection.Descending;
            Layout(view, width);
            Assert.True(grid.ColumnHeaderHeight >= HeaderHeight, "the header band shrank beneath its base height");
            foreach (var (sortPath, headerContent) in totals)
            {
                var label = $"{sortPath} size={fontSize} width={width}";
                Assert.True(headerContent.TotalElement.FontSize > fontSize,
                    $"{label}: total {headerContent.TotalElement.FontSize:F1}px is not larger than the row text");
                Assert.Equal(expectedTotal, headerContent.TotalElement.FontSize, 1);
                AssertInsideHeader(view, grid, headerContent, sortPath, label);
                AssertFits(headerContent.TotalElement, label);
                var header = HeaderOf(grid, sortPath);
                var arrow = (System.Windows.Shapes.Path)header.Template.FindName("SortArrow", header);
                Assert.True(Bounds(headerContent, view).Right + 0.5 <= Bounds(arrow, view).Left,
                    $"{label}: total overlaps the sort arrow");
                Assert.True(Bounds(arrow, view).Right <= Bounds(header, view).Right + 0.5,
                    $"{label}: sort arrow is clipped");
            }
        }
        if (fontSize >= 16)
            Assert.True(grid.ColumnHeaderHeight > HeaderHeight, "the header band did not grow for the largest totals");
    });

    [Fact]
    public Task AllCompactColumnsCanBeHiddenAndRestoredFromTheMenu() => OnSta(() =>
    {
        var view = CreateView(AppTheme.CyberManager);
        view.ApplyLanguage();
        var grid = (DataGrid)view.FindName("CompactGrid");
        var menu = new ContextMenu();
        view.PopulateColumnVisibilityMenu(menu);
        var items = menu.Items.OfType<MenuItem>().ToArray();
        Assert.Equal(
            MenuColumnKeys.Select(key => Strings.T(key)),
            items.Select(item => item.Header?.ToString()));
        Assert.All(items, item => Assert.True(item.IsEnabled));
        Assert.All(items, item => Assert.True(item.IsChecked));

        foreach (var item in items)
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.All(grid.Columns, column => Assert.Equal(Visibility.Collapsed, column.Visibility));

        var moreItem = new MenuItem();
        view.PopulateMoreColumnItems(moreItem.Items);
        var moreItems = moreItem.Items.OfType<MenuItem>().ToArray();
        Assert.Equal(5, moreItems.Length);
        Assert.All(moreItems, item => Assert.False(item.IsChecked));
        Assert.All(moreItems, item => Assert.True(item.IsEnabled));
        Assert.All(moreItems, item => Assert.True(item.StaysOpenOnClick));
        moreItems[2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(Visibility.Visible, grid.Columns.Single(c => c.SortMemberPath == "CpuPercent").Visibility);
    });

    [Fact]
    public Task CompactColumnVisibilityRoundTripsThroughHiddenColumnsAndRaisesChange() => OnSta(() =>
    {
        var view = CreateView(AppTheme.CyberManager);
        view.ApplyLanguage();
        var grid = (DataGrid)view.FindName("CompactGrid");
        var changes = 0;
        view.ColumnVisibilityChanged += (_, _) => changes++;

        foreach (var path in TotalColumns)
            view.ToggleColumnVisibility(grid.Columns.Single(column => column.SortMemberPath == path));

        Assert.Equal(3, changes);
        Assert.Equal("CpuPercent,WorkingSetBytes,DiskBytesPerSecond", view.HiddenColumns);

        var restored = CreateView(AppTheme.CyberManager);
        restored.ApplyHiddenColumns(view.HiddenColumns);
        var restoredGrid = (DataGrid)restored.FindName("CompactGrid");
        foreach (var column in restoredGrid.Columns)
        {
            var expected = column.SortMemberPath is "CpuPercent" or "WorkingSetBytes" or "DiskBytesPerSecond"
                ? Visibility.Collapsed
                : Visibility.Visible;
            Assert.Equal(expected, column.Visibility);
        }
        Assert.Equal(view.HiddenColumns, restored.HiddenColumns);

        // Empty or missing persisted values restore the default column layout.
        restored.ApplyHiddenColumns("");
        Assert.All(restoredGrid.Columns, column => Assert.Equal(Visibility.Visible, column.Visibility));
        Assert.Equal("", restored.HiddenColumns);
    });

    [Fact]
    public Task HiddenCompactColumnsKeepTheEmptyHeaderStripMenuReachable() => OnSta(() =>
    {
        var view = CreateView(AppTheme.CyberManager);
        var window = new Window
        {
            Content = view, Width = 560, Height = 400, Left = -10000, Top = -10000,
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual
        };
        try
        {
            window.Show();
            view.ApplyLanguage();
            Layout(view, 560);
            var grid = (DataGrid)view.FindName("CompactGrid");
            foreach (var column in grid.Columns) column.Visibility = Visibility.Collapsed;
            Layout(view, 560);
            Assert.True(view.TryOpenColumnMenuForStrip(grid, new Point(200, 16)));
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task TotalHeadersCarryTheMetricTooltipOnceShown() => OnSta(() =>
    {
        var view = CreateView(AppTheme.CyberManager);
        var window = new Window { Content = view, Width = 560, Height = 400, Left = -10000, Top = -10000,
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual };
        try
        {
            window.Show();
            view.SetSystemMetrics(42.5, 61.25, 8, "CyberGems Sample CPU", 16);
            view.UpdateDiskMetrics(new DiskTelemetrySnapshot
            {
                Status = DiskMetricsStatus.Ready,
                Combined = new DiskMetrics { ActivePercent = 37.5, ReadBytesPerSecond = 3_000_000, WriteBytesPerSecond = 1_000_000 }
            });
            view.SetDiskActivity(new DiskActivityReading(true, true, true));
            window.UpdateLayout();
            Drain();

            var grid = (DataGrid)view.FindName("CompactGrid");
            var cpuTip = Assert.IsType<MetricToolTipContent>(Assert.IsType<ToolTip>(HeaderOf(grid, "CpuPercent").ToolTip).Content);
            var ramTip = Assert.IsType<MetricToolTipContent>(Assert.IsType<ToolTip>(HeaderOf(grid, "WorkingSetBytes").ToolTip).Content);
            Assert.Contains("CyberGems Sample CPU", cpuTip.DetailText.Text);
            Assert.Equal($"{42.5:F1}%", cpuTip.ValueText.Text);
            Assert.Equal($"{61.25:F1}%", ramTip.ValueText.Text);
            Assert.Contains(Strings.T("TotalRam", 16), ramTip.DetailText.Text);
            var diskTip = Assert.IsType<MetricToolTipContent>(Assert.IsType<ToolTip>(HeaderOf(grid, "DiskBytesPerSecond").ToolTip).Content);
            Assert.Equal($"{37.5:F1}%", diskTip.ValueText.Text);
            Assert.Contains(DiskMetricFormatting.Rate(3_000_000), diskTip.DetailText.Text);
            Assert.Contains(Strings.T("DiskReadingWriting"), diskTip.DetailText.Text);
            Assert.Equal(MetricToolTipContent.ShowDelayMs, ToolTipService.GetInitialShowDelay(HeaderOf(grid, "DiskBytesPerSecond")));
            Assert.Equal(MetricToolTipContent.ShowDelayMs, ToolTipService.GetBetweenShowDelay(HeaderOf(grid, "DiskBytesPerSecond")));
            // The other columns keep no metric tooltip.
            Assert.Null(HeaderOf(grid, "Pid").ToolTip);
        }
        finally { window.Close(); }
    });

    private static CompactProcessView CreateView(AppTheme theme)
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
        };
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
        return new CompactProcessView(resources) { FontFamily = new FontFamily("Segoe UI") };
    }

    private static void Layout(CompactProcessView view, double width)
    {
        view.Measure(new Size(width, 400));
        view.Arrange(new Rect(0, 0, width, 400));
        view.UpdateLayout();
    }

    private static Rect Bounds(FrameworkElement element, Visual ancestor) =>
        element.TransformToAncestor(ancestor).TransformBounds(new Rect(element.RenderSize));

    private static DataGridColumnHeader HeaderOf(DataGrid grid, string sortMemberPath)
    {
        var header = Descendants(grid).OfType<DataGridColumnHeader>()
            .Single(item => item.Column?.SortMemberPath == sortMemberPath);
        header.ApplyTemplate();
        return header;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void AssertInsideHeader(CompactProcessView view, DataGrid grid, FrameworkElement content, string sortMemberPath, string label)
    {
        var contentBounds = Bounds(content, view);
        var headerBounds = Bounds(HeaderOf(grid, sortMemberPath), view);
        Assert.True(contentBounds.Width > 0 && contentBounds.Height > 0, $"{label}: empty header content");
        Assert.True(contentBounds.Left >= headerBounds.Left - 0.5 && contentBounds.Right <= headerBounds.Right + 0.5,
            $"{label}: {sortMemberPath} total leaves its column (content {contentBounds.Left:F1}..{contentBounds.Right:F1}, column {headerBounds.Left:F1}..{headerBounds.Right:F1})");
        Assert.True(contentBounds.Top >= headerBounds.Top - 0.5 && contentBounds.Bottom <= headerBounds.Bottom + 0.5,
            $"{label}: {sortMemberPath} total leaves the header band");
    }

    private static void AssertFits(TextBlock text, string label)
    {
        var probe = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight };
        Typography.SetNumeralAlignment(probe, FontNumeralAlignment.Tabular);
        probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Assert.True(probe.DesiredSize.Width <= text.ActualWidth + 0.5, $"Clipped total: {label} '{text.Text}' needs {probe.DesiredSize.Width:F1}, has {text.ActualWidth:F1}");
    }

    private static void Drain()
    {
        var frame = new System.Windows.Threading.DispatcherFrame();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        System.Windows.Threading.Dispatcher.PushFrame(frame);
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(60));
    }
}
