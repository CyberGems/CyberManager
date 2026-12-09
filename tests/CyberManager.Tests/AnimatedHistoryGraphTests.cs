using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

public class AnimatedHistoryGraphTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AnimationMovesRetainedDrawingWithoutRebuildingGeometry(bool large) => OnDispatcher(async () =>
    {
        using var fixture = new GraphFixture(large);
        var probe = fixture.Probe;
        // A wide interval keeps the animation observably running even when a loaded machine
        // delays the test thread; fixed sleeps raced the 500 ms default.
        probe.Interval = TimeSpan.FromSeconds(2);
        probe.Update(new float[] { 10, 20, 30, 40 }, new object());
        await FlushRender();
        Assert.False(probe.Graph.IsAnimating);
        probe.Update(new float[] { 20, 30, 40, 50 }, new object());
        await FlushRender();
        Assert.Equal(10f, probe.Outgoing);
        var initialOffset = probe.Offset;
        // The slide only starts while the system animates: a runner with ClientAreaAnimation
        // off takes the FinishAnimation path and the offset stays home, so this fact is
        // asserted where it can hold, like the progress checks below.
        if (SystemParameters.ClientAreaAnimation)
        {
            Assert.True(initialOffset > 0.02, "a consecutive sample starts the history off its home position");
        }
        var renderCount = probe.RenderCount;
        var geometryCount = probe.GeometryCount;
        var initialPixels = Pixels(probe.Graph);

        if (SystemParameters.ClientAreaAnimation)
        {
            // Wait for the observable fact, not for a wall-clock guess: the offset must be
            // moving toward zero while the graph is still animating.
            await WaitUntil(() => probe.Graph.IsAnimating && probe.Offset < initialOffset - 0.01);
            Assert.False(initialPixels.SequenceEqual(Pixels(probe.Graph)));
        }
        Assert.Equal(renderCount, probe.RenderCount);
        Assert.Equal(geometryCount, probe.GeometryCount);
        Assert.Equal(new float[] { 20, 30, 40, 50 }, probe.Values);

        await WaitUntil(() => !probe.Graph.IsAnimating);
        Assert.Equal(0, probe.Offset);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DuplicateSnapshotDoesNotRestartAnimationOrReplaceHistory(bool large) => OnDispatcher(async () =>
    {
        using var fixture = new GraphFixture(large);
        var probe = fixture.Probe;
        probe.Update(new float[] { 10, 20, 30, 40 }, new object());
        await FlushRender();
        var sample = new object();
        var values = new float[] { 20, 30, 40, 50 };
        probe.Update(values, sample);
        await FlushRender();
        if (SystemParameters.ClientAreaAnimation)
        {
            // Wait for the slide to be observably under way instead of sleeping a fixed
            // 120 ms: the duplicate sample below must arrive while the animation is mid-flight.
            var slideStart = probe.Offset;
            await WaitUntil(() => probe.Graph.IsAnimating && probe.Offset < slideStart - 0.01);
        }
        var offset = probe.Offset;
        var builds = probe.GeometryCount;

        probe.Update(new float[] { 20, 30, 40, 50 }, sample);
        await FlushRender();

        Assert.Same(values, probe.Values);
        Assert.True(probe.Offset <= offset);
        Assert.Equal(builds, probe.GeometryCount);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task HiddenMinimizedAndDisabledGraphsStopAnimation(bool large) => OnDispatcher(async () =>
    {
        using var fixture = new GraphFixture(large);
        var probe = fixture.Probe;
        probe.Update(new float[] { 10, 20, 30, 40 }, new object());
        await FlushRender();
        probe.Update(new float[] { 20, 30, 40, 50 }, new object());
        await FlushRender();
        probe.Graph.Visibility = Visibility.Collapsed;
        Assert.False(probe.Graph.IsAnimating);
        Assert.Equal(0, probe.Offset);

        probe.Graph.Visibility = Visibility.Visible;
        await FlushRender();
        probe.Update(new float[] { 30, 40, 50, 60 }, new object());
        await FlushRender();
        fixture.Window.WindowState = WindowState.Minimized;
        Assert.False(probe.Graph.IsAnimating);
        Assert.Equal(0, probe.Offset);

        fixture.Window.WindowState = WindowState.Normal;
        await FlushRender();
        probe.Update(new float[] { 40, 50, 60, 70 }, new object());
        probe.Graph.IsAnimationEnabled = false;
        Assert.False(probe.Graph.IsAnimating);
        Assert.Equal(0, probe.Offset);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task GrowingAndDiscontinuousHistoryDoesNotInventSamples(bool large) => OnDispatcher(async () =>
    {
        using var fixture = new GraphFixture(large);
        var probe = fixture.Probe;
        probe.Update(new float[] { 10, 20 }, new object());
        await FlushRender();
        probe.Update(new float[] { 10, 20, 30 }, new object());
        await FlushRender();
        Assert.Null(probe.Outgoing);
        Assert.Equal(3, probe.Values!.Length);

        probe.Update(new float[] { 60, 70, 80, 90 }, new object());
        await FlushRender();
        Assert.Null(probe.Outgoing);
        Assert.False(probe.Graph.IsAnimating);
        Assert.Equal(0, probe.Offset);
        Assert.Equal(new float[] { 60, 70, 80, 90 }, probe.Values);
    });

    private static async Task FlushRender()
    {
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Task.Delay(20);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task EarlySampleRetainsTheOutgoingEdgeUntilItLeavesTheClip(bool large) => OnDispatcher(async () =>
    {
        using var fixture = new GraphFixture(large);
        var probe = fixture.Probe;
        // A wide interval keeps the previous slide running when the next sample arrives, which
        // is the situation under test. A 500 ms interval lost that guarantee on a loaded box.
        probe.Interval = TimeSpan.FromSeconds(2);
        probe.Update(new float[] { 10, 20, 30, 40 }, new object());
        await FlushRender();
        probe.Update(new float[] { 20, 30, 40, 50 }, new object());
        await FlushRender();
        if (SystemParameters.ClientAreaAnimation)
        {
            // One frame of progress, waited for instead of slept, so the slide has started.
            var started = probe.Offset;
            await WaitUntil(() => probe.Graph.IsAnimating && probe.Offset < started);
        }
        probe.Update(new float[] { 30, 40, 50, 60 }, new object());
        await FlushRender();

        Assert.Equal(SystemParameters.ClientAreaAnimation ? new float[] { 10, 20 } : new float[] { 20 }, probe.Prefix);
        Assert.Equal(new float[] { 30, 40, 50, 60 }, probe.Values);
    });

    private static byte[] Pixels(FrameworkElement element)
    {
        var image = new RenderTargetBitmap((int)element.ActualWidth, (int)element.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(element);
        var pixels = new byte[image.PixelWidth * image.PixelHeight * 4];
        image.CopyPixels(pixels, image.PixelWidth * 4, 0);
        return pixels;
    }

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs = 5000)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.ElapsedMilliseconds > timeoutMs)
            {
                throw new TimeoutException($"condition was not met within {timeoutMs} ms");
            }
            await FlushRender();
        }
    }

    private interface IGraphProbe
    {
        AnimatedHistoryGraph Graph { get; }
        double Offset { get; }
        float? Outgoing { get; }
        IReadOnlyList<float> Prefix { get; }
        float[]? Values { get; }
        int RenderCount { get; }
        int GeometryCount { get; }
        TimeSpan Interval { get; set; }
        void Update(float[] values, object sample);
    }

    private sealed class SparklineProbe : SparklineControl, IGraphProbe
    {
        public AnimatedHistoryGraph Graph => this;
        public double Offset => HistoryOffset;
        public float? Outgoing => PrimaryPrefix.Count > 0 ? PrimaryPrefix[^1] : null;
        public IReadOnlyList<float> Prefix => PrimaryPrefix;
        public int RenderCount { get; private set; }
        public int GeometryCount => GeometryBuildCount;
        public TimeSpan Interval { get; set; } = TimeSpan.FromMilliseconds(500);
        public void Update(float[] values, object sample) => UpdateHistory(values, null, sample, Interval);
        protected override void OnRender(DrawingContext context) { RenderCount++; base.OnRender(context); }
    }

    private sealed class LargeGraphProbe : LargeHistoryGraphControl, IGraphProbe
    {
        public AnimatedHistoryGraph Graph => this;
        public double Offset => HistoryOffset;
        public float? Outgoing => PrimaryPrefix.Count > 0 ? PrimaryPrefix[^1] : null;
        public IReadOnlyList<float> Prefix => PrimaryPrefix;
        public float[]? Values => PrimaryValues;
        public int RenderCount { get; private set; }
        public int GeometryCount => GeometryBuildCount;
        public TimeSpan Interval { get; set; } = TimeSpan.FromMilliseconds(500);
        public void Update(float[] values, object sample)
        {
            CurrentValue = values[^1];
            UpdateHistory(values, null, sample, Interval);
        }
        protected override void OnRender(DrawingContext context) { RenderCount++; base.OnRender(context); }
    }

    private sealed class GraphFixture : IDisposable
    {
        internal IGraphProbe Probe { get; }
        internal Window Window { get; }
        internal GraphFixture(bool large)
        {
            Probe = large ? new LargeGraphProbe { MaxSamples = 4 } : new SparklineProbe { MaxSamples = 4 };
            Window = new Window
            {
                Content = Probe.Graph, Width = 420, Height = 240, Left = -10000, Top = -10000,
                ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual
            };
            Window.Show();
            Window.UpdateLayout();
        }
        public void Dispose() => Window.Close();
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
                try { await action(); completion.SetResult(); }
                catch (Exception exception) { completion.SetException(exception); }
                finally { dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }
            }));
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
