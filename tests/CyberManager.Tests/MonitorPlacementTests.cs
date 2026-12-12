using System.Windows;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Monitor placement resolves saved window positions against the real display topology.
/// These tests cover its deterministic contracts: stale points fall back to a monitor's
/// work area, clamping is a fixed point that keeps the window inside that area, and the
/// Win32 lookups return well-formed keys (\\.\DISPLAYn, WxH) or decline when there is no
/// window handle to inspect.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class MonitorPlacementTests
{
    [Fact]
    public void IsPointOnAnyMonitor_RejectsNonFiniteAndFarOffscreenPoints()
    {
        Assert.False(MonitorPlacement.IsPointOnAnyMonitor(null, double.NaN, 100));
        Assert.False(MonitorPlacement.IsPointOnAnyMonitor(null, 100, double.NegativeInfinity));
        Assert.False(MonitorPlacement.IsPointOnAnyMonitor(null, -100000, -100000));
    }

    [Fact]
    public void IsPointOnAnyMonitor_AcceptsThePrimaryWorkAreaCentre()
    {
        OnSta(() =>
        {
            var area = MonitorPlacement.PrimaryWorkArea;
            Assert.True(MonitorPlacement.IsPointOnAnyMonitor(null, area.Left + area.Width / 2, area.Top + area.Height / 2),
                "the centre of the primary work area must sit on a monitor");
        });
    }

    [Fact]
    public void WindowScopedLookups_DeclineWithoutAHandle()
    {
        OnSta(() =>
        {
            var window = NewWindow();
            // Never shown: no HWND, so the window-scoped lookups must decline instead of guessing.
            Assert.Equal(MonitorPlacement.PrimaryWorkArea, MonitorPlacement.GetNearestWorkArea(window));
            Assert.Null(MonitorPlacement.GetMonitorName(window));
            Assert.Null(MonitorPlacement.GetMonitorSize(window));
        });
    }

    [Fact]
    public void PointScopedLookups_ReturnWellFormedKeys()
    {
        OnSta(() =>
        {
            var centre = PrimaryCentre();

            var name = MonitorPlacement.GetMonitorNameForPoint(null, centre.X, centre.Y);
            Assert.NotNull(name);
            Assert.Matches(@"^\\\\\.\\DISPLAY\d+$", name!);

            var size = MonitorPlacement.GetMonitorSizeForPoint(null, centre.X, centre.Y);
            Assert.NotNull(size);
            Assert.Matches(@"^\d+x\d+$", size!);

            var work = MonitorPlacement.GetWorkAreaForPoint(null, centre.X, centre.Y);
            Assert.True(work.Width > 0 && work.Height > 0);
        });
    }

    [Fact]
    public void ClampToNearestMonitor_PullsStalePointsToAFixedPointInsideTheWorkArea()
    {
        OnSta(() =>
        {
            var window = NewWindow();
            var area = MonitorPlacement.GetWorkAreaForPoint(window, 100000, 100000);
            const double margin = 50;

            var (left, top) = MonitorPlacement.ClampToNearestMonitor(window, 100000, 100000, margin);
            Assert.True(double.IsFinite(left) && double.IsFinite(top));
            Assert.InRange(left, area.Left + margin - 0.5, Math.Max(area.Left + margin, area.Right - window.Width - margin) + 0.5);
            Assert.InRange(top, area.Top + margin - 0.5, Math.Max(area.Top + margin, area.Bottom - window.Height - margin) + 0.5);

            // Clamping an already clamped point is a fixed point.
            var (left2, top2) = MonitorPlacement.ClampToNearestMonitor(window, left, top, margin);
            Assert.Equal(left, left2);
            Assert.Equal(top, top2);

            // A non-finite position falls back to the work-area minimum instead of propagating NaN.
            var (nanLeft, nanTop) = MonitorPlacement.ClampToNearestMonitor(window, double.NaN, double.NaN, margin);
            Assert.True(double.IsFinite(nanLeft) && double.IsFinite(nanTop));
        });
    }

    private static Point PrimaryCentre()
    {
        var area = MonitorPlacement.PrimaryWorkArea;
        return new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
    }

    private static Window NewWindow() => new()
    {
        Width = 400,
        Height = 300,
        ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
        Left = -10000,
        Top = -10000
    };

    private static void OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception exception) { completion.SetException(exception); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        completion.Task.WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
    }
}