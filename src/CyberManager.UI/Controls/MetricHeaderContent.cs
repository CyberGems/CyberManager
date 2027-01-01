using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using CyberManager.Core.Engine;

namespace CyberManager.UI.Controls;

/// <summary>
/// Two-line compact column header: the localized label over the live system total, the way
/// Task Manager shows the machine-wide CPU and memory above each column.
/// </summary>
public class MetricHeaderContent : StackPanel
{
    /// <summary>Total size used before the view mirrors its row text size into the header.</summary>
    public const double DefaultTotalFontSize = 13;

    private readonly TextBlock _label = new();
    private readonly TextBlock _total = new();

    protected StackPanel LabelRow { get; } = new() { Orientation = Orientation.Horizontal };

    public MetricHeaderContent()
    {
        Orientation = Orientation.Vertical;
        _label.VerticalAlignment = VerticalAlignment.Center;
        LabelRow.Children.Add(_label);
        Children.Add(LabelRow);
        Children.Add(_total);
        _total.FontSize = DefaultTotalFontSize;
        _total.FontWeight = FontWeights.Bold;
        Typography.SetNumeralAlignment(_total, FontNumeralAlignment.Tabular);
    }

    /// <summary>Column label. Its foreground is inherited, so it follows the header's hover accent.</summary>
    public string Label
    {
        get => _label.Text;
        set
        {
            if (_label.Text == value) return;
            _label.Text = value;
            // The header is hosted in a recycled DataGrid column header; invalidate the label
            // row explicitly so its cached desired width is discarded when the caption changes.
            LabelRow.InvalidateMeasure();
            InvalidateMeasure();
        }
    }

    /// <summary>System-wide value in the metric's heat colour.</summary>
    public string Total
    {
        get => _total.Text;
        set
        {
            if (_total.Text == value) return;
            _total.Text = value;
            LabelRow.InvalidateMeasure();
            InvalidateMeasure();
        }
    }

    public Brush TotalBrush { get => _total.Foreground; set => _total.Foreground = value; }

    /// <summary>
    /// Size of the total line. The compact view keeps it one step above the row text size so
    /// the machine-wide value reads at least as strongly as the values below it.
    /// </summary>
    public double TotalFontSize
    {
        get => _total.FontSize;
        set
        {
            if (Math.Abs(_total.FontSize - value) < 0.01) return;
            _total.FontSize = value;
            InvalidateMeasure();
        }
    }

    internal TextBlock TotalElement => _total;
    internal TextBlock LabelElement => _label;

    /// <summary>The column menu lists headers by their text, so this stays the label.</summary>
    public override string ToString() => _label.Text;
}

/// <summary>
/// Compact Disk column header: the live machine-wide disk activity total under the label, with
/// the activity lamp immediately to the right of the caption. The lamp opens disk performance
/// without taking the header click that sorts the column.
/// </summary>
public sealed class DiskHeaderContent : MetricHeaderContent
{
    /// <summary>Extra band height the sort-mode line needs while Disk is the active sort column.</summary>
    internal const double SortModeLineHeight = 12;

    private readonly Button _ledButton;
    private readonly TextBlock _sortMode = new();

    public DiskHeaderContent()
    {
        Led = new DiskActivityLed
        {
            LensSize = 8,
            VerticalAlignment = VerticalAlignment.Center
        };
        _ledButton = new Button
        {
            Content = Led,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(1, 0, 1, 0),
            Margin = new Thickness(1, 0, 0, 0),
            Cursor = Cursors.Hand,
            Focusable = false,
            Template = CreateLedButtonTemplate()
        };
        _ledButton.Click += (_, _) => OpenPerformanceRequested?.Invoke(this, EventArgs.Empty);
        _ledButton.MouseEnter += (_, _) => _ledButton.SetResourceReference(BackgroundProperty, "SelectionBgBrush");
        _ledButton.MouseLeave += (_, _) => _ledButton.Background = Brushes.Transparent;
        ToolTipService.SetInitialShowDelay(_ledButton, MetricToolTipContent.ShowDelayMs);
        ToolTipService.SetBetweenShowDelay(_ledButton, MetricToolTipContent.ShowDelayMs);
        ToolTipService.SetShowDuration(_ledButton, 20000);
        LabelRow.Children.Add(_ledButton);

        _sortMode.FontSize = 9;
        _sortMode.FontWeight = FontWeights.Medium;
        _sortMode.Opacity = 0.85;
        _sortMode.Margin = new Thickness(0, 1, 0, 0);
        _sortMode.VerticalAlignment = VerticalAlignment.Center;
        _sortMode.Visibility = Visibility.Collapsed;
        Children.Add(_sortMode);
    }

    public DiskActivityLed Led { get; }
    public DiskActivityState ActivityState => Led.State;
    public void SetActivity(DiskActivityReading reading) => Led.SetActivity(reading);

    /// <summary>Raised by the lamp button; the host opens Performance -> Disks.</summary>
    public event EventHandler? OpenPerformanceRequested;

    internal Button LedButton => _ledButton;
    internal TextBlock SortModeElement => _sortMode;
    internal bool IsSortModeVisible => _sortMode.Visibility == Visibility.Visible;

    /// <summary>Shows the active sort mode under the total and mirrors it into accessible state.</summary>
    internal void SetSortState(string? activeSortColumn)
    {
        var active = DiskHeaderMenu.IsDiskSortColumn(activeSortColumn);
        var mode = active ? DiskHeaderMenu.SortModeText(activeSortColumn) : string.Empty;
        if (_sortMode.Text != mode) _sortMode.Text = mode;
        _sortMode.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetItemStatus(this, DiskHeaderMenu.SortStateText(activeSortColumn));
        AutomationProperties.SetHelpText(this, DiskHeaderMenu.HeaderMenuHint);
    }

    /// <summary>Gives the lamp button its localized accessible name and tooltip.</summary>
    public void SetOpenPerformanceText(string name, object? tooltip)
    {
        AutomationProperties.SetName(_ledButton, name);
        _ledButton.ToolTip = tooltip;
    }

    private static ControlTemplate CreateLedButtonTemplate()
    {
        const string xaml = """
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                             TargetType="{x:Type Button}">
                <Border Background="{TemplateBinding Background}" CornerRadius="4">
                    <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
                </Border>
            </ControlTemplate>
            """;
        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
    }
}
