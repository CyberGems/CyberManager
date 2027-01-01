using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace CyberManager.UI.Controls;

/// <summary>
/// Builds the checkable column list shared by header menus and the More menu. Full mode keeps
/// the last visible column protected; compact mode lets every column be hidden because the More
/// menu and the empty header strip offer a way back.
/// </summary>
internal static class ColumnVisibilityMenu
{
    internal static void Populate(
        ItemCollection items,
        DataGrid grid,
        Action<DataGridColumn> toggle,
        Style? itemStyle,
        bool allowHideAll,
        bool keepOpenOnClick)
    {
        var visibleCount = grid.Columns.Count(column => column.Visibility == Visibility.Visible);
        foreach (var column in grid.Columns)
        {
            var headerText = column.Header?.ToString() ?? "";
            if (string.IsNullOrWhiteSpace(headerText)) continue;

            var item = new MenuItem
            {
                Header = headerText,
                IsCheckable = true,
                IsChecked = column.Visibility == Visibility.Visible,
                Style = itemStyle,
                StaysOpenOnClick = keepOpenOnClick
            };
            if (!allowHideAll)
                item.IsEnabled = column.Visibility != Visibility.Visible || visibleCount > 1;
            AutomationProperties.SetName(item, headerText);
            item.Click += (_, _) => toggle(column);
            items.Add(item);
        }
    }
}
