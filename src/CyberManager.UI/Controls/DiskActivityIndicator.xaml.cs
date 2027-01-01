using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using CyberManager.Common.I18n;
using CyberManager.Core.Engine;

namespace CyberManager.UI.Controls;

/// <summary>
/// Widget disk pill: the activity lamp, its label and the read/write tooltip. The lamp follows
/// the fast activity probe (see <see cref="DiskActivityLed"/>); the 500 ms metrics snapshot only
/// feeds the rates in the tooltip.
/// </summary>
public partial class DiskActivityIndicator : UserControl
{
    private readonly MetricToolTipContent _tip;
    private readonly ContentControl _actionHint = new() { Margin = new Thickness(0, 8, 0, 0) };
    private DiskTelemetrySnapshot _snapshot = new();

    public DiskActivityIndicator()
    {
        InitializeComponent();
        var tip = MetricToolTipContent.Create(out _tip);
        tip.Content = null;
        var panel = new StackPanel();
        panel.Children.Add(_tip);
        panel.Children.Add(_actionHint);
        tip.Content = panel;
        ActivityButton.ToolTip = tip;
        Led.StateChanged += (_, _) => UpdateVisuals();
        RefreshLocalization();
    }

    public event RoutedEventHandler Click
    {
        add => ActivityButton.Click += value;
        remove => ActivityButton.Click -= value;
    }

    internal DraggableWidgetButton InteractionButton => ActivityButton;

    internal void ApplyInteractionStyle(Style style) => ActivityButton.Style = style;

    /// <summary>Feeds one activity probe to the lamp.</summary>
    public void SetActivity(DiskActivityReading reading) => Led.SetActivity(reading);

    public DiskActivityState State => Led.State;

    public void UpdateMetrics(DiskTelemetrySnapshot snapshot)
    {
        _snapshot = snapshot;
        UpdateVisuals();
    }

    public void RefreshLocalization()
    {
        LedLabel.Text = Strings.T("DiskLedLabel");
        _actionHint.Content = HotkeyToolTipContent.WithShortcut(Strings.T("OpenDiskPerformance"), KeyboardShortcuts.Disks);
        AutomationProperties.SetName(ActivityButton, Strings.T("OpenDiskPerformance"));
        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        var disk = _snapshot.Combined;
        var ready = _snapshot.Status == DiskMetricsStatus.Ready;
        var state = Led.State;
        var active = state is DiskActivityState.Reading or DiskActivityState.Writing or DiskActivityState.ReadingAndWriting;

        var detail = ready
            ? Strings.T("DiskLedRates", DiskMetricFormatting.Rate(disk.ReadBytesPerSecond), DiskMetricFormatting.Rate(disk.WriteBytesPerSecond)) + "\n" +
              Strings.T(state switch
              {
                  DiskActivityState.ReadingAndWriting => "DiskReadingWriting",
                  DiskActivityState.Reading => "DiskReading",
                  DiskActivityState.Writing => "DiskWriting",
                  _ => "DiskIdle"
              })
            : Strings.T(_snapshot.Status == DiskMetricsStatus.WarmingUp ? "DiskWarmingUp" : "DiskUnavailable");
        _tip.SetContent(Strings.T("DiskActivity"), ready ? $"{disk.ActivePercent:F1}%" : "—",
            active ? new SolidColorBrush(Led.CurrentColor) : TryFindResource("SubTextBrush") as Brush ?? Brushes.Gray,
            detail);
        AutomationProperties.SetHelpText(ActivityButton, detail);
    }
}
