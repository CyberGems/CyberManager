using System.Reflection;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

public class TrayIconClickTests
{
    private const int WmTrayIcon = 0x0400 + 101;
    private const int WmLeftButtonUp = 0x0202;
    private const int WmLeftButtonDoubleClick = 0x0203;

    [Fact]
    public void SingleButtonUpTogglesVisibility()
    {
        var visible = false;
        using var tray = CreateTray(() => visible = !visible, () => visible = true);

        Dispatch(tray, WmLeftButtonUp);
        Assert.True(visible);
        Dispatch(tray, WmLeftButtonUp);
        Assert.False(visible);
    }

    [Theory]
    [InlineData(new[] { WmLeftButtonUp, WmLeftButtonDoubleClick, WmLeftButtonUp })]
    [InlineData(new[] { WmLeftButtonDoubleClick, WmLeftButtonUp, WmLeftButtonUp })]
    public void DoubleClickEndsVisibleAndSwallowsTrailingButtonUps(int[] sequence)
    {
        foreach (var initiallyVisible in new[] { false, true })
        {
            var visible = initiallyVisible;
            using var tray = CreateTray(() => visible = !visible, () => visible = true);

            foreach (var eventCode in sequence)
                Dispatch(tray, eventCode);

            // The first up may toggle before the shell delivers the double click, but the
            // explicit show and the suppressed trailing ups must always leave the window shown.
            Assert.True(visible, $"initiallyVisible={initiallyVisible}, sequence={string.Join(",", sequence)}");
        }
    }

    private static TrayIconService CreateTray(Action toggleShow, Action show)
    {
        var tray = new TrayIconService();
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        typeof(TrayIconService).GetField("_onToggleShow", flags)!.SetValue(tray, toggleShow);
        typeof(TrayIconService).GetField("_onShow", flags)!.SetValue(tray, show);
        return tray;
    }

    private static void Dispatch(TrayIconService tray, int eventCode)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var hook = typeof(TrayIconService).GetMethod("HwndHook", flags)!;
        object?[] args = [IntPtr.Zero, WmTrayIcon, IntPtr.Zero, (IntPtr)eventCode, false];
        hook.Invoke(tray, args);
        Assert.True((bool)args[4]!);
    }
}
