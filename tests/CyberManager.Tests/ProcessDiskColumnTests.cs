using System.Globalization;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Both process grids expose the per-process Disk column with the combined throughput and the
/// localized read/write breakdown tooltip. Full mode keeps the column in its own visibility menu
/// and sorting works in either mode without a compact-only fallback.
/// </summary>
public class ProcessDiskColumnTests
{
    [Fact]
    public void FullGridShowsDiskColumnWithBreakdownTooltip()
    {
        var xaml = ReadUiFile(Path.Combine("src", "CyberManager.UI", "MainWindow.xaml"));
        var column = ExtractBlock(xaml, "<DataGridTextColumn x:Name=\"DiskColumn\"", "</DataGridTextColumn>");
        Assert.Contains("<controls:DiskSortHeaderContent Label=\"DISK\"/>", column);
        Assert.Contains("Binding=\"{Binding DiskFormatted}\"", column);
        Assert.Contains("SortMemberPath=\"DiskBytesPerSecond\"", column);
        Assert.Contains("<Setter Property=\"ToolTip\" Value=\"{Binding DiskRatesDetails}\"/>", column);
        Assert.Contains("BasedOn=\"{StaticResource MainGridValueTextStyle}\"", column);
        var width = System.Text.RegularExpressions.Regex.Match(column, "Width=\"(\\d+)\"");
        var fits = width.Success && int.TryParse(width.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pixels) && pixels >= 88;
        Assert.True(fits, "the full Disk column must fit a rate value and its header");
    }

    [Fact]
    public void MainWindowSortsDiskColumnInBothModes()
    {
        var source = ReadUiFile(Path.Combine("src", "CyberManager.UI", "MainWindow.xaml.cs"));
        Assert.Contains("[\"DiskBytesPerSecond\"] = \"DiskLedLabel\"", source);
        Assert.Contains("or \"DiskBytesPerSecond\"", source);
        Assert.DoesNotContain("compactOnlyDiskFallback", source);
        Assert.Contains("CompactView.DiskPerformanceRequested += (_, _) => OpenDiskPerformance()", source);
        Assert.Contains("CompactView.SortColumnRequested += (_, sortColumn) => ApplyDiskSortColumn(sortColumn)", source);
        Assert.Contains("CompactView.ColumnVisibilityChanged += (_, _) => SaveCompactHiddenColumns()", source);
        Assert.Contains("CompactView.ApplyHiddenColumns(App.Settings.HiddenCompactColumns)", source);
        Assert.Contains("DiskHeaderMenu.Populate(", source);
        Assert.Contains("DiskHeaderMenu.ColumnShowsSort(", source);
        Assert.Contains("DiskSortHeaderContent", source);
        Assert.Contains("UpdateDiskSortPresentation(", source);
    }

    [Fact]
    public void DiskHeaderMenuAndColumnListAreReachableFromKeyboardAndMoreMenu()
    {
        var source = ReadUiFile(Path.Combine("src", "CyberManager.UI", "MainWindow.xaml.cs"));
        var keyboard = ReadUiFile(Path.Combine("src", "CyberManager.UI", "MainWindow.KeyboardShortcuts.cs"));
        var xaml = ReadUiFile(Path.Combine("src", "CyberManager.UI", "MainWindow.xaml"));
        Assert.Contains("OpenDiskHeaderMenuFromKeyboard", source);
        Assert.Contains("OpenHeaderMenuFromKeyboard", source);
        Assert.Contains("TryOpenFocusedHeaderMenu", keyboard);
        Assert.Contains("modifiers == ModifierKeys.Alt && key == Key.H", keyboard);
        Assert.Contains("HeaderContextMenu.Open(", source);
        Assert.Contains("PopulateMoreColumnsMenu", source);
        Assert.Contains("MoreColumnsItem", xaml);
        var compact = ReadUiFile(Path.Combine("src", "CyberManager.UI", "Controls", "CompactProcessView.xaml.cs"));
        var headerMenu = ReadUiFile(Path.Combine("src", "CyberManager.UI", "Controls", "HeaderContextMenu.cs"));
        Assert.Contains("OpenHeaderMenuFromKeyboard", compact);
        Assert.Contains("HeaderContextMenu.IsMenuGesture", compact);
        Assert.Contains("HeaderContextMenu.TryNavigate", compact);
        Assert.Contains("HeaderContextMenu.TryNavigate", source);
        Assert.Contains("HeaderContextMenu.TryNavigateFocusedHeader(grid, e,", keyboard);
        Assert.Contains("TryNavigate", headerMenu);
        Assert.Contains("MoveFocus", headerMenu);
    }

