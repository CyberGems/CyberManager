using System.Windows;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class GraphHoverTooltipTests
{
    [Fact]
    public Task HoverTooltipWaitsForDwellAndClearsOutsideThePlot() => OnSta(() =>
    {
        var graph = new LargeHistoryGraphControl { MaxSamples = 4 };
        var window = new Window
        {
            Content = graph, Width = 420, Height = 240, Left = -10000, Top = -10000,
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual
        };
        try
        {
            window.Show();
            window.UpdateLayout();
            graph.UpdateHistory(new float[] { 10, 20, 30, 40 }, null, new object(), TimeSpan.FromSeconds(1));
            window.UpdateLayout();

            Assert.Equal(MetricToolTipContent.ShowDelayMs, graph.HoverTooltipDelay.TotalMilliseconds, 3);
            var plot = new Rect(50, 8, graph.ActualWidth - 50, graph.ActualHeight - 24);

            // A quick pass enters and leaves before the delay expires: never visible.
            graph.HandleHoverMove(new Point(plot.Left + 20, plot.Top + 20));
            Assert.False(graph.IsHoverTooltipVisible);
            Assert.True(graph.IsHoverTooltipPending);
            graph.HandleHoverMove(new Point(plot.Left + 20, plot.Top - 4));
            Assert.False(graph.IsHoverTooltipVisible);
            Assert.False(graph.IsHoverTooltipPending);
            graph.FinishHoverDelay();
            Assert.False(graph.IsHoverTooltipVisible);

            // Staying inside the plot shows the tooltip after the delay.
            graph.HandleHoverMove(new Point(plot.Left + 60, plot.Top + 40));
            graph.FinishHoverDelay();
            Assert.True(graph.IsHoverTooltipVisible);

            // Moving onto the axis labels or title margin leaves the activation zone immediately.
            graph.HandleHoverMove(new Point(plot.Left + 60, graph.ActualHeight - 4));
            Assert.False(graph.IsHoverTooltipVisible);
            graph.HandleHoverMove(new Point(plot.Left + 60, 3));
            Assert.False(graph.IsHoverTooltipVisible);

            // Re-entering starts the delay again; mouse leave clears without waiting.
            graph.HandleHoverMove(new Point(plot.Left + 60, plot.Top + 40));
            graph.FinishHoverDelay();
            Assert.True(graph.IsHoverTooltipVisible);
            graph.ClearHover();
            Assert.False(graph.IsHoverTooltipVisible);
        }
        finally { window.Close(); }
    });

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
