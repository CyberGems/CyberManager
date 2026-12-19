using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using CyberManager.Common.I18n;
using CyberManager.Core.Engine;
using CyberManager.UI.Services;

namespace CyberManager.UI.Controls;

/// <summary>Shared disk activity card and compact chip; the widget retains its independent LED.</summary>
public partial class DiskMetricDisplay : UserControl
{
    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact), typeof(bool), typeof(DiskMetricDisplay), new PropertyMetadata(false));
    public static readonly DependencyProperty ValueWidthProperty = DependencyProperty.Register(
        nameof(ValueWidth), typeof(double), typeof(DiskMetricDisplay), new PropertyMetadata(double.NaN));
    public double ValueWidth { get => (double)GetValue(ValueWidthProperty); set => SetValue(ValueWidthProperty, value); }
    private readonly MetricToolTipContent _tip;
    private readonly ContentControl _actionHint = new() { Margin = new Thickness(0, 8, 0, 0) };
    private DiskTelemetrySnapshot _snapshot = new();

    public bool IsCompact { get => (bool)GetValue(IsCompactProperty); set => SetValue(IsCompactProperty, value); }
    public event RoutedEventHandler? OpenRequested;

    public DiskMetricDisplay()
    {
        InitializeComponent();
        var tip = MetricToolTipContent.Create(out _tip);
        tip.Content = null;
        var panel = new StackPanel();
        panel.Children.Add(_tip);
        panel.Children.Add(_actionHint);
        tip.Content = panel;
        ActivityButton.ToolTip = tip;
        RefreshLocalization();
    }

    internal DraggableWidgetButton InteractionButton => ActivityButton;

    private bool _compactLabelAbbreviated;

    /// <summary>Compact "DISK" caption; the compact header abbreviates it to its initial at narrow widths.</summary>
    internal TextBlock CompactLabelElement => CompactLabel;

    /// <summary>
    /// Abbreviates the compact caption to the initial of the localized label (D for DISK, DISQUE,
    /// DISCO, F for FESTPLATTE) when the compact title bar has no room for the full word.
    /// </summary>
    internal void SetCompactLabelAbbreviated(bool abbreviated)
    {
        if (_compactLabelAbbreviated == abbreviated) return;
        _compactLabelAbbreviated = abbreviated;
        ApplyCompactLabelText();
    }

    private void ApplyCompactLabelText() =>
        CompactLabel.Text = MetricPillLabel.Caption(Strings.T("DiskLedLabel"), _compactLabelAbbreviated);

    internal void ApplyInteractionStyle(Style style) => ActivityButton.Style = style;

    public void UpdateMetrics(DiskTelemetrySnapshot snapshot)
    {
        _snapshot = snapshot;
        RenderMetrics();
    }

    public void RefreshLocalization()
    {
        FullLabel.Text = Strings.T("DiskLedLabel");
        ApplyCompactLabelText();
        _actionHint.Content = HotkeyToolTipContent.WithShortcut(Strings.T("OpenDiskPerformance"), KeyboardShortcuts.Disks);
        AutomationProperties.SetName(ActivityButton, Strings.T("OpenDiskPerformance"));
        AutomationProperties.SetAcceleratorKey(ActivityButton, KeyboardShortcuts.Disks);
        RenderMetrics();
    }

    private void RenderMetrics()
    {
        var ready = _snapshot.Status == DiskMetricsStatus.Ready;
        var disk = _snapshot.Combined;
        var active = Math.Clamp(disk.ActivePercent, 0, 100);
        var value = ready ? $"{active:F1}%" : "—";
        FullValue.Text = CompactValue.Text = value;
        Heat.Opacity = ready ? active / 100 * 0.18 : 0;
        if (!IsCompact)
            ActivityGraph.UpdateHistory(ready ? disk.ActiveHistory : [], null, disk, DiskMetricsCollector.SampleInterval);
        var detail = ready
            ? Strings.T("DiskMetricSummary", DiskMetricFormatting.Rate(disk.ReadBytesPerSecond), DiskMetricFormatting.Rate(disk.WriteBytesPerSecond))
            : Strings.T(_snapshot.Status == DiskMetricsStatus.WarmingUp ? "DiskWarmingUp" : "DiskUnavailable");
        _tip.SetContent(Strings.T("DiskActivity"), value,
            TryFindResource("DiskBrush") as Brush ?? SystemColors.ControlTextBrush, detail);
        AutomationProperties.SetHelpText(ActivityButton, detail);
    }

    private void ActivityButton_Click(object sender, RoutedEventArgs e) => OpenRequested?.Invoke(this, e);
}
