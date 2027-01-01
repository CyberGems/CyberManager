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
        Assert.Equal(-1173, full.Left);
        Assert.Equal(20, full.Top);
        var restoredCompact = WindowModePlacement.Resolve(full, compact.Size, area, new Size(500, 220));
        Assert.True(area.Contains(restoredCompact));
        Assert.Equal(new Rect(-903, 190, 560, 360), restoredCompact);
    }

    [Fact]
    public void TransitionResizesAroundTheWindowCentreWhenThereIsRoom()
    {
        var area = new Rect(0, 0, 1920, 1040);
        var compact = new Rect(400, 200, 560, 360);
        var full = WindowModePlacement.Resolve(compact, new Size(1100, 700), area, new Size(900, 520));
        Assert.Equal(new Rect(130, 30, 1100, 700), full);
        Assert.Equal(compact.Left + compact.Width / 2, full.Left + full.Width / 2, 6);
        Assert.Equal(compact.Top + compact.Height / 2, full.Top + full.Height / 2, 6);
        var back = WindowModePlacement.Resolve(full, compact.Size, area, new Size(500, 220));
        Assert.Equal(compact, back);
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
