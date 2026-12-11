using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Interop;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using CyberManager.UI.ViewModels;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Key = System.Windows.Input.Key;
using ModifierKeys = System.Windows.Input.ModifierKeys;

namespace CyberManager.UI;

// Search box state, the search history popup and its icons, and the settings-to-search sync.
public partial class MainWindow
{
    private void CompactView_SearchChanged(object? sender, EventArgs e)
    {
        CloseSearchHistoryPopup();
        _pendingSearch = CompactView.SearchText;
        App.Settings.SearchText = _pendingSearch;
        _searchDebounceTimer.Stop();
        _searchDebounceTimer.Start();
        ScheduleSearchHistory(_pendingSearch);
        ThrottledSaveSettings();
    }

    private void CompactView_SearchSubmitted(object? sender, EventArgs e) =>
        CommitSearchHistory(CompactView.SearchText);

    private void ScheduleSearchHistory(string query)
    {
        _searchHistoryTimer.Stop();
        if (!string.IsNullOrWhiteSpace(query))
        {
            _searchHistoryTimer.Start();
        }
    }

    private void CommitSearchHistory(string query)
    {
        _searchHistoryTimer.Stop();
        App.Settings.RecordSearch(query);
        ThrottledSaveSettings();
    }

    // The history panel opens when the search box gains focus, anchored to the
    // whole search bar; there is no separate history button anymore.
    private void SearchBox_GotFocus(object sender, RoutedEventArgs e)
    {
        // A click that focuses the box owns the opening (on MouseUp, below):
        // opening here lets that same MouseDown read as an outside click and
        // close the panel instantly.
        if (DateTime.UtcNow - _lastSearchBarMouseDownUtc < TimeSpan.FromMilliseconds(500)) return;
        TryOpenSearchHistory(FullSearchBar, SearchBox);
    }

    private void TryOpenSearchHistory(FrameworkElement target, FrameworkElement searchBox)
    {
        if (SearchHistoryPopupIsOpen || DateTime.UtcNow < _searchHistorySuppressedUntilUtc) return;
        if (!searchBox.IsKeyboardFocused && !searchBox.IsKeyboardFocusWithin) return;
        OpenSearchHistory(target, searchBox);
    }

    private void SearchBar_PreviewMouseLeftButtonDown(object sender, RoutedEventArgs e) =>
        _lastSearchBarMouseDownUtc = DateTime.UtcNow;

    // Mouse-up is where the click is fully processed, so opening here cannot be
    // undone by the same click; it also covers re-clicking a bar whose box
    // already has focus (no GotFocus fires then).
    private void SearchBar_PreviewMouseLeftButtonUp(object sender, RoutedEventArgs e) =>
        TryOpenSearchHistory(FullSearchBar, SearchBox);

    private void SearchHistoryRequested(object sender, RoutedEventArgs e)
    {
        // The compact view raises this from its own search box focus; the sender
        // is its search bar, and its box is the focus fallback.
        if (sender is FrameworkElement target) TryOpenSearchHistory(target, CompactView.SearchBoxElement);
        e.Handled = true;
    }

