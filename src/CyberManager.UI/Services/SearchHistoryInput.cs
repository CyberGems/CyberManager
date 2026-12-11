using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace CyberManager.UI.Services;

/// <summary>Coordinates history opening and clearing without stealing a clear button's mouse capture.</summary>
internal static class SearchHistoryInput
{
    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State", typeof(State), typeof(SearchHistoryInput));

    internal static void Attach(FrameworkElement bar, TextBox box, Button clear, Action openHistory, Action closeHistory, Action clearSearch)
    {
        if (bar.GetValue(StateProperty) is not null) throw new InvalidOperationException("Search history input is already attached.");
        bar.SetValue(StateProperty, new State(bar, box, clear, openHistory, closeHistory, clearSearch));
    }

    internal static void ConfigurePopup(Popup popup, FrameworkElement bar, Window owner)
    {
        // A history panel must not capture the mouse or consume the first outside click.
        popup.StaysOpen = true;
        MouseButtonEventHandler outside = (_, e) =>
        {
            if (!IsWithin(e.OriginalSource as DependencyObject, bar)) popup.IsOpen = false;
        };
        EventHandler deactivate = (_, _) => popup.IsOpen = false;
        popup.Opened += (_, _) =>
        {
            owner.AddHandler(Mouse.PreviewMouseDownEvent, outside, handledEventsToo: true);
            owner.Deactivated += deactivate;
            owner.Closed += deactivate;
        };
        popup.Closed += (_, _) =>
        {
            owner.RemoveHandler(Mouse.PreviewMouseDownEvent, outside);
            owner.Deactivated -= deactivate;
            owner.Closed -= deactivate;
        };
    }

    private static bool IsWithin(DependencyObject? source, DependencyObject ancestor)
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

        internal State(FrameworkElement bar, TextBox box, Button clear, Action openHistory, Action closeHistory, Action clearSearch)
        {
            _box = box;
            _clear = clear;
            _openHistory = openHistory;
            _closeHistory = closeHistory;
            _clearSearch = clearSearch;
            bar.PreviewMouseLeftButtonDown += (_, _) => _lastMouseDown = DateTime.UtcNow;
            bar.PreviewMouseLeftButtonUp += (_, e) =>
            {
                // Opening a capturing Popup during the clear button's preview mouse-up
                // interrupts its Click. The clear button owns its complete input sequence.
                if (!IsWithin(e.OriginalSource as DependencyObject, _clear)) TryOpenHistory();
            };
            box.GotKeyboardFocus += (_, _) =>
            {
                if (DateTime.UtcNow - _lastMouseDown >= TimeSpan.FromMilliseconds(500)) TryOpenHistory();
            };
            box.TextChanged += (_, _) => _closeHistory();
            clear.Click += Clear;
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
