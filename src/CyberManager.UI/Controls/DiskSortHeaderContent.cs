using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace CyberManager.UI.Controls;

/// <summary>
/// Full-mode Disk header: the DISK caption over a small sort-mode label (Combined, Read or
/// Write) shown while Disk is the active sort column. The label also carries the same state
/// for assistive technology and the keyboard hint for the header menu.
/// </summary>
public sealed class DiskSortHeaderContent : StackPanel
{
    private readonly TextBlock _label = new();
    private readonly TextBlock _sortMode = new();

    public DiskSortHeaderContent()
    {
        Orientation = Orientation.Vertical;
        VerticalAlignment = VerticalAlignment.Center;
        _label.VerticalAlignment = VerticalAlignment.Center;
        _sortMode.FontSize = 9.2;
        _sortMode.FontWeight = FontWeights.Medium;
        _sortMode.Opacity = 0.85;
        _sortMode.Visibility = Visibility.Collapsed;
        Children.Add(_label);
        Children.Add(_sortMode);
        ToolTipService.SetInitialShowDelay(this, MetricToolTipContent.ShowDelayMs);
        ToolTipService.SetBetweenShowDelay(this, MetricToolTipContent.ShowDelayMs);
    }

    public string Label
    {
        get => _label.Text;
        set
        {
            _label.Text = value;
            AutomationProperties.SetName(this, value);
            InvalidateMeasure();
        }
    }

    public string SortMode => _sortMode.Text;
    internal TextBlock SortModeElement => _sortMode;

    public void SetSortState(string? activeSortColumn)
    {
        var active = DiskHeaderMenu.IsDiskSortColumn(activeSortColumn);
        var label = active ? DiskHeaderMenu.SortModeText(activeSortColumn) : string.Empty;
        if (_sortMode.Text != label) _sortMode.Text = label;
        _sortMode.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        var state = active ? DiskHeaderMenu.SortStateText(activeSortColumn) : string.Empty;
        ToolTip = active
            ? HotkeyToolTipContent.WithShortcut(state, KeyboardShortcuts.DiskHeaderMenu)
            : null;
        AutomationProperties.SetItemStatus(this, state);
        AutomationProperties.SetHelpText(this, DiskHeaderMenu.HeaderMenuHint);
        InvalidateMeasure();
    }

    /// <summary>The column menu lists headers by their text, so this reads as the label.</summary>
    public override string ToString() => _label.Text;
}
