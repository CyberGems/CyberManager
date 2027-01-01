using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ToolTipDismissalTests
{
    [Fact]
    public Task MetricTooltipClosesImmediatelyWhenPointerLeavesItsTarget() => OnSta(() =>
    {
        ToolTipDismissal.InstallGlobalHandler();
        var target = new Border { Width = 180, Height = 80, Background = Brushes.DarkSlateBlue };
        var window = new Window
        {
            Content = target, Width = 320, Height = 220, Left = -10000, Top = -10000,
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual
        };
        try
        {
            window.Show();
            window.UpdateLayout();
            var toolTip = MetricToolTipContent.Create(out var content);
            content.SetContent("CPU", "42.0%", Brushes.Green, "Sample CPU");
            target.ToolTip = toolTip;
            toolTip.PlacementTarget = target;
            toolTip.IsOpen = true;
            Drain();
            Assert.True(toolTip.IsOpen);

            // Leaving the card closes the popup even when the pointer would be over the tooltip.
            Leave(target);
            Drain();
            Assert.False(toolTip.IsOpen);

            // Reopening reattaches; the same leave rule keeps applying on every open.
            toolTip.IsOpen = true;
            Drain();
            Assert.True(toolTip.IsOpen);
            Leave(target);
            Drain();
            Assert.False(toolTip.IsOpen);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task PlainServiceStyleTooltipAlsoClosesOnOwnerLeave() => OnSta(() =>
    {
        ToolTipDismissal.InstallGlobalHandler();
        var target = new Border { Width = 120, Height = 40, Background = Brushes.DarkSlateGray };
        var window = new Window
        {
            Content = target, Width = 260, Height = 160, Left = -10000, Top = -10000,
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual
        };
        try
        {
            window.Show();
            window.UpdateLayout();
            var toolTip = new ToolTip { Content = "Plain hover help" };
            target.ToolTip = toolTip;
            toolTip.PlacementTarget = target;
            toolTip.IsOpen = true;
            Drain();
            Assert.True(toolTip.IsOpen);
            Leave(target);
            Drain();
            Assert.False(toolTip.IsOpen);
        }
        finally { window.Close(); }
    });

    private static void Leave(UIElement target) =>
        target.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
        {
            RoutedEvent = UIElement.MouseLeaveEvent
        });

    private static void Drain()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception exception) { completion.SetException(exception); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
