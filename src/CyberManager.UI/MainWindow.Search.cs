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

    private void SearchHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement target) return;

        var menu = new ContextMenu
        {
            Style = (Style)FindResource("ModernContextMenu"),
            PlacementTarget = target,
            Placement = PlacementMode.Bottom
        };

        if (App.Settings.RecentSearches.Count == 0)
        {
            // The placeholder itself already says there are no recent searches, so adding a
            // "Recent searches" header above it was redundant noise.
            menu.Items.Add(new MenuItem
            {
                Header = Strings.T("NoRecentSearches"),
                IsEnabled = false,
                Style = (Style)FindResource("SearchHistoryHeaderItem")
            });
        }
        else
        {
            menu.Items.Add(new MenuItem
            {
                Header = Strings.T("RecentSearches"),
                IsEnabled = false,
                Style = (Style)FindResource("SearchHistoryHeaderItem")
            });

            foreach (var query in App.Settings.RecentSearches)
            {
                var item = new MenuItem
                {
                    Header = query,
                    Tag = query,
                    Icon = CreateSearchHistoryClockIcon(),
                    Style = (Style)FindResource("SearchHistoryMenuItem")
                };
                item.Click += SearchHistoryItem_Click;
                menu.Items.Add(item);
            }
        }

        menu.Items.Add(new Separator
        {
            Style = (Style)FindResource("SearchHistorySeparator")
        });
        var clearItem = new MenuItem
        {
            Header = Strings.T("ClearSearchHistory"),
            Style = (Style)FindResource("SearchHistoryMenuItem"),
            // Nothing to clear yet: keep the action visible but inert instead of letting a
            // tap wipe an already empty history.
            IsEnabled = App.Settings.RecentSearches.Count > 0,
            Icon = CreateSearchHistoryBroomIcon()
        };
        clearItem.Click += ClearSearchHistory_Click;
        menu.Items.Add(clearItem);

        menu.IsOpen = true;
        e.Handled = true;
    }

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
        if (sender is not MenuItem { Tag: string query }) return;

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
