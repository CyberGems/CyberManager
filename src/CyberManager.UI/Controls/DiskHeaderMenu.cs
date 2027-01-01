using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using CyberManager.Common.I18n;

namespace CyberManager.UI.Controls;

/// <summary>
/// Shared Disk-header menu entries used by both process grids: a sort submenu for the combined,
/// read and write rates, plus the shortcut to Performance -> Disks. Keeping the keys and labels
/// here stops the two grids from drifting apart.
/// </summary>
internal static class DiskHeaderMenu
{
    internal const string CombinedSortColumn = "DiskBytesPerSecond";
    internal const string ReadSortColumn = "DiskReadBytesPerSecond";
    internal const string WriteSortColumn = "DiskWriteBytesPerSecond";

    internal static bool IsDiskSortColumn(string? sortColumn) =>
        sortColumn is CombinedSortColumn or ReadSortColumn or WriteSortColumn;

    /// <summary>
    /// Maps the read/write sort aliases back to the Disk column that carries their arrow and
    /// click behavior.
    /// </summary>
    internal static string DisplaySortColumn(string sortColumn) =>
        sortColumn is ReadSortColumn or WriteSortColumn ? CombinedSortColumn : sortColumn;

    internal static bool ColumnShowsSort(DataGridColumn column, string sortColumn) =>
        string.Equals(column.SortMemberPath, DisplaySortColumn(sortColumn), StringComparison.Ordinal);

    internal static string SortModeKey(string? activeSortColumn) => activeSortColumn switch
    {
        ReadSortColumn => "DiskReadSpeed",
        WriteSortColumn => "DiskWriteSpeed",
        _ => "DiskSortCombined"
    };

    internal static string SortModeText(string? activeSortColumn) => Strings.T(SortModeKey(activeSortColumn));

    /// <summary>Localized "Sort: Read" style state shown in headers and helper text.</summary>
    internal static string SortStateText(string? activeSortColumn) =>
        IsDiskSortColumn(activeSortColumn)
            ? Strings.T("DiskSortState", SortModeText(activeSortColumn))
            : string.Empty;

    internal static string HeaderMenuHint => Strings.T("DiskHeaderMenuHint");

    internal static void Populate(
        ContextMenu menu,
        string? activeSortColumn,
        Action<string> sortRequested,
        Action openPerformance,
        Style? itemStyle,
        Style? separatorStyle)
    {
        var separator = new Separator();
        if (separatorStyle is not null) separator.Style = separatorStyle;
        menu.Items.Add(separator);

        var sortMenu = new MenuItem
        {
            Header = Strings.T("SortBy"),
            Style = itemStyle
        };
        var choices = new (string Column, string Label)[]
        {
            (CombinedSortColumn, Strings.T("DiskSortCombined")),
            (ReadSortColumn, Strings.T("DiskReadSpeed")),
            (WriteSortColumn, Strings.T("DiskWriteSpeed"))
        };
        foreach (var (column, label) in choices)
        {
            var item = new MenuItem
            {
                Header = label,
                IsCheckable = true,
                IsChecked = string.Equals(activeSortColumn, column, StringComparison.Ordinal),
                Style = itemStyle
            };
            AutomationProperties.SetName(item, label);
            item.Click += (_, _) => sortRequested(column);
            sortMenu.Items.Add(item);
        }
        menu.Items.Add(sortMenu);

        var openItem = new MenuItem
        {
            Header = Strings.T("OpenDiskPerformance"),
            InputGestureText = KeyboardShortcuts.Disks,
            Style = itemStyle
        };
        AutomationProperties.SetName(openItem, Strings.T("OpenDiskPerformance"));
        openItem.Click += (_, _) => openPerformance();
        menu.Items.Add(openItem);
    }
}
