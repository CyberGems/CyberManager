using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using CyberManager.Common.I18n;
using CyberManager.Core.Engine;

namespace CyberManager.UI.Controls;

/// <summary>A shared, width-constrained hardware summary for the process and performance views.</summary>
public sealed class HardwareOverview : Border
{
    private readonly TextBlock _summary = new()
    {
        FontSize = 11, FontWeight = FontWeights.Medium,
        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
    };

    public HardwareOverview()
    {
        CornerRadius = new CornerRadius(8);
        BorderThickness = new Thickness(1);
        Padding = new Thickness(10, 6, 10, 6);
        _summary.Text = Strings.T("CpuEngineSubtitle");
        SetResourceReference(BackgroundProperty, "CardSecondaryBrush");
        SetResourceReference(BorderBrushProperty, "BorderBrush");
        _summary.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var icon = new Path
        {
            Data = Geometry.Parse("M 4 4 H 20 V 20 H 4 Z M 9 2 V 4 M 15 2 V 4 M 9 20 V 22 M 15 20 V 22 M 2 9 H 4 M 20 9 H 22 M 2 15 H 4 M 20 15 H 22"),
            StrokeThickness = 1.4, Width = 13, Height = 13, Stretch = Stretch.Uniform,
            Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center
        };
        icon.SetResourceReference(Shape.StrokeProperty, "TextBrush");
        grid.Children.Add(icon);
        Grid.SetColumn(_summary, 1);
        grid.Children.Add(_summary);
        Child = grid;
        _summary.SizeChanged += (_, _) => UpdateOverflowHelp();
    }

    public void UpdateMetrics(SystemMetricsSnapshot snapshot)
    {
        var text = Strings.T("SystemInfoSubtitle", snapshot.CpuModelName, snapshot.PhysicalCores,
            snapshot.LogicalProcessors, snapshot.TotalRamGb);
        if (_summary.Text == text) return;
        _summary.Text = text;
        UpdateOverflowHelp();
    }

    private void UpdateOverflowHelp()
    {
        var text = new FormattedText(_summary.Text, CultureInfo.CurrentCulture, _summary.FlowDirection,
            new Typeface(_summary.FontFamily, _summary.FontStyle, _summary.FontWeight, _summary.FontStretch),
            _summary.FontSize, _summary.Foreground ?? Brushes.Transparent, VisualTreeHelper.GetDpi(_summary).PixelsPerDip);
        ToolTip = text.WidthIncludingTrailingWhitespace > _summary.ActualWidth ? _summary.Text : null;
    }
}
