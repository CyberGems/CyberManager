using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[CollectionDefinition("SearchHistoryInput", DisableParallelization = true)]
public sealed class SearchHistoryInputSequential;

[Collection("SearchHistoryInput")]
public class SearchHistoryInputTests
{
    [Fact]
    public Task ClearDoesNotReopenHistoryOrLeaveMouseCaptured() => OnSta(() =>
    {
        using var fixture = new Fixture();
        fixture.Box.Focus();
        fixture.Popup.IsOpen = true;
        Drain();
        Assert.Null(Mouse.Captured);
        Assert.True(fixture.Popup.StaysOpen);
        fixture.Popup.IsOpen = false;
        fixture.Clear.RaiseEvent(MouseEvent(Mouse.PreviewMouseUpEvent));
        Assert.False(fixture.Popup.IsOpen);
        fixture.Clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Drain();
        Assert.Equal(string.Empty, fixture.Box.Text);
        Assert.False(fixture.Popup.IsOpen);
        Assert.True(fixture.Box.IsKeyboardFocusWithin);
        Assert.Null(Mouse.Captured);
        // A mouse-up from the same search bar must not immediately reopen the popup.
        fixture.Box.RaiseEvent(MouseEvent(Mouse.PreviewMouseUpEvent));
        Assert.False(fixture.Popup.IsOpen);
    });

    [Fact]
    public Task OutsideClickClosesHistoryWithoutHandlingTheNextButtonClick() => OnSta(() =>
    {
        using var fixture = new Fixture();
        var clicks = 0;
        fixture.Other.Click += (_, _) => clicks++;
        fixture.Popup.IsOpen = true;
        Drain();
        var outside = MouseEvent(Mouse.PreviewMouseDownEvent);
        fixture.Other.RaiseEvent(outside);
        fixture.Other.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Drain();
        Assert.False(outside.Handled);
        Assert.False(fixture.Popup.IsOpen);
        Assert.Equal(1, clicks);
        Assert.Null(Mouse.Captured);
    });

    [Fact]
    public Task EditingStillDismissesHistory() => OnSta(() =>
    {
        using var fixture = new Fixture();
        fixture.Popup.IsOpen = true;
        fixture.Box.Text = "CyberManager";
        Assert.False(fixture.Popup.IsOpen);
    });

    private static MouseButtonEventArgs MouseEvent(RoutedEvent routedEvent) => new(Mouse.PrimaryDevice,
        Environment.TickCount, MouseButton.Left) { RoutedEvent = routedEvent };

    private sealed class Fixture : IDisposable
    {
        internal TextBox Box { get; } = new() { Text = "CyberGems" };
        internal Button Clear { get; } = new() { Content = "Clear" };
        internal Button Other { get; } = new() { Content = "Other" };
        internal Popup Popup { get; }
        private readonly Window _window;

        internal Fixture()
        {
            var bar = new StackPanel();
            bar.Children.Add(Box);
            bar.Children.Add(Clear);
            var content = new StackPanel();
            content.Children.Add(bar);
            content.Children.Add(Other);
            _window = new Window { Content = content, Width = 300, Height = 200, Left = -10000, Top = -10000,
                Opacity = 0, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual };
            Popup = new Popup { PlacementTarget = bar, Child = new Border { Width = 100, Height = 80 } };
            SearchHistoryInput.ConfigurePopup(Popup, bar, _window);
            SearchHistoryInput.Attach(bar, Box, Clear, () => Popup.IsOpen = true, () => Popup.IsOpen = false, Box.Clear);
            _window.Show();
            _window.UpdateLayout();
            Drain();
        }

        public void Dispose() { Popup.IsOpen = false; _window.Close(); }
    }

    private static void Drain() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception ex) { completion.SetException(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
