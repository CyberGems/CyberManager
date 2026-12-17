using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace CyberManager.UI.Services;

/// <summary>Coordinates history opening and clearing without stealing a clear button's mouse capture.</summary>
internal static class SearchHistoryInput
{
    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State", typeof(State), typeof(SearchHistoryInput));

    internal static void Attach(FrameworkElement bar, TextBox box, Button clear, Action openHistory, Action closeHistory, Action clearSearch)
    {
        if (bar.GetValue(StateProperty) is not null) throw new InvalidOperationException("Search history input is already attached.");
        var state = new State(bar, box, clear, openHistory, closeHistory, clearSearch);
        bar.SetValue(StateProperty, state);
        box.SetValue(StateProperty, state);
    }

    internal static void FocusFromUser(TextBox box)
    {
        if (box.GetValue(StateProperty) is State state) state.FocusFromUser();
        else box.Focus();
    }

    internal static void RestoreFocus(TextBox box)
    {
        if (box.GetValue(StateProperty) is State state) state.RestoreFocus();
        else box.Focus();
    }

    internal static void ConfigurePopup(Popup popup, FrameworkElement bar, Window owner)
    {
        // A history panel must not capture the mouse or consume the first outside click.
        popup.StaysOpen = true;
        PreProcessInputEventHandler outside = (_, e) =>
        {
            if (e.StagingItem.Input is MouseButtonEventArgs mouse &&
                (mouse.RoutedEvent == Mouse.PreviewMouseDownEvent || mouse.RoutedEvent == Mouse.MouseDownEvent))
            {
                var source = mouse.OriginalSource as DependencyObject ?? Mouse.DirectlyOver as DependencyObject;
                if (!IsWithin(source, bar) && !IsWithin(source, popup.Child)) popup.IsOpen = false;
            }
        };
        EventHandler deactivate = (_, _) => popup.IsOpen = false;
        MouseButtonEventHandler ownerOutside = (_, e) =>
        {
            var source = e.OriginalSource as DependencyObject;
            if (!IsWithin(source, bar) && !IsWithin(source, popup.Child)) popup.IsOpen = false;
        };
        popup.Opened += (_, _) =>
        {
            InputManager.Current.PreProcessInput += outside;
            owner.AddHandler(Mouse.PreviewMouseDownEvent, ownerOutside, handledEventsToo: true);
            owner.Deactivated += deactivate;
            owner.Closed += deactivate;
            owner.LocationChanged += deactivate;
            owner.StateChanged += deactivate;
        };
        popup.Closed += (_, _) =>
        {
            InputManager.Current.PreProcessInput -= outside;
            owner.RemoveHandler(Mouse.PreviewMouseDownEvent, ownerOutside);
            owner.Deactivated -= deactivate;
            owner.Closed -= deactivate;
            owner.LocationChanged -= deactivate;
            owner.StateChanged -= deactivate;
        };
    }

