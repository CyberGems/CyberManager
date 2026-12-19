using System.Text.RegularExpressions;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Full-mode metric cards (CPU, RAM and Disk) share the button-style hover of the hardware
/// overview badge: the tile lifts from CardBrush to CardSecondaryBrush and the caption ink
/// brightens to TextBrush, with no accent outline around the card. These guards read the
/// shipped XAML the way the other markup contracts do.
/// </summary>
public class MetricCardHoverTests
{
    [Fact]
    public void FullModeSparklineCards_LiftTheTileAndBrightenTheCaptionWithoutAccentOutline()
    {
        var main = ReadUiFile("MainWindow.xaml");
        var cardStyle = ExtractBlock(main, "<Style x:Key=\"MetricCardStyle\"", "</Style>");
        Assert.Contains("Property=\"IsMouseOver\"", cardStyle);
        Assert.Contains("CardSecondaryBrush", cardStyle);
        Assert.DoesNotContain("AccentBrush", cardStyle);
        Assert.DoesNotContain("BorderBrush", cardStyle);

        var captionStyle = ExtractBlock(main, "<Style x:Key=\"MetricCardCaptionStyle\"", "</Style>");
        Assert.Contains("IsMouseOver", captionStyle);
        Assert.Contains("TextBrush", captionStyle);
        Assert.DoesNotContain("AccentBrush", captionStyle);

        foreach (var (name, caption) in new[] { ("CpuSparklineBorder", "CPU"), ("RamSparklineBorder", "RAM") })
        {
            var tag = TagOf(main, name);
            Assert.Contains("Style=\"{StaticResource MetricCardStyle}\"", tag);
            Assert.DoesNotContain("Background=", tag);
            Assert.Contains($"<TextBlock Text=\"{caption}\" Style=\"{{StaticResource MetricCardCaptionStyle}}\"", main);
        }
    }

    [Fact]
    public void DiskCard_LiftsTheTileAndBrightensTheCaptionOnlyOutsideCompact()
    {
        var xaml = ReadUiFile(Path.Combine("Controls", "DiskMetricDisplay.xaml"));
        var hover = ExtractBlock(xaml, "<MultiDataTrigger>", "</MultiDataTrigger>");
        Assert.Contains("IsMouseOver", hover);
        Assert.Contains("IsCompact", hover);
        Assert.Contains("Value=\"False\"", hover);
        Assert.Contains("CardSecondaryBrush", hover);
        Assert.DoesNotContain("AccentBrush", hover);
        Assert.DoesNotContain("BorderBrush", hover);

        var label = ExtractBlock(xaml, "<TextBlock x:Name=\"FullLabel\"", "</TextBlock>");
        Assert.Contains("IsMouseOver", label);
        Assert.Contains("TextBrush", label);
        Assert.DoesNotContain("AccentBrush", label);

        // The compact chip keeps its own tile and scales from the compact view; the disk button
        // never draws an accent outline on hover.
        Assert.DoesNotContain("AccentBrush", xaml);
    }

    private static string ExtractBlock(string text, string start, string end)
    {
        var index = text.IndexOf(start, StringComparison.Ordinal);
        Assert.True(index >= 0, $"block starting with {start} not found");
        var close = text.IndexOf(end, index + start.Length, StringComparison.Ordinal);
        Assert.True(close >= 0, $"block starting with {start} has no {end}");
        return text[index..(close + end.Length)];
    }

    private static string TagOf(string xaml, string name)
    {
        var tag = Regex.Match(xaml, $"<(?:Border|Button|ToggleButton)\\b[^>]*x:Name=\"{name}\"[^>]*>");
        Assert.True(tag.Success, $"{name} element not found");
        return tag.Value;
    }

    private static string ReadUiFile(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            var candidate = Path.Combine(directory.FullName, "src", "CyberManager.UI", relativePath);
            if (File.Exists(candidate)) return File.ReadAllText(candidate);
            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Could not locate {relativePath} from the test output folder.");
    }
}