    [Fact]
    public void DiskHeaderMenuKeepsDirectionalSortKeysAndHeaderArrow()
    {
        var column = new System.Windows.Controls.DataGridTextColumn { SortMemberPath = "DiskBytesPerSecond" };
        Assert.True(DiskHeaderMenu.ColumnShowsSort(column, DiskHeaderMenu.CombinedSortColumn));
        Assert.True(DiskHeaderMenu.ColumnShowsSort(column, DiskHeaderMenu.ReadSortColumn));
        Assert.True(DiskHeaderMenu.ColumnShowsSort(column, DiskHeaderMenu.WriteSortColumn));
        var cpu = new System.Windows.Controls.DataGridTextColumn { SortMemberPath = "CpuPercent" };
        Assert.False(DiskHeaderMenu.ColumnShowsSort(cpu, DiskHeaderMenu.ReadSortColumn));
        Assert.Equal("DiskBytesPerSecond", DiskHeaderMenu.DisplaySortColumn(DiskHeaderMenu.ReadSortColumn));
        Assert.Equal("DiskBytesPerSecond", DiskHeaderMenu.DisplaySortColumn(DiskHeaderMenu.WriteSortColumn));
        Assert.True(DiskHeaderMenu.IsDiskSortColumn(DiskHeaderMenu.ReadSortColumn));
        Assert.False(DiskHeaderMenu.IsDiskSortColumn("CpuPercent"));
    }

    [Fact]
    public void CompactGridShowsDiskHeaderAndBreakdownTooltip()
    {
        var xaml = ReadUiFile(Path.Combine("src", "CyberManager.UI", "Controls", "CompactProcessView.xaml"));
        var column = ExtractBlock(xaml, "Binding=\"{Binding DiskFormatted}\"", "</DataGridTextColumn>");
        Assert.Contains("SortMemberPath=\"DiskBytesPerSecond\"", column);
        Assert.Contains("<controls:DiskHeaderContent x:Name=\"DiskHeader\" Label=\"DISK\"/>", column);
        Assert.Contains("<Setter Property=\"ToolTip\" Value=\"{Binding DiskRatesDetails}\"/>", column);
    }

    [Fact]
    public void DiskHeaderLampSitsRightOfTheCaptionInBothHeaderControls()
    {
        var header = ReadUiFile(Path.Combine("src", "CyberManager.UI", "Controls", "MetricHeaderContent.cs"));
        Assert.True(header.IndexOf("LabelRow.Children.Add(_label)", StringComparison.Ordinal) <
                    header.IndexOf("LabelRow.Children.Add(_ledButton)", StringComparison.Ordinal),
            "the disk lamp must follow the DISK caption");
        var card = ReadUiFile(Path.Combine("src", "CyberManager.UI", "Controls", "DiskMetricDisplay.xaml"));
        Assert.True(card.IndexOf("x:Name=\"FullLabel\"", StringComparison.Ordinal) <
                    card.IndexOf("x:Name=\"FullActivityLed\"", StringComparison.Ordinal),
            "the full card lamp must follow the DISK caption");
    }

    private static string ReadUiFile(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            var candidate = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(candidate)) return File.ReadAllText(candidate);
            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Could not locate {relativePath} from the test output folder.");
    }

    private static string ExtractBlock(string text, string start, string end)
    {
        var index = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(index >= 0, $"block starting with {start} not found");
        var close = text.IndexOf(end, index + start.Length, StringComparison.Ordinal);
        Assert.True(close >= 0, $"block starting with {start} has no {end}");
        return text[index..(close + end.Length)];
    }
}