    // The panel is a Popup, not a ContextMenu: a menu steals keyboard focus when
    // it opens, which would swallow the typing the search box was focused for.
    // A non-focusable popup (the ComboBox dropdown pattern) stays open under the
    // caret until typing starts, Escape is pressed or the user clicks outside.
    private void OpenSearchHistory(FrameworkElement target, FrameworkElement searchBox)
    {
        CloseSearchHistoryPopup();

        var panel = new StackPanel();
        var buttons = new List<Button>();

        var hasHistory = App.Settings.RecentSearches.Count > 0;
        panel.Children.Add(new TextBlock
        {
            Text = Strings.T(hasHistory ? "RecentSearches" : "NoRecentSearches"),
            Foreground = (Brush)FindResource("SubTextBrush"),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(10, 3, 10, 3)
        });

        if (hasHistory)
        {
            foreach (var query in App.Settings.RecentSearches)
            {
                var item = CreateSearchHistoryPanelItem(query, CreateSearchHistoryClockIcon(), searchBox);
                item.Tag = query;
                item.Click += SearchHistoryItem_Click;
                _historyItemButtons.Add(item);
                buttons.Add(item);
                panel.Children.Add(item);
            }
        }

        panel.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(14, 5, 14, 5),
            Opacity = 0.45,
            Background = (Brush)FindResource("BorderBrush")
        });

        var clearItem = CreateSearchHistoryPanelItem(Strings.T("ClearSearchHistory"), CreateSearchHistoryBroomIcon(), searchBox);
        clearItem.IsEnabled = hasHistory;
        clearItem.Click += ClearSearchHistory_Click;
        panel.Children.Add(clearItem);

        var border = new Border
        {
            Background = (Brush)FindResource("MenuGlassBgBrush"),
            BorderBrush = (Brush)FindResource("MenuGlassBorderBrush"),
            BorderThickness = new Thickness(1, 1, 1, 1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(4, 5, 4, 5),
            Child = panel,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, Opacity = 0.5, BlurRadius = 26, ShadowDepth = 6, Direction = 270 }
        };
        if (target.ActualWidth > 0) border.Width = target.ActualWidth;

        var popup = new Popup
        {
            PlacementTarget = target,
            Placement = PlacementMode.Bottom,
            AllowsTransparency = true,
            StaysOpen = false,
            Focusable = false,
            PopupAnimation = PopupAnimation.None,
            Child = border
        };
        popup.Opened += (_, _) =>
        {
            if (PresentationSource.FromVisual(border) is HwndSource source && source.Handle != IntPtr.Zero)
            {
                MenuGlassEffect.ApplyBlur(source.Handle, ThemeManager.IsDarkTheme);
            }
        };
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_searchHistoryPopup, popup))
            {
                _searchHistoryPopup = null;
                _historyItemButtons.Clear();
            }
        };

        _searchHistoryPopup = popup;
        _historySearchBox = searchBox;
        popup.IsOpen = true;
    }

    private Button CreateSearchHistoryPanelItem(string text, UIElement icon, FrameworkElement searchBox)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(icon);
        content.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
        var item = new Button
        {
            Content = content,
            Style = (Style)FindResource("SearchHistoryPanelItemStyle"),
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        item.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Up)
            {
                e.Handled = true;
                Keyboard.Focus(searchBox);
            }
        };
        return item;
    }

    private void CloseSearchHistoryPopup()
    {
        if (_searchHistoryPopup is null) return;
        _searchHistoryPopup.IsOpen = false;
        _searchHistoryPopup = null;
        _historyItemButtons.Clear();
    }

    private bool SearchHistoryPopupIsOpen => _searchHistoryPopup?.IsOpen == true;

    private bool TryFocusFirstSearchHistoryItem()
    {
        if (!SearchHistoryPopupIsOpen || _historyItemButtons.Count == 0) return false;
        Keyboard.Focus(_historyItemButtons[0]);
        return true;
    }

    private bool TryDismissSearchHistoryPopup()
    {
        if (!SearchHistoryPopupIsOpen) return false;
        CloseSearchHistoryPopup();
        return true;
    }

    private void SearchBox_LostKeyboardFocus(object sender, RoutedEventArgs e) =>
        CloseSearchHistoryIfFocusLeft();

    private void CompactView_SearchFocusLost(object? sender, EventArgs e) =>
        CloseSearchHistoryIfFocusLeft();

    // The panel follows the search box: when keyboard focus moves anywhere else
    // (another control, the other window mode, another app) it closes instead
    // of floating over whatever is on screen. Deferred one turn so a focus
    // move into the panel's own items (Down navigation) is not mistaken for
    // leaving, and a focus that already came back is respected.
    private void CloseSearchHistoryIfFocusLeft()
    {
        if (!SearchHistoryPopupIsOpen) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (!SearchHistoryPopupIsOpen) return;
            var focused = Keyboard.FocusedElement;
            if (focused is FrameworkElement element &&
                (ReferenceEquals(element, _historySearchBox) || _historyItemButtons.Contains(element)))
            {
                return;
            }

            if (_historySearchBox?.IsKeyboardFocusWithin == true) return;
            CloseSearchHistoryPopup();
        });
    }

    // Choosing an entry (or clearing the history) closes the panel and returns
    // focus to the search box; suppress the auto-open that focus return would
    // otherwise trigger right away.
    private void SuppressSearchHistoryAutoOpen() =>
        _searchHistorySuppressedUntilUtc = DateTime.UtcNow.AddSeconds(1);

    /// <summary>
    /// Builds the small clock glyph shown next to each recent search entry. Each item needs its
    /// own instance because a visual can only have one logical parent.
    /// </summary>
    private static Path CreateSearchHistoryClockIcon()
    {
        var icon = new Path
        {
            Data = Geometry.Parse("M 12,2 A 10,10 0 1 0 22,12 A 10,10 0 0 0 12,2 M 12,6 V 12 L 16,14"),
            StrokeThickness = 1.3,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Width = 13,
            Height = 13,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        icon.SetResourceReference(Path.StrokeProperty, "SubTextBrush");
        return icon;
    }

    /// <summary>
    /// Builds the broom glyph for "Clear search history". It MUST be a single Path with explicit
    /// Width/Height (like the clock icon in the same menu): a wrapper Grid with several Paths
    /// renders each one at natural size and the pieces end up scrambled at 15px. The filled
    /// silhouette (long handle that merges into a wide, flat head with two bristle notches) is
    /// what stays readable at menu size.
    /// </summary>
    private static Path CreateSearchHistoryBroomIcon()
    {
        var icon = new Path
        {
            // Single filled silhouette (see CreateBroomGeometry): no FillRule games needed.
            Data = CreateBroomGeometry(),
            Width = 15,
            Height = 15,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        icon.SetResourceReference(Path.FillProperty, "SubTextBrush");
        return icon;
    }

    /// <summary>
    /// Broom silhouette in a 24x24 design box: a long handle bar that meets a wide, flat head
    /// whose bottom edge carries two V notches (three bristle fingers). The handle's bottom cut is
    /// horizontal and sits exactly on the head's top edge: the subpaths must only TOUCH, never
    /// overlap, because Geometry.Parse yields a frozen StreamGeometry that fills with EvenOdd (an
    /// overlap would punch a dark hole where the handle enters the head).
    /// </summary>
    private static Geometry CreateBroomGeometry() =>
        Geometry.Parse(
            "M 18.5 1.9 L 20.5 3.1 L 14.04 12 L 12.14 12 Z " +
            "M 9 12 L 13.4 12 L 17.2 19.6 L 14.9 19.6 L 13.8 17.4 L 12.7 19.6 " +
            "L 10 19.6 L 8.9 17.4 L 7.8 19.6 L 5.2 19.6 Z");

    private void SearchHistoryItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string query }) return;

        SuppressSearchHistoryAutoOpen();
        CloseSearchHistoryPopup();
        if (_historySearchBox is not null) Keyboard.Focus(_historySearchBox);
        _searchHistoryTimer.Stop();
        SearchBox.Text = query;
        CompactView.SetSearchText(query);
        _pendingSearch = query;
        App.Settings.SearchText = query;
        _searchDebounceTimer.Stop();
        ApplySortingAndFilter();
        CommitSearchHistory(query);
    }

    private void ClearSearchHistory_Click(object sender, RoutedEventArgs e)
    {
        SuppressSearchHistoryAutoOpen();
        CloseSearchHistoryPopup();
        if (_historySearchBox is not null) Keyboard.Focus(_historySearchBox);
        App.Settings.ClearSearchHistory();
        ThrottledSaveSettings();
    }

    private void SyncSearchFromSettings()
    {
        _pendingSearch = App.Settings.SearchText ?? "";
        SearchBox.Text = _pendingSearch;
        CompactView.SetSearchText(_pendingSearch);
    }

    private void SearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        CloseSearchHistoryPopup();
        _pendingSearch = SearchBox.Text ?? "";
        App.Settings.SearchText = _pendingSearch;
        CompactView.SetSearchText(_pendingSearch);
        _searchDebounceTimer.Stop();
        _searchDebounceTimer.Start();
        ScheduleSearchHistory(_pendingSearch);
        ThrottledSaveSettings();
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        ClearSearchState();
    }

    private void ClearSearchState()
    {
        _searchDebounceTimer.Stop();
        SearchBox.Clear();
        _searchDebounceTimer.Stop();
        _pendingSearch = "";
        CompactView.SetSearchText("");
        App.Settings.SearchText = "";
        ApplySortingAndFilter();
    }
}