    private static bool IsWithin(DependencyObject? source, DependencyObject? ancestor)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source, ancestor)) return true;
            source = source is Visual or Visual3D ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
        return false;
    }

    private sealed class State
    {
        private readonly TextBox _box;
        private readonly Button _clear;
        private readonly Action _openHistory;
        private readonly Action _closeHistory;
        private readonly Action _clearSearch;
        private DateTime _lastMouseDown = DateTime.MinValue;
        private DateTime _suppressedUntil = DateTime.MinValue;
        private bool _suppressFocusOpen;
        private bool _restoringWindowFocus;
        private Window? _owner;
        private int _restoreVersion;

        internal State(FrameworkElement bar, TextBox box, Button clear, Action openHistory, Action closeHistory, Action clearSearch)
        {
            _box = box;
            _clear = clear;
            _openHistory = openHistory;
            _closeHistory = closeHistory;
            _clearSearch = clearSearch;
            bar.PreviewMouseLeftButtonDown += (_, _) =>
            {
                _lastMouseDown = DateTime.UtcNow;
                _suppressFocusOpen = false;
                _restoringWindowFocus = false;
                ++_restoreVersion;
            };
            bar.PreviewMouseLeftButtonUp += (_, e) =>
            {
                // Opening a capturing Popup during the clear button's preview mouse-up
                // interrupts its Click. The clear button owns its complete input sequence.
                if (!IsWithin(e.OriginalSource as DependencyObject, _clear)) TryOpenHistory();
            };
            box.GotKeyboardFocus += (_, _) =>
            {
                if (!_restoringWindowFocus && !_suppressFocusOpen && DateTime.UtcNow - _lastMouseDown >= TimeSpan.FromMilliseconds(500)) TryOpenHistory();
            };
            box.TextChanged += (_, _) => CloseAfterEditing();
            DataObject.AddPastingHandler(box, (_, _) => CloseAfterEditing());
            box.ContextMenuOpening += (_, _) => CloseAfterEditing();
            clear.Click += Clear;
            box.Loaded += (_, _) => AttachOwner();
            box.Unloaded += (_, _) => DetachOwner();
            if (box.IsLoaded) AttachOwner();
        }

        internal void FocusFromUser()
        {
            _restoringWindowFocus = false;
            ++_restoreVersion;
            // An explicit shortcut also works when Windows restored focus to this same field.
            _suppressFocusOpen = true;
            _box.Focus();
            _suppressFocusOpen = false;
            TryOpenHistory();
        }

        internal void RestoreFocus()
        {
            PauseRestoredFocus();
            _box.Focus();
        }

        private void AttachOwner()
        {
            var owner = Window.GetWindow(_box);
            if (ReferenceEquals(owner, _owner)) return;
            DetachOwner();
            _owner = owner;
            if (owner == null) return;
            owner.Activated += OwnerTransition;
            owner.Deactivated += OwnerTransition;
            owner.StateChanged += OwnerTransition;
            owner.IsVisibleChanged += OwnerVisibilityChanged;
            owner.Closed += OwnerClosed;
            owner.AddHandler(Keyboard.PreviewKeyDownEvent, new KeyEventHandler(OwnerKeyDown), handledEventsToo: true);
            PauseRestoredFocus();
        }

        private void DetachOwner()
        {
            ++_restoreVersion;
            if (_owner is not { } owner) return;
            owner.Activated -= OwnerTransition;
            owner.Deactivated -= OwnerTransition;
            owner.StateChanged -= OwnerTransition;
            owner.IsVisibleChanged -= OwnerVisibilityChanged;
            owner.Closed -= OwnerClosed;
            owner.RemoveHandler(Keyboard.PreviewKeyDownEvent, new KeyEventHandler(OwnerKeyDown));
            _owner = null;
            _closeHistory();
        }

        private void OwnerTransition(object? sender, EventArgs e) => PauseRestoredFocus();
        private void OwnerVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e) => PauseRestoredFocus();
        private void OwnerClosed(object? sender, EventArgs e) => DetachOwner();
        private void OwnerKeyDown(object sender, KeyEventArgs e)
        {
            // Real keyboard navigation is intentional even before the activation dispatcher settles.
            _restoringWindowFocus = false;
            ++_restoreVersion;
            if (e.Key == Key.Tab) _suppressFocusOpen = false;
        }

        private void PauseRestoredFocus()
        {
            _restoringWindowFocus = true;
            _closeHistory();
            var version = ++_restoreVersion;
            if (_owner is not { IsActive: true, IsVisible: true } owner || owner.WindowState == WindowState.Minimized) return;
            // WPF restores keyboard focus during activation. Release the gate after that input
            // work, without a time-based cooldown that would block a deliberate new click.
            owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                if (version == _restoreVersion && owner.IsActive && owner.IsVisible && owner.WindowState != WindowState.Minimized)
                    _restoringWindowFocus = false;
            }));
        }

        private void CloseAfterEditing()
        {
            // A context menu returns focus after Paste/TextChanged. That focus is not a
            // request to reopen history; only a fresh press in the bar should do that.
            _suppressFocusOpen = true;
            _closeHistory();
        }

        private void TryOpenHistory()
        {
            if (DateTime.UtcNow >= _suppressedUntil && _box.IsKeyboardFocusWithin) _openHistory();
        }

        private void Clear(object sender, RoutedEventArgs e)
        {
            _suppressedUntil = DateTime.UtcNow.AddSeconds(1);
            _closeHistory();
            _clearSearch();
            _box.Focus();
            e.Handled = true;
        }
    }
}
