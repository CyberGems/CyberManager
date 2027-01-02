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

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public void EveryFaceSeedsGpuBrushFillAndColor(AppTheme theme)
    {
        var resources = new ResourceDictionary();
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);

        var brush = Assert.IsType<SolidColorBrush>(resources["GpuBrush"]);
        var fill = Assert.IsType<SolidColorBrush>(resources["GpuFillBrush"]);
        var color = Assert.IsType<Color>(resources["GpuColor"]);
        Assert.Equal(brush.Color, color);
        Assert.Equal(brush.Color.R, fill.Color.R);
        Assert.Equal(brush.Color.G, fill.Color.G);
        Assert.Equal(brush.Color.B, fill.Color.B);
        Assert.True(fill.Color.A < 255, "the GPU fill must stay translucent");
        foreach (var other in new[] { "CpuBrush", "RamBrush", "DiskBrush" })
            Assert.NotEqual(((SolidColorBrush)resources[other]).Color, brush.Color);
    }

    [Fact]
    public void SparklineHosts_UseTheThemeGraphGridBrush()
    {
        foreach (var (file, count) in new[]
        {
            ("MainWindow.xaml", 2),
            (Path.Combine("Dialogs", "FloatingMetricsWindow.xaml"), 3),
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

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public void SubTextClearsFourPointFiveToOneOnEverySurface(AppTheme theme)
    {
        var palette = ThemeManager.Get(theme);
        var subText = (byte[])[Convert.ToByte(palette.SubText.Substring(1, 2), 16),
            Convert.ToByte(palette.SubText.Substring(3, 2), 16),
            Convert.ToByte(palette.SubText.Substring(5, 2), 16)];
        foreach (var hex in new[] { palette.Bg, palette.Card, palette.CardSecondary, palette.SelectionBg })
        {
            var surface = (byte[])[Convert.ToByte(hex.Substring(1, 2), 16),
                Convert.ToByte(hex.Substring(3, 2), 16),
                Convert.ToByte(hex.Substring(5, 2), 16)];
            Assert.True(Contrast(subText, surface) >= 4.5,
                $"{theme}: SubText {palette.SubText} on {hex} is {Contrast(subText, surface):F2}:1");
        }
    }

    [Fact]
    public void ColumnHeadersUseTheDedicatedGridHeaderSurface()
    {
        foreach (var theme in new[] { AppTheme.CyberManager, AppTheme.Gray, AppTheme.Light })
        {
            var resources = new ResourceDictionary();
            ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
            var brush = Assert.IsType<SolidColorBrush>(resources["GridHeaderBgBrush"]);
            var expected = (Color)ColorConverter.ConvertFromString(ThemeManager.Get(theme).GridHeaderBg)!;
            Assert.Equal(expected, brush.Color);
        }

        var main = ReadUiFile("MainWindow.xaml");
        Assert.Equal(2, Regex.Count(main, "Property=\"Background\" Value=\"\\{DynamicResource GridHeaderBgBrush\\}\""));
        foreach (var file in new[]
        {
            Path.Combine("Controls", "CompactProcessView.xaml"),
            Path.Combine("Views", "ServicesView.xaml"),
            Path.Combine("Views", "StartupView.xaml"),
            "App.xaml",
        })
        {
            Assert.Contains("GridHeaderBgBrush", ReadUiFile(file));
        }
    }

    [Fact]
    public void DefaultGridHeaderIsDarkerThanTheGeneralHeaderSurface()
    {
        var palette = ThemeManager.Get(AppTheme.CyberManager);
        static int Brightness(string hex) =>
            Convert.ToInt32(hex.Substring(1, 2), 16) +
            Convert.ToInt32(hex.Substring(3, 2), 16) +
            Convert.ToInt32(hex.Substring(5, 2), 16);
        Assert.True(Brightness(palette.GridHeaderBg) < Brightness(palette.HeaderBg),
            "the default column header surface must be darker than the general header surface");
        foreach (var theme in new[] { AppTheme.Gray, AppTheme.Light })
        {
            var unchanged = ThemeManager.Get(theme);
            Assert.Equal(unchanged.HeaderBg, unchanged.GridHeaderBg);
        }
    }

    private static double Contrast(byte[] a, byte[] b)
    {
        static double Luminance(byte[] color)
        {
            static double Channel(byte value)
            {
                var channel = value / 255.0;
                return channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Channel(color[0]) + 0.7152 * Channel(color[1]) + 0.0722 * Channel(color[2]);
        }

        var high = Math.Max(Luminance(a), Luminance(b));
        var low = Math.Min(Luminance(a), Luminance(b));
        return (high + 0.05) / (low + 0.05);
    }
}
