using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace CyberManager.UI.Controls;

/// <summary>
/// Shared keyboard opening for column-header menus: the Menu key or Shift+F10 opens the menu
/// attached to the focused header, and keyboard-opened menus focus their first item so arrow
/// keys, Enter/Space and Escape work without a pointer.
/// </summary>
internal static class HeaderContextMenu
{
    internal static bool IsMenuGesture(KeyEventArgs e) =>
        e.Key == Key.Apps || (e.Key == Key.F10 && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));

    /// <summary>
    /// Finds the realized column header for a grid, walking through the presenter's template
    /// children because the header elements are not direct visual children of the presenter.
    /// </summary>
    internal static DataGridColumnHeader? FindHeader(DataGrid grid, string sortMemberPath) =>
        Headers(grid).FirstOrDefault(header =>
            string.Equals(header.Column?.SortMemberPath, sortMemberPath, StringComparison.Ordinal));

    /// <summary>Enumerates the realized column headers of a grid in visual order.</summary>
    internal static IEnumerable<DataGridColumnHeader> Headers(DataGrid grid)
    {
        var presenter = FindDescendant<DataGridColumnHeadersPresenter>(grid);
        if (presenter is null) yield break;
        foreach (var header in Descendants(presenter).OfType<DataGridColumnHeader>())
            yield return header;
    }

    /// <summary>Horizontal edge of the rightmost visible header in the ancestor's coordinates.</summary>
    internal static double LastVisibleHeaderRight(DataGrid grid, Visual ancestor)
    {
        var right = 0.0;
        foreach (var header in Headers(grid))
        {
            if (!header.IsVisible || header.Column?.Visibility != Visibility.Visible) continue;
            var edge = header.TransformToAncestor(ancestor).Transform(new Point(header.ActualWidth, 0)).X;
            if (edge > right) right = edge;
        }

        return right;
    }

    private static T? FindDescendant<T>(DependencyObject parent)
        where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match) return match;
            if (FindDescendant<T>(child) is { } found) return found;
        }

        return null;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }

    internal static void Open(ContextMenu menu, FrameworkElement placementTarget, bool focusFirstItem)
    {
        menu.PlacementTarget = placementTarget;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
        if (!focusFirstItem) return;

        placementTarget.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!menu.IsOpen) return;
            var first = menu.Items.OfType<MenuItem>()
                .FirstOrDefault(item => item.IsEnabled && item.Visibility == Visibility.Visible);
            if (first is not null) Keyboard.Focus(first);
        }));
    }
}
