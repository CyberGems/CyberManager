using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Static theme-token checks for the 2026-12-28 audit: tokens referenced from XAML or
/// code must be seeded for every face, and hard-coded colours must not bypass the
/// palette in theme-aware surfaces.
/// </summary>
public class ThemeTokenAuditTests
{
    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static string ReadUiFile(string relativePath) =>
        File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", relativePath));

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public void EveryFaceSeedsRamSecondaryBrush(AppTheme theme)
    {
        var resources = new ResourceDictionary();
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);

        var brush = Assert.IsType<SolidColorBrush>(resources["RamSecondaryBrush"]);
        var expected = (Color)ColorConverter.ConvertFromString(ThemeManager.Get(theme).RamSecondary)!;
        Assert.Equal(expected, brush.Color);
    }

    [Fact]
    public void SparklineHosts_UseTheThemeGraphGridBrush()
    {
        foreach (var (file, count) in new[]
        {
            ("MainWindow.xaml", 2),
            (Path.Combine("Dialogs", "FloatingMetricsWindow.xaml"), 2),
            (Path.Combine("Controls", "DiskMetricDisplay.xaml"), 1),
        })
        {
            var matches = Regex.Matches(ReadUiFile(file), @"<(?:controls|local):SparklineControl\b[^>]*>");
            Assert.Equal(count, matches.Count);
            Assert.All(matches.Cast<Match>(), tag =>
                Assert.Contains("GridLinesBrush=\"{DynamicResource GraphGridBrush}\"", tag.Value));
        }
    }

    [Fact]
    public void NoUiXamlHardcodesTheWindowsCloseHoverRed()
    {
        var uiRoot = Path.Combine(RepoRoot, "src", "CyberManager.UI");
        foreach (var file in Directory.EnumerateFiles(uiRoot, "*.xaml", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            {
                continue;
            }

            Assert.DoesNotContain("#E81123", File.ReadAllText(file), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void SelectedFilterChipAndHeatRamps_ReadThemeResources()
    {
        var main = ReadUiFile("MainWindow.xaml");
        Assert.DoesNotContain("#2210B981", main, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Property=\"Background\" Value=\"{DynamicResource SuccessSoftBrush}\"", main);

        var converters = ReadUiFile(Path.Combine("Services", "Converters.cs"));
        Assert.Contains("\"DangerBrush\"", converters);
        Assert.DoesNotContain("private static readonly Color TopColor", converters);
        Assert.DoesNotContain("private static readonly Color HotColor", converters);
    }

    [Fact]
    public void HistoryGraphPercentTooltip_UsesLocalizedSeriesLabels()
    {
        var source = ReadUiFile(Path.Combine("Controls", "LargeHistoryGraphControl.cs"));
        Assert.Contains("Strings.T(\"TotalMemory\")", source);
        Assert.Contains("Strings.T(\"KernelLabel\")", source);
        Assert.DoesNotContain("Total: {val", source);
        Assert.DoesNotContain("Kernel: {secV", source);
    }
}
