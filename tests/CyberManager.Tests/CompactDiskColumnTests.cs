using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The compact Disk column: per-process throughput from the NT snapshot, localised header,
/// enough width for the rate text and its heading at every zoom level, and hideable from the
/// column menu because, unlike CPU and RAM, it carries no system total.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class CompactDiskColumnTests
{
    private static readonly double[] Widths = [500, 560, 700];
    private static readonly double[] FontSizes = [11, 13, 17];
    private static readonly string[] RateTexts = ["12.4 MB/s", "999.9 MB/s"];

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
            Assert.Equal("DiskFormatted", (column.Binding as System.Windows.Data.Binding)?.Path.Path);

            foreach (var language in Languages.All)
            {
                using var languageScope = Strings.UseLanguage(language);
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language.Code);
                view.ApplyLanguage();
                Assert.Equal(Strings.T("DiskLedLabel"), column.Header?.ToString());

                foreach (var size in FontSizes)
                {
                    view.RowFontSize = size;
                    var scaled = size / 13.0 * 80;
                    foreach (var width in Widths)
                    {
                        Layout(view, width);
                        var label = $"{language.Code} width={width} size={size}";
                        Assert.True(column.ActualWidth + 0.5 >= Math.Max(Math.Round(scaled), 72),
                            $"{label}: Disk column is {column.ActualWidth:F1}, expected at least {Math.Max(Math.Round(scaled), 72):F1}");

                        // The rate text fits inside the cell's 8px left margin.
                        foreach (var sample in RateTexts)
                        {
                            var typeface = new Typeface(view.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                            var measured = new FormattedText(sample, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                                typeface, size, Brushes.Black, 1.0).WidthIncludingTrailingWhitespace;
                            Assert.True(column.ActualWidth - 8 >= measured - 0.5,
                                $"{label}: '{sample}' needs {measured:F1} DIP, column has {column.ActualWidth - 8:F1}");
                        }

                        // The localised heading and the sort arrow stay inside the header.
                        var header = HeaderOf(grid, "DiskBytesPerSecond");
                        column.SortDirection = System.ComponentModel.ListSortDirection.Descending;
                        Layout(view, width);
                        header = HeaderOf(grid, "DiskBytesPerSecond");
                        var headerText = new FormattedText(Strings.T("DiskLedLabel"), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                            new Typeface(view.FontFamily, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 11.5, Brushes.Black, 1.0)
                            .WidthIncludingTrailingWhitespace;
                        var arrow = Assert.IsType<System.Windows.Shapes.Path>(header.Template.FindName("SortArrow", header));
                        Assert.True(Bounds(arrow, view).Right <= Bounds(header, view).Right + 0.5,
                            $"{label}: sort arrow is clipped");
                        Assert.True(Bounds(header, view).Left + 8 + headerText <= Bounds(arrow, view).Left + 0.5,
                            $"{label}: heading '{Strings.T("DiskLedLabel")}' overlaps the sort arrow");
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
    public Task DiskColumnIsHideableAndNotATotalColumn() => OnSta(() =>
    {
        var view = CreateView(AppTheme.CyberManager);
        view.ApplyLanguage();
        Layout(view, 560);
        var menu = new ContextMenu();
        view.PopulateColumnVisibilityMenu(menu);
        var diskItem = Assert.Single(menu.Items.OfType<MenuItem>(), item => item.Header?.ToString() == Strings.T("DiskLedLabel"));
        Assert.True(diskItem.IsEnabled, "the Disk column must be hideable");
        var header = HeaderOf((DataGrid)view.FindName("CompactGrid"), "DiskBytesPerSecond");
        Assert.Null(header.ToolTip);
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
