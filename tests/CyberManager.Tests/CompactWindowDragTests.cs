using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class CompactWindowDragTests
{
    [Fact]
    public Task EmptyChromeStartsDragAndControlsKeepTheirClicks() => OnSta(() =>
    {
        using var fixture = new Fixture();
        var view = fixture.View;
        var root = Assert.IsType<Border>(view.FindName("CompactRoot"));
        var settings = Assert.IsType<Button>(view.FindName("SettingsButton"));
        var drags = 0;
        view.DragRequested += (_, _) => drags++;

        // The 6px frame around the content (the natural top grab strip) reaches only the root
        // border and must still move the window.
        var framePress = MouseEvent(Mouse.PreviewMouseDownEvent);
        root.RaiseEvent(framePress);
        Assert.True(framePress.Handled);
        Assert.Equal(1, drags);

        var barPress = MouseEvent(Mouse.PreviewMouseDownEvent);
        fixture.TitleBar.RaiseEvent(barPress);
        Assert.True(barPress.Handled);
        Assert.Equal(2, drags);

        // Buttons inside the title bar keep their own clicks instead of dragging the window.
        var buttonPress = MouseEvent(Mouse.PreviewMouseDownEvent);
        settings.RaiseEvent(buttonPress);
        Assert.Equal(2, drags);

        // The disk chip lives in the footer next to the status line, not in the title bar: a chip
        // that dragged the window would fight the list above it, so it only opens disk performance.
        var disk = Assert.IsType<DiskMetricDisplay>(view.FindName("DiskMetricChip"));
        var diskButton = Assert.IsType<DraggableWidgetButton>(disk.FindName("ActivityButton"));
        Assert.False(diskButton.IsWindowDragEnabled);
        var footer = Assert.IsType<Grid>(view.FindName("CompactFooter"));
        Assert.Contains(disk, Descendants(footer));
        Assert.DoesNotContain(disk, Descendants(fixture.TitleBar));
    });

    [Fact]
    public Task BrandingPressIsDeferredUntilThePointerMoves() => OnSta(() =>
    {
        using var fixture = new Fixture();
        var view = fixture.View;
        var branding = Assert.IsType<Border>(view.FindName("BrandingPanel"));
        var about = 0;
        view.AboutRequested += (_, _) => about++;

        // Pressing the branding starts a pending gesture instead of opening About or dragging.
        var down = MouseEvent(Mouse.PreviewMouseDownEvent);
        branding.RaiseEvent(down);
        Assert.True(down.Handled);
        Assert.True(view.IsBrandingPressPending);
        Assert.Equal(0, about);

        // Small jitter still counts as a click when the button is released.
        view.BeginBrandingPress(new Point(20, 20));
        Assert.False(view.TryStartBrandingDrag(new Point(22, 22)));
        Assert.True(view.IsBrandingPressPending);
        Assert.True(view.CompleteBrandingPress(new Point(22, 23)));
        Assert.False(view.IsBrandingPressPending);

        // Moving past the threshold turns the gesture into a drag, applies the initial delta so
        // the window stays under the pointer, and never reports a click afterwards.
        var left = fixture.Window.Left;
        var top = fixture.Window.Top;
        view.BeginBrandingPress(new Point(20, 20));
        Assert.True(view.TryStartBrandingDrag(new Point(32, 45)));
        Assert.Equal(left + 12, fixture.Window.Left, 0);
        Assert.Equal(top + 25, fixture.Window.Top, 0);
        Assert.False(view.CompleteBrandingPress(new Point(32, 45)));
        Assert.Equal(0, about);
    });

    [Fact]
    public Task InterruptedBrandingPressDoesNotOpenAboutLater() => OnSta(() =>
    {
        using var fixture = new Fixture();
        var view = fixture.View;
        var about = 0;
        view.AboutRequested += (_, _) => about++;

        view.BeginBrandingPress(new Point(10, 10));
        if (fixture.TitleBar.IsMouseCaptured)
        {
            fixture.TitleBar.ReleaseMouseCapture();
        }
        else
        {
            fixture.TitleBar.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
            {
                RoutedEvent = Mouse.LostMouseCaptureEvent
            });
        }

        Assert.False(view.CompleteBrandingPress(new Point(10, 10)));
        Assert.Equal(0, about);
    });

    private static MouseButtonEventArgs MouseEvent(RoutedEvent routedEvent) =>
        new(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = routedEvent };

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private sealed class Fixture : IDisposable
    {
        internal CompactProcessView View { get; }
        internal Window Window { get; }
        internal Grid TitleBar { get; }

        internal Fixture()
        {
            var resources = new ResourceDictionary
            {
                ["SuiteFocusVisual"] = new Style(typeof(Control)),
                ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
            };
            View = new CompactProcessView(resources);
            Window = new Window
            {
                Content = View,
                Width = 560,
                Height = 360,
                Left = -10000,
                Top = -10000,
                Opacity = 0,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            Window.Show();
            Window.UpdateLayout();
            WpfTestFocus.Activate(Window);
            TitleBar = Assert.IsType<Grid>(View.FindName("CompactTitleBar"));
        }

        public void Dispose()
        {
            if (TitleBar.IsMouseCaptured) TitleBar.ReleaseMouseCapture();
            Window.Close();
        }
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
