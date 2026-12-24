using System.Runtime.InteropServices;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class TrayMenuPlacementAnchorTests
{
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern int GetDpiForWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    [Fact]
    public Task AnchorIsCreatedAtThePrimaryMonitorOriginWithItsDpiScale() => OnSta(() =>
    {
        using var anchor = TrayMenuPlacementAnchor.CreateForDevicePoint(10, 10);
        Assert.NotNull(anchor);
        Assert.NotEqual(IntPtr.Zero, anchor!.Handle);
        Assert.NotNull(anchor.Target);

        // The primary monitor always starts at (0,0) in screen coordinates, so a point near it
        // identifies that origin whatever the monitor layout of the machine running the tests.
        var origin = MonitorPlacement.GetMonitorOriginForDevicePoint(10, 10);
        Assert.NotNull(origin);
        Assert.Equal((0, 0), origin!.Value);

        Assert.True(GetWindowRect(anchor.Handle, out var rect));
        Assert.Equal(0, rect.Left);
        Assert.Equal(0, rect.Top);
        Assert.Equal(1, rect.Right - rect.Left);
        Assert.Equal(1, rect.Bottom - rect.Top);

        var dpi = GetDpiForWindow(anchor.Handle);
        Assert.True(dpi > 0);
        Assert.Equal(dpi / 96.0, anchor.DpiScale, 3);
    });

    [Fact]
    public Task ToAnchorUnitsConvertsPhysicalPixelsIntoTheAnchorsScale() => OnSta(() =>
    {
        using var anchor = TrayMenuPlacementAnchor.CreateForDevicePoint(10, 10);
        Assert.NotNull(anchor);

        var anchorUnits = anchor!.ToAnchorUnits(1200);

        Assert.True(anchorUnits > 0);
        Assert.Equal(1200, anchorUnits * anchor.DpiScale, 6);
    });

    [Fact]
    public Task DisposeReleasesTheHiddenAnchorWindow() => OnSta(() =>
    {
        var anchor = TrayMenuPlacementAnchor.CreateForDevicePoint(10, 10);
        Assert.NotNull(anchor);
        var handle = anchor!.Handle;
        Assert.NotEqual(IntPtr.Zero, handle);

        anchor.Dispose();

        Assert.Equal(IntPtr.Zero, anchor.Handle);
        Assert.False(IsWindow(handle));
    });

    [Fact]
    public void TrayMenuAnchorsItsPopupToTheCursorMonitor()
    {
        // WPF builds a popup window on the monitor of its placement target. Without a target the
        // tray menu was built at (0,0), the primary monitor, so on a mixed-DPI desktop the root
        // menu kept the primary monitor's scale and looked smaller than its submenus. These
        // lines keep the anchor, the placement target and the absolute placement together.
        var source = File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", "Services", "TrayIconService.cs"));

        Assert.Contains("TrayMenuPlacementAnchor.CreateForDevicePoint", source);
        Assert.Contains("_contextMenu.PlacementTarget = _menuPlacementAnchor.Target", source);
        Assert.Contains("PlacementMode.AbsolutePoint", source);
        Assert.Contains("anchor.ToAnchorUnits(cursor.X)", source);
        Assert.Contains("anchor.ToAnchorUnits(cursor.Y)", source);
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception exception) { completion.SetException(exception); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
