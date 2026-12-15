using System.Windows;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

public class WindowModePlacementTests
{
    [Fact]
    public void GrowingToFullStaysInsideTheCurrentNegativeCoordinateMonitor()
    {
        var area = new Rect(-1280, 0, 1207, 720);
        var compact = new Rect(-500, 200, 560, 360);
        var full = WindowModePlacement.Resolve(compact, new Size(1100, 700), area, new Size(900, 520));
        Assert.True(area.Contains(full));
        Assert.Equal(new Size(1100, 700), full.Size);
        Assert.True(full.Right <= area.Right);
        var restoredCompact = WindowModePlacement.Resolve(full, compact.Size, area, new Size(500, 220));
        Assert.True(area.Contains(restoredCompact));
        Assert.Equal(full.TopLeft, restoredCompact.TopLeft);
    }

    [Fact]
    public void MovingCompactToAnotherMonitorDoesNotImportItsPreviousModePosition()
    {
        var newArea = new Rect(1920, 0, 1920, 1040);
        var movedCompact = new Rect(3200, 700, 560, 360);
        var full = WindowModePlacement.Resolve(movedCompact, new Size(1100, 700), newArea, new Size(900, 520));
        Assert.True(newArea.Contains(full));
        Assert.Equal(2740, full.Left);
        Assert.Equal(340, full.Top);
    }

    [Fact]
    public void SmallerWorkAreasAndInvalidSavedSizesKeepAReachableWindow()
    {
        var area = new Rect(-800, 0, 800, 450);
        var result = WindowModePlacement.Resolve(new Rect(-600, 100, 560, 360),
            new Size(double.NaN, double.PositiveInfinity), area, new Size(900, 520));
        Assert.Equal(area, result);
    }
}
