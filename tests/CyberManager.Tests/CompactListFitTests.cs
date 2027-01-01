using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CyberManager.Common.Models;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class CompactListFitTests
{
    [Fact]
    public Task BurstsAreCoalescedAndHiddenCompactListsDoNoFitWork() => OnSta(() =>
    {
        var view = new CompactProcessView(new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
        });
        var source = new ObservableCollection<ProcessInfo>(Enumerable.Range(1, 100).Select(pid => new ProcessInfo { Pid = pid, Name = "CyberGems" }));
        view.ItemsSource = source;
        var window = new Window { Content = view, Width = 640, Height = 500, Left = -10000, Top = -10000,
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual };
        try
        {
            window.Show(); window.UpdateLayout(); Drain();
            var before = view.ListFitUpdateCount;
            for (var index = 0; index < 100; index++) source[index] = new ProcessInfo { Pid = index + 1, Name = "CyberGems" };
            Drain(); window.UpdateLayout(); Drain();
            Assert.InRange(view.ListFitUpdateCount - before, 1, 2);
            view.Visibility = Visibility.Collapsed;
            Drain(); before = view.ListFitUpdateCount;
            for (var index = 0; index < 50; index++) source.Add(new ProcessInfo { Pid = 101 + index, Name = "CyberGems" });
            Drain();
            Assert.Equal(before, view.ListFitUpdateCount);
            view.Visibility = Visibility.Visible;
            window.UpdateLayout(); Drain();
            Assert.True(view.ListFitUpdateCount > before);
            Assert.Equal(150, view.ProcessGrid.Items.Count);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task FewRowsCenterTheListAndManyRowsStretchIt() => OnSta(() =>
    {
        var view = new CompactProcessView(new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
        });
        var source = new ObservableCollection<ProcessInfo>(Enumerable.Range(1, 3).Select(pid => new ProcessInfo { Pid = pid, Name = "CyberGems" }));
        view.ItemsSource = source;
        var window = new Window { Content = view, Width = 640, Height = 400, Left = -10000, Top = -10000,
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual };
        try
        {
            window.Show(); window.UpdateLayout(); Drain();
            var grid = view.ProcessGrid;

            // The fit only works with a real header height: the two-row header is 36 DIP, so three
            // 26px rows shrink the list to its content and center it instead of hugging the top.
            Assert.Equal(36, grid.ColumnHeaderHeight);
            Assert.Equal(36 + 3 * 26 + 2, grid.ActualHeight, 1);
            Assert.Equal(VerticalAlignment.Center, grid.VerticalAlignment);
            var list = grid.TransformToAncestor(view).TransformBounds(new Rect(grid.RenderSize));
            // The list row hosts the grid, the empty state and the loader.
            var host = (FrameworkElement)grid.Parent;
            var hostBounds = host.TransformToAncestor(view).TransformBounds(new Rect(host.RenderSize));
            var above = list.Top - hostBounds.Top;
            var below = hostBounds.Bottom - list.Bottom;
            Assert.Equal(above, below, 1.5);

            // More rows than fit: the list stretches and scrolls again.
            for (var index = 0; index < 100; index++) source.Add(new ProcessInfo { Pid = 10 + index, Name = "CyberGems" });
            window.UpdateLayout(); Drain();
            Assert.Equal(VerticalAlignment.Stretch, grid.VerticalAlignment);
            Assert.True(double.IsNaN(grid.Height));
            Assert.True(grid.ActualHeight < 36 + 103 * 26 + 2, "the list did not start scrolling");
        }
        finally { window.Close(); }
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
