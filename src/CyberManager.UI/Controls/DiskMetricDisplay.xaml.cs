using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using CyberManager.Common.I18n;
using CyberManager.Core.Engine;
using CyberManager.UI.Services;

namespace CyberManager.UI.Controls;

/// <summary>
/// Shared disk activity card: the full card and the widget's expanded disk graph carry the same
/// activity lamp beside the DISK caption and the same tooltip.
/// </summary>
public partial class DiskMetricDisplay : UserControl
{
    public static readonly DependencyProperty ValueWidthProperty = DependencyProperty.Register(
        nameof(ValueWidth), typeof(double), typeof(DiskMetricDisplay), new PropertyMetadata(double.NaN));
    public double ValueWidth { get => (double)GetValue(ValueWidthProperty); set => SetValue(ValueWidthProperty, value); }

    public static readonly DependencyProperty LabelFontSizeProperty = DependencyProperty.Register(
        nameof(LabelFontSize), typeof(double), typeof(DiskMetricDisplay), new PropertyMetadata(10.5));
    public double LabelFontSize { get => (double)GetValue(LabelFontSizeProperty); set => SetValue(LabelFontSizeProperty, value); }

    public static readonly DependencyProperty LabelFontWeightProperty = DependencyProperty.Register(
        nameof(LabelFontWeight), typeof(FontWeight), typeof(DiskMetricDisplay), new PropertyMetadata(FontWeights.Bold));
    public FontWeight LabelFontWeight { get => (FontWeight)GetValue(LabelFontWeightProperty); set => SetValue(LabelFontWeightProperty, value); }

    public static readonly DependencyProperty LedSizeProperty = DependencyProperty.Register(
        nameof(LedSize), typeof(double), typeof(DiskMetricDisplay), new PropertyMetadata(8.0));
    public double LedSize { get => (double)GetValue(LedSizeProperty); set => SetValue(LedSizeProperty, value); }

    public static readonly DependencyProperty ValueFontSizeProperty = DependencyProperty.Register(
        nameof(ValueFontSize), typeof(double), typeof(DiskMetricDisplay), new PropertyMetadata(13.5));
    public double ValueFontSize { get => (double)GetValue(ValueFontSizeProperty); set => SetValue(ValueFontSizeProperty, value); }

    public static readonly DependencyProperty ContentMarginProperty = DependencyProperty.Register(
        nameof(ContentMargin), typeof(Thickness), typeof(DiskMetricDisplay), new PropertyMetadata(new Thickness(10, 3, 10, 3)));
    public Thickness ContentMargin { get => (Thickness)GetValue(ContentMarginProperty); set => SetValue(ContentMarginProperty, value); }

    public static readonly DependencyProperty LabelMarginProperty = DependencyProperty.Register(
        nameof(LabelMargin), typeof(Thickness), typeof(DiskMetricDisplay), new PropertyMetadata(new Thickness(0, 0, 10, 0)));
    public Thickness LabelMargin { get => (Thickness)GetValue(LabelMarginProperty); set => SetValue(LabelMarginProperty, value); }

    public static readonly DependencyProperty GraphHeightProperty = DependencyProperty.Register(
        nameof(GraphHeight), typeof(double), typeof(DiskMetricDisplay), new PropertyMetadata(28.0));
    public double GraphHeight { get => (double)GetValue(GraphHeightProperty); set => SetValue(GraphHeightProperty, value); }
    private readonly MetricToolTipContent _tip;
    private readonly ContentControl _actionHint = new() { Margin = new Thickness(0, 8, 0, 0) };
    private DiskTelemetrySnapshot _snapshot = new();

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
        FullActivityLed.StateChanged += (_, _) => RenderTooltip();
        RefreshLocalization();
    }

    internal DraggableWidgetButton InteractionButton => ActivityButton;

    internal void ApplyInteractionStyle(Style style) => ActivityButton.Style = style;

    public void UpdateMetrics(DiskTelemetrySnapshot snapshot)
    {
        _snapshot = snapshot;
        RenderMetrics();
    }

    /// <summary>Feeds one activity probe to the lamp.</summary>
    public void SetActivity(DiskActivityReading reading) => FullActivityLed.SetActivity(reading);

    internal DiskActivityState ActivityState => FullActivityLed.State;

    public void RefreshLocalization()
    {
        FullLabel.Text = Strings.T("DiskLedLabel");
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
        FullValue.Text = ready ? $"{active:F1}%" : "—";
        Heat.Opacity = ready ? active / 100 * 0.18 : 0;
        ActivityGraph.UpdateHistory(ready ? disk.ActiveHistory : [], null, disk, DiskMetricsCollector.SampleInterval);
        RenderTooltip();
    }

    private void RenderTooltip()
    {
        var ready = _snapshot.Status == DiskMetricsStatus.Ready;
        var disk = _snapshot.Combined;
        var value = ready ? $"{Math.Clamp(disk.ActivePercent, 0, 100):F1}%" : "—";
        var detail = ready
            ? Strings.T("DiskMetricSummary", DiskMetricFormatting.Rate(disk.ReadBytesPerSecond), DiskMetricFormatting.Rate(disk.WriteBytesPerSecond))
              + "\n" + Strings.T(DiskActivityLed.StateLabelKey(ActivityState))
            : Strings.T(_snapshot.Status == DiskMetricsStatus.WarmingUp ? "DiskWarmingUp" : "DiskUnavailable");
        _tip.SetContent(Strings.T("DiskActivity"), value,
            TryFindResource("DiskBrush") as Brush ?? SystemColors.ControlTextBrush, detail);
        AutomationProperties.SetHelpText(ActivityButton, detail);
    }

    private void ActivityButton_Click(object sender, RoutedEventArgs e) => OpenRequested?.Invoke(this, e);
}
