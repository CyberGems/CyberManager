using System.Windows;
using System.Windows.Media;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

public class SubmenuThemeTests
{
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public void SubmenuSurfaceIsOpaqueInEveryTheme(AppTheme theme)
    {
        var resources = new ResourceDictionary();
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
        var surface = Assert.IsType<SolidColorBrush>(resources["MenuSubmenuBgBrush"]);
        Assert.Equal(byte.MaxValue, surface.Color.A);
    }

}
