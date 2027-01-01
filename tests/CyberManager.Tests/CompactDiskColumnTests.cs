using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The compact Disk column: per-process throughput from the NT snapshot, the machine-wide total
/// and activity lamp right of its localised caption, and enough width for the values, label,
/// lamp and sort arrow at every zoom level and locale. Moving the total into the header makes it
/// a pinned total column like CPU and RAM.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class CompactDiskColumnTests
{
    private static readonly double[] Widths = [500, 560, 700];
    private static readonly double[] FontSizes = [11, 13, 17];
    private static readonly string[] RateTexts = ["12.4 MB/s", "999.9 MB/s"];
    private static readonly Color DiskFallback = Color.FromRgb(0xA7, 0x8B, 0xFA);

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task DiskColumnShowsThroughputAndFitsAtEverySize(AppTheme theme) => OnSta(() =>
    {
        var previousLanguage = Strings.Current;
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            var view = CreateView(theme);
            var grid = (DataGrid)view.FindName("CompactGrid");
            var column = Assert.IsType<DataGridTextColumn>(
                grid.Columns.Single(c => c.SortMemberPath == "DiskBytesPerSecond"));
            Assert.Equal("DiskFormatted", (column.Binding as Binding)?.Path.Path);
            var tooltipSetter = Assert.Single(column.ElementStyle.Setters.OfType<Setter>(),
                setter => setter.Property == FrameworkElement.ToolTipProperty);
            Assert.Equal("DiskRatesDetails", Assert.IsType<Binding>(tooltipSetter.Value).Path.Path);
            var headerContent = Assert.IsType<DiskHeaderContent>(column.Header);
            Assert.Same(headerContent, view.FindName("DiskHeader"));

            foreach (var language in Languages.All)
            {
                using var languageScope = Strings.UseLanguage(language);
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language.Code);
                view.ApplyLanguage();
                view.UpdateDiskMetrics(new DiskTelemetrySnapshot
                {
                    Status = DiskMetricsStatus.Ready,
                    Combined = new DiskMetrics { ActivePercent = 37.5 }
                });
                Assert.Equal(Strings.T("DiskLedLabel"), column.Header?.ToString());
                Assert.Equal($"{37.5:F1}%", headerContent.Total);
                Assert.Equal(UsageHeat.ColorFor(37.5, DiskFallback), ((SolidColorBrush)headerContent.TotalBrush).Color);

                foreach (var size in FontSizes)
                {
                    view.RowFontSize = size;
                    var scaled = size / 13.0 * 88;
                    foreach (var width in Widths)
                    {
                        column.SortDirection = System.ComponentModel.ListSortDirection.Descending;
                        Layout(view, width);
                        var label = $"{language.Code} width={width} size={size}";
                        Assert.True(column.ActualWidth + 0.5 >= Math.Max(Math.Round(scaled), 88),
                            $"{label}: Disk column is {column.ActualWidth:F1}, expected at least {Math.Max(Math.Round(scaled), 88):F1}");

                        // The rate text fits inside the cell's 8px left margin.
                        foreach (var sample in RateTexts)
                        {
                            var typeface = new Typeface(view.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                            var measured = new FormattedText(sample, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                                typeface, size, Brushes.Black, 1.0).WidthIncludingTrailingWhitespace;
                            Assert.True(column.ActualWidth - 8 >= measured - 0.5,
                                $"{label}: '{sample}' needs {measured:F1} DIP, column has {column.ActualWidth - 8:F1}");
                        }

                        // The caption, lamp, total and sort arrow stay inside the header.
                        var header = HeaderOf(grid, "DiskBytesPerSecond");
                        header.ApplyTemplate();
                        var headerBounds = Bounds(header, view);
                        var contentBounds = Bounds(headerContent, view);
                        var labelBounds = Bounds(headerContent.LabelElement, view);
                        var ledBounds = Bounds(headerContent.Led, view);
                        var totalBounds = Bounds(headerContent.TotalElement, view);
                        var arrow = Assert.IsType<System.Windows.Shapes.Path>(header.Template.FindName("SortArrow", header));
                        var arrowBounds = Bounds(arrow, view);
                        Assert.True(contentBounds.Left >= headerBounds.Left - 0.5 && contentBounds.Right <= headerBounds.Right + 0.5,
                            $"{label}: header content leaves the column");
                        Assert.True(labelBounds.Right <= ledBounds.Left + 0.5, $"{label}: lamp overlaps '{headerContent.Label}'");
                        Assert.True(ledBounds.Left - labelBounds.Right <= 8, $"{label}: lamp is not next to '{headerContent.Label}'");
                        Assert.True(totalBounds.Top >= labelBounds.Bottom - 0.5, $"{label}: total is not below the caption");
                        Assert.True(ledBounds.Right <= arrowBounds.Left + 0.5, $"{label}: '{headerContent.Label}' and lamp overlap the sort arrow");
                        Assert.True(arrowBounds.Right <= headerBounds.Right + 0.5, $"{label}: sort arrow is clipped");
                    }
                }
            }
        }
        finally
        {
            Strings.Current = previousLanguage;
            CultureInfo.CurrentCulture = previousCulture;
        }
    });

    [Fact]
    public Task DiskColumnCarriesSystemTotalAndStaysInTheMenu() => OnSta(() =>
    {
        var view = CreateView(AppTheme.CyberManager);
        view.ApplyLanguage();
        Layout(view, 560);
        var menu = new ContextMenu();
        view.PopulateColumnVisibilityMenu(menu);
        var labels = menu.Items.OfType<MenuItem>().Select(item => item.Header?.ToString()).ToArray();
        Assert.Equal(new[] { Strings.T("Process"), Strings.T("Pid") }, labels);
        Assert.Null(view.FindName("DiskMetricChip"));

        var header = Assert.IsType<DiskHeaderContent>(view.FindName("DiskHeader"));
        Assert.Equal("—", header.Total);
        view.UpdateDiskMetrics(new DiskTelemetrySnapshot
        {
            Status = DiskMetricsStatus.Ready,
            Combined = new DiskMetrics { ActivePercent = 81 }
        });
        Assert.Equal($"{81:F1}%", header.Total);
        // Critical disk usage shares the CPU/RAM heat ramp and turns red.
        Assert.NotEqual(UsageHeat.ColorFor(10, DiskFallback), ((SolidColorBrush)header.TotalBrush).Color);

        view.SetDiskActivity(new DiskActivityReading(true, true, true));
        Assert.Equal(DiskActivityState.ReadingAndWriting, header.ActivityState);
        view.SetDiskActivity(default);
        Assert.Equal(DiskActivityState.Unavailable, header.ActivityState);
    });

    [Fact]
    public Task DiskLampAndHeaderMenuOpenDiskPerformanceAndSortByRate() => OnSta(() =>
    {
        var view = CreateView(AppTheme.CyberManager);
        view.ApplyLanguage();
        view.ActiveSortColumn = DiskHeaderMenu.ReadSortColumn;
        Layout(view, 560);
        var grid = (DataGrid)view.FindName("CompactGrid");
        var diskColumn = grid.Columns.Single(c => c.SortMemberPath == DiskHeaderMenu.CombinedSortColumn);
        var header = Assert.IsType<DiskHeaderContent>(view.FindName("DiskHeader"));

        var opened = 0;
        view.DiskPerformanceRequested += (_, _) => opened++;
        Assert.Equal(Strings.T("OpenDiskPerformance"), AutomationProperties.GetName(header.LedButton));
        Assert.NotNull(header.LedButton.ToolTip);
        header.LedButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(1, opened);

        var menu = new ContextMenu();
        view.PopulateHeaderMenu(menu, diskColumn);
        var items = menu.Items.OfType<MenuItem>().ToArray();
        Assert.Equal(4, items.Length);
        Assert.Equal(Strings.T("Process"), items[0].Header?.ToString());
        Assert.Equal(Strings.T("Pid"), items[1].Header?.ToString());
        Assert.Equal(Strings.T("SortBy"), items[2].Header?.ToString());
        Assert.Equal(Strings.T("OpenDiskPerformance"), items[3].Header?.ToString());
        Assert.IsType<Separator>(menu.Items[2]);
        var sortMenu = items[2];
        var choices = sortMenu.Items.OfType<MenuItem>().ToArray();
        Assert.Equal(Strings.T("DiskSortCombined"), choices[0].Header?.ToString());
        Assert.Equal(Strings.T("DiskReadSpeed"), choices[1].Header?.ToString());
        Assert.Equal(Strings.T("DiskWriteSpeed"), choices[2].Header?.ToString());
        Assert.False(choices[0].IsChecked);
        Assert.True(choices[1].IsChecked);
        Assert.False(choices[2].IsChecked);

        var requested = new List<string>();
        view.SortColumnRequested += (_, key) => requested.Add(key);
        choices[2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(new[] { DiskHeaderMenu.WriteSortColumn }, requested);

        items[3].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal(2, opened);

        var cpuMenu = new ContextMenu();
        view.PopulateHeaderMenu(cpuMenu, grid.Columns.Single(c => c.SortMemberPath == "CpuPercent"));
        Assert.DoesNotContain(cpuMenu.Items.OfType<MenuItem>(), item => Equals(item.Header, Strings.T("SortBy")));
    });

    [Fact]
    public void DiskHeaderMenuKeysExistInEveryShippedLanguage()
    {
        foreach (var language in Languages.All)
        {
            foreach (var key in new[] { "SortBy", "DiskSortCombined", "DiskReadSpeed", "DiskWriteSpeed", "OpenDiskPerformance" })
            {
                var text = Strings.Get(key, language);
                Assert.False(string.IsNullOrWhiteSpace(text), $"{language.Code}: {key} is missing");
            }
        }
    }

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
