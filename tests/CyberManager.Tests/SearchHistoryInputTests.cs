using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class SearchHistoryInputTests
{
    [Fact]
    public Task CompactSearchRequestsHistoryThroughItsActualControl() => OnSta(() =>
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
        };
        var view = new CyberManager.UI.Controls.CompactProcessView(resources);
        var box = Assert.IsType<TextBox>(view.FindName("SearchBox"));
        var bar = Assert.IsType<CyberManager.UI.Controls.SearchField>(view.FindName("CompactSearchBar"));
        var requests = 0;
        view.SearchHistoryRequested += (sender, args) =>
        {
            Assert.Same(bar, sender);
            Assert.Same(EventArgs.Empty, args);
            requests++;
        };
        var window = new Window { Content = view, Width = 600, Height = 400, Left = -10000, Top = -10000,
            Opacity = 0, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual };
        try
        {
            window.Show();
            window.UpdateLayout();
            WpfTestFocus.Activate(window);
            box.Focus();
            WpfTestFocus.WaitUntil(() => box.IsKeyboardFocusWithin, "compact search focus");
            box.RaiseEvent(MouseEvent(Mouse.PreviewMouseUpEvent));
            Drain();
            Assert.True(requests > 0);
        }
        finally { window.Close(); }
    });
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

    [Fact]
    public Task PasteAndContextMenuFocusReturnDoNotReopenHistory() => OnSta(() =>
    {
        using var fixture = new Fixture();
        fixture.Box.Focus();
        fixture.Popup.IsOpen = true;
        var paste = new DataObjectPastingEventArgs(new DataObject(DataFormats.UnicodeText, "pasted query"),
            false, DataFormats.UnicodeText) { RoutedEvent = DataObject.PastingEvent };
        fixture.Box.RaiseEvent(paste);
        fixture.Box.Text = "pasted query";
        fixture.Other.Focus();
        fixture.Box.Focus();
        Drain();
        Assert.False(fixture.Popup.IsOpen);
        Assert.Null(Mouse.Captured);
        // An explicit new press in the field may request history again.
        fixture.Box.RaiseEvent(MouseEvent(Mouse.PreviewMouseDownEvent));
        fixture.Box.RaiseEvent(MouseEvent(Mouse.PreviewMouseUpEvent));
        Assert.True(fixture.Popup.IsOpen);
        fixture.Other.RaiseEvent(MouseEvent(Mouse.PreviewMouseDownEvent));
        Assert.False(fixture.Popup.IsOpen);
    });

    [Fact]
    public Task OutsideInputFromAnotherPopupClosesHistoryWithoutEatingTheClick() => OnSta(() =>
    {
        using var fixture = new Fixture();
        fixture.Popup.IsOpen = true;
        var outside = new Button();
        var received = false;
        outside.PreviewMouseDown += (_, e) => { received = true; Assert.False(e.Handled); };
        var mouse = MouseEvent(Mouse.PreviewMouseDownEvent);
        mouse.Source = outside;
        InputManager.Current.ProcessInput(mouse);
        Drain();
        Assert.False(fixture.Popup.IsOpen);
        Assert.True(received, "the outside control still receives its first press");
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RestoringFocusStaysQuietButExplicitFocusAndClickStillOpen(bool hideToTray) => OnSta(() =>
    {
        using var fixture = new Fixture();
        SearchHistoryInput.FocusFromUser(fixture.Box);
        Assert.True(fixture.Popup.IsOpen);
        void Minimize()
        {
            if (hideToTray) fixture.Window.Hide();
            else fixture.Window.WindowState = WindowState.Minimized;
            Drain();
            Assert.False(fixture.Popup.IsOpen);
        }
        void Restore()
        {
            if (hideToTray) fixture.Window.Show();
            else fixture.Window.WindowState = WindowState.Normal;
            // Pump activation without draining ApplicationIdle, so the restore gate is still
            // active when the focus call runs and the fresh-click step later stays meaningful.
            WpfTestFocus.Activate(fixture.Window, runIdle: false);
            fixture.Box.Focus();
        }
        Minimize(); Restore(); Drain();
        Assert.True(fixture.Box.IsKeyboardFocusWithin);
        Assert.False(fixture.Popup.IsOpen);
        // Ctrl+F/Ctrl+E use this path, including when restoration left the field focused.
        SearchHistoryInput.FocusFromUser(fixture.Box);
        Assert.True(fixture.Popup.IsOpen);
        Minimize(); Restore();
        // A fresh click must work before the restore dispatcher callback, without a cooldown.
        fixture.Box.RaiseEvent(MouseEvent(Mouse.PreviewMouseDownEvent));
        fixture.Box.RaiseEvent(MouseEvent(Mouse.PreviewMouseUpEvent));
        Assert.True(fixture.Popup.IsOpen);
        Assert.Null(Mouse.Captured);
    });

    [Fact]
    public Task KeyboardTabFocusRemainsIntentionalAfterRestoreAndEditing() => OnSta(() =>
    {
        using var fixture = new Fixture();
        fixture.Box.Text = "CyberGems query";
        fixture.Window.Hide(); Drain(); fixture.Window.Show();
        WpfTestFocus.Activate(fixture.Window, runIdle: false);
        fixture.Other.Focus();
        WpfTestFocus.WaitUntil(() => fixture.Other.IsKeyboardFocusWithin, "outside control focus");
        fixture.Window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(fixture.Window), Environment.TickCount, Key.Tab)
            { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        fixture.Box.Focus();
        WpfTestFocus.WaitUntil(() => fixture.Box.IsKeyboardFocusWithin, "search focus after Tab navigation");
        Drain();
        Assert.True(fixture.Box.IsKeyboardFocusWithin);
        Assert.True(fixture.Popup.IsOpen);
    });

    [Fact]
    public Task TrayFocusDoesNotRequestHistoryButSearchShortcutDoes() => OnSta(() =>
    {
        using var fixture = new Fixture();
        SearchHistoryInput.FocusFromUser(fixture.Box);
        Assert.True(fixture.Popup.IsOpen);
        fixture.Other.Focus();
        SearchHistoryInput.RestoreFocus(fixture.Box);
        Drain();
        Assert.True(fixture.Box.IsKeyboardFocusWithin);
        Assert.False(fixture.Popup.IsOpen);
        SearchHistoryInput.FocusFromUser(fixture.Box);
        Assert.True(fixture.Popup.IsOpen);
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
        internal Window Window => _window;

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
            WpfTestFocus.Activate(_window);
        }

        public void Dispose() { Popup.IsOpen = false; _window.Close(); }
    }

    private static void Drain() => WpfTestFocus.Drain();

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
