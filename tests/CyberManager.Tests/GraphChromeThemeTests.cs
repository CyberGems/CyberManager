using System.Windows;
using System.Windows.Media;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The history graphs paint their chrome (plot panel, border, grid, meter text, hover
/// line and tooltip glass) in code, where a DynamicResource cannot reach, so every
/// face has to seed its own inks through ThemeManager.FillResources. These tests keep
/// the light face from shipping the dark face's near-white inks on a light panel,
/// which is how the graphs looked broken before.
/// </summary>
public class GraphChromeThemeTests
{
    private static readonly string[] ChromeKeys =
    {
        "GraphPlotBackgroundBrush", "GraphPlotBorderBrush", "GraphGridBrush",
        "GraphMeterTitleBrush", "GraphMeterValueBrush", "GraphHoverLineBrush",
        "GraphTooltipBackgroundBrush"
    };

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public void EveryFaceSeedsTheWholeGraphChrome(AppTheme theme)
    {
        var resources = Seed(theme);
        foreach (var key in ChromeKeys)
        {
            Assert.True(resources.Contains(key), $"{theme}: {key} is not seeded");
            Assert.IsType<SolidColorBrush>(resources[key]);
        }
    }

    [Fact]
    public void DarkFacesShareOneChromeAndTheLightFaceDarkensItsInks()
    {
        var cyber = Seed(AppTheme.CyberManager);
        var gray = Seed(AppTheme.Gray);
        foreach (var key in ChromeKeys)
        {
            Assert.Equal(Brush(cyber, key).Color, Brush(gray, key).Color);
        }

        var light = Seed(AppTheme.Light);
        // The meter value is the ink that vanished on the light panel: dark text now.
        Assert.True(Luminance(Brush(light, "GraphMeterValueBrush").Color) < 0.2,
            "light meter value ink must be dark");
        Assert.True(Luminance(Brush(light, "GraphMeterTitleBrush").Color) < 0.2,
            "light meter title ink must be dark");
        // The tooltip glass stays dark on every face because its text stays white.
        Assert.True(Luminance(Brush(light, "GraphTooltipBackgroundBrush").Color) < 0.2,
            "light tooltip glass must stay dark for its white text");
        // The dark faces keep their near-white value ink.
        Assert.True(Luminance(Brush(cyber, "GraphMeterValueBrush").Color) > 0.8,
            "dark meter value ink must stay near-white");
    }

    private static ResourceDictionary Seed(AppTheme theme)
    {
        var resources = new ResourceDictionary();
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
        return resources;
    }

    private static SolidColorBrush Brush(ResourceDictionary resources, string key) =>
        (SolidColorBrush)resources[key];

    private static double Luminance(Color c)
    {
        static double Channel(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }
}