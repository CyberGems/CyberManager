using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ProcessListScrollBehaviorTests
{
    [Theory]
    [InlineData(26)]
    [InlineData(30)]
    public Task ChevronMotionKeepsPixelVirtualizationAndSelection(double rowHeight) => OnDispatcher(async () =>
    {
        using var fixture = new ScrollFixture(rowHeight);
        await WaitUntil(() => fixture.Grid.IsArrangeValid && fixture.Viewer.ScrollableHeight > 300.5);
        var offsets = new List<double>();
        var collectionChanges = 0;
        fixture.Viewer.ScrollChanged += (_, args) =>
        {
            if (args.VerticalChange != 0) offsets.Add(args.VerticalOffset);
        };
        ((INotifyCollectionChanged)fixture.Grid.Items).CollectionChanged += (_, _) => collectionChanges++;
        var selected = fixture.Grid.Items[0];
        fixture.Grid.SelectedItem = selected;

        ScrollBar.LineDownCommand.Execute(null, fixture.Bar);
        await WaitUntil(() => fixture.Viewer.VerticalOffset > 0);
        await WaitUntil(() => IsAtRest(fixture));

        Assert.Equal(16, fixture.Viewer.VerticalOffset, 2);
        if (SystemParameters.ClientAreaAnimation)
            Assert.Contains(offsets, offset => offset > 0 && offset < 16);
        Assert.True(offsets.SequenceEqual(offsets.OrderBy(offset => offset)));
        Assert.Same(selected, fixture.Grid.SelectedItem);
        Assert.Equal(0, collectionChanges);
        Assert.Equal(ScrollUnit.Pixel, VirtualizingPanel.GetScrollUnit(fixture.Grid));
        Assert.True(fixture.Viewer.CanContentScroll);
        Assert.InRange(Descendants<DataGridRow>(fixture.Grid).Count(), 1, 50);

        ScrollBar.LineUpCommand.Execute(null, fixture.Bar);
        await WaitUntil(() => fixture.Viewer.VerticalOffset < 16);
        await WaitUntil(() => IsAtRest(fixture));
        Assert.Equal(0, fixture.Viewer.VerticalOffset, 2);
    });

    [Fact]
    public Task RepeatedChevronCommandsAccumulateWithoutBackwardJumps() => OnDispatcher(async () =>
    {
        using var fixture = new ScrollFixture(30);
        await WaitUntil(() => fixture.Grid.IsArrangeValid && fixture.Viewer.ScrollableHeight > 300.5);
        var offsets = new List<double>();
        fixture.Viewer.ScrollChanged += (_, args) =>
        {
            if (args.VerticalChange != 0) offsets.Add(args.VerticalOffset);
        };

        for (var repeat = 0; repeat < 6; repeat++)
        {
            ScrollBar.LineDownCommand.Execute(null, fixture.Bar);
            await Task.Delay(33);
        }
        await WaitUntil(() => fixture.Viewer.VerticalOffset > 0);
        await WaitUntil(() => IsAtRest(fixture));

        Assert.Equal(96, fixture.Viewer.VerticalOffset, 2);
        Assert.True(offsets.SequenceEqual(offsets.OrderBy(offset => offset)));
    });

    [Theory]
    [InlineData(0, true)]
    [InlineData(33, true)]
    [InlineData(0, false)]
    [InlineData(33, false)]
    public Task MouseWheelTakesOverWithTheSameResultAsNativeScrolling(int elapsedMilliseconds, bool smoothChevrons) => OnDispatcher(async () =>
    {
        using var native = new ScrollFixture(30, smooth: false);
        using var smooth = new ScrollFixture(30, smooth: smoothChevrons);
        await WaitUntil(() => native.Grid.IsArrangeValid && smooth.Grid.IsArrangeValid &&
            native.Viewer.ScrollableHeight > 300.5 && smooth.Viewer.ScrollableHeight > 300.5);

        var animates = smoothChevrons && SystemParameters.ClientAreaAnimation;
        // Without animation, WPF queues the line command until layout. Replay that
        // command on the reference too, including when wheel input arrives immediately.
        if (!animates) ScrollBar.LineDownCommand.Execute(null, native.Bar);
        ScrollBar.LineDownCommand.Execute(null, smooth.Bar);
        if (elapsedMilliseconds > 0) await Task.Delay(elapsedMilliseconds);
        var beforeWheel = RaiseWheel(smooth);
        if (animates)
        {
            native.Viewer.ScrollToVerticalOffset(beforeWheel);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }
        RaiseWheel(native);
        // The smooth scroll animates, so a fixed wait can sample mid-flight and compare a
        // partially animated offset with the native one. Wait for both to come to rest.
        await WaitUntil(() =>
        {
            // Both viewers need a baseline on the same pass. Short-circuiting
            // delays the second baseline and can exhaust the deadline under load.
            var nativeAtRest = IsAtRest(native);
            var smoothAtRest = IsAtRest(smooth);
            return nativeAtRest && smoothAtRest;
        });

        Assert.True(native.Viewer.VerticalOffset > 0);
        Assert.Equal(native.Viewer.VerticalOffset, smooth.Viewer.VerticalOffset, 2);
    });

    /// <summary>
    /// True when the viewer stopped moving: two consecutive samples on separate dispatcher
    /// passes report the same offset. Animation and wheel scrolling both settle this way.
    /// </summary>
    private static bool IsAtRest(ScrollFixture fixture)
    {
        var current = fixture.Viewer.VerticalOffset;
        var previous = fixture.LastOffset;
        fixture.LastOffset = current;

        // The first sample only establishes a baseline; NaN comparisons are always false, so
        // this cannot rely on the threshold alone.
        if (double.IsNaN(previous)) return false;

        return !ProcessListScrollBehavior.IsAnimating(fixture.Grid) && fixture.Grid.IsMeasureValid &&
            fixture.Grid.IsArrangeValid && Math.Abs(current - previous) <= 0.01;
    }

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs = 3000)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.ElapsedMilliseconds > timeoutMs)
            {
                throw new TimeoutException($"scroll did not settle within {timeoutMs} ms");
            }

            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Task.Delay(20);
        }
    }

    [Fact]
    public Task ThumbOffsetCommandCancelsChevronMotionAndRemainsPrecise() => OnDispatcher(async () =>
    {
        using var fixture = new ScrollFixture(30);
        using var native = new ScrollFixture(30, smooth: false);
        await WaitUntil(() => fixture.Grid.IsArrangeValid && native.Grid.IsArrangeValid &&
            fixture.Viewer.ScrollableHeight > 300.5 && native.Viewer.ScrollableHeight > 300.5);
        ScrollBar.LineDownCommand.Execute(null, fixture.Bar);
        ScrollBar.ScrollToVerticalOffsetCommand.Execute(300.5, fixture.Bar);
        ScrollBar.ScrollToVerticalOffsetCommand.Execute(300.5, native.Bar);
        // WPF queues native offset commands until layout; elapsed time alone does not
        // guarantee that the command ran when other dispatcher tests load the machine.
        await WaitUntil(() => Math.Round(fixture.Viewer.VerticalOffset, 2) == 300.5 &&
            Math.Round(native.Viewer.VerticalOffset, 2) == 300.5);

        Assert.Equal(300.5, fixture.Viewer.VerticalOffset, 2);
        ScrollBar.LineUpCommand.Execute(null, fixture.Bar);
        ScrollBar.LineUpCommand.Execute(null, native.Bar);
        await WaitUntil(() =>
        {
            var fixtureAtRest = IsAtRest(fixture);
            var nativeAtRest = IsAtRest(native);
            return fixtureAtRest && nativeAtRest && fixture.Viewer.VerticalOffset < 300.5 && native.Viewer.VerticalOffset < 300.5;
        });
        // At 125% DPI, layout rounding makes the panel's offset differ slightly from the
        // thumb's requested offset. Compare the next line step to WPF's native result.
        Assert.Equal(native.Viewer.VerticalOffset, fixture.Viewer.VerticalOffset, 2);
    });

    private static double RaiseWheel(ScrollFixture fixture)
    {
        var preview = new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120)
        {
            RoutedEvent = UIElement.PreviewMouseWheelEvent
        };
        fixture.Grid.RaiseEvent(preview);
        Assert.False(preview.Handled);
        var beforeWheel = Descendants<DataGridRowsPresenter>(fixture.Grid).First().VerticalOffset;
        fixture.Viewer.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120)
        {
            RoutedEvent = UIElement.MouseWheelEvent
        });
        return beforeWheel;
    }

    private sealed class ScrollFixture : IDisposable
    {
        private readonly Window _window;
        internal DataGrid Grid { get; }
        internal ScrollViewer Viewer { get; }
        internal ScrollBar Bar { get; }

        /// <summary>Previous offset sample, used to tell when the viewer stopped moving.</summary>
        internal double LastOffset { get; set; } = double.NaN;

        internal ScrollFixture(double rowHeight, bool smooth = true)
        {
            Grid = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                RowHeight = rowHeight,
                EnableRowVirtualization = true,
                ItemsSource = Enumerable.Range(0, 1000).Select(index => $"Process {index:D4}").ToList()
            };
            Grid.Columns.Add(new DataGridTextColumn { Binding = new System.Windows.Data.Binding(), Width = 300 });
            VirtualizingPanel.SetIsVirtualizing(Grid, true);
            VirtualizingPanel.SetVirtualizationMode(Grid, VirtualizationMode.Recycling);
            VirtualizingPanel.SetScrollUnit(Grid, ScrollUnit.Pixel);
            ScrollViewer.SetCanContentScroll(Grid, true);
            ProcessListScrollBehavior.SetSmoothChevrons(Grid, smooth);
            _window = new Window
            {
                Content = Grid,
                Width = 500,
                Height = 320,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false,
                UseLayoutRounding = true,
                SnapsToDevicePixels = true,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            _window.Show();
            _window.UpdateLayout();
            Viewer = Descendants<ScrollViewer>(Grid).First();
            Bar = Descendants<ScrollBar>(Viewer).First(bar => bar.Orientation == Orientation.Vertical);
        }

        public void Dispose() => _window.Close();
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match) yield return match;
            foreach (var descendant in Descendants<T>(child)) yield return descendant;
        }
    }

    private static Task OnDispatcher(Func<Task> action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async () =>
            {
                try
                {
                    await action();
                    completion.SetResult();
                }
                catch (Exception exception)
                {
                    completion.SetException(exception);
                }
                finally
                {
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            }));
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
