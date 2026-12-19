using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Markup;
using System.Windows.Automation;
using CyberManager.Common.I18n;
using CyberManager.Core.Engine;

namespace CyberManager.UI.Controls;

/// <summary>A shared, width-constrained hardware summary for the process and performance views.</summary>
public sealed class HardwareOverview : Button
{
    public static readonly DependencyProperty HighlightOnHoverProperty = DependencyProperty.Register(
        nameof(HighlightOnHover), typeof(bool), typeof(HardwareOverview), new PropertyMetadata(true));
    public bool HighlightOnHover { get => (bool)GetValue(HighlightOnHoverProperty); set => SetValue(HighlightOnHoverProperty, value); }
    private SystemMetricsSnapshot? _snapshot;
    private long? _storageBytes;
    private readonly TextBlock _summary = new()
    {
        FontSize = 11, FontWeight = FontWeights.Medium,
        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
    };

    public HardwareOverview()
    {
        Cursor = System.Windows.Input.Cursors.Hand;
        SetResourceReference(FocusVisualStyleProperty, "SuiteFocusVisual");
        Template = (ControlTemplate)XamlReader.Parse("""
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
              <Border x:Name="Frame" CornerRadius="8" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" Padding="{TemplateBinding Padding}">
                <ContentPresenter VerticalAlignment="Center" HorizontalAlignment="Stretch"/>
              </Border>
              <ControlTemplate.Triggers>

                <Trigger Property="IsPressed" Value="True"><Setter TargetName="Frame" Property="Background" Value="{DynamicResource HeaderBgBrush}"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
            """);
        BorderThickness = new Thickness(1);
        Padding = new Thickness(10, 6, 10, 6);
        _summary.Text = Strings.T("CpuEngineSubtitle");
        SetResourceReference(BackgroundProperty, "CardBrush");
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
        Content = grid;
        _summary.SizeChanged += (_, _) => UpdateOverflowHelp();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == IsMouseOverProperty || e.Property == HighlightOnHoverProperty)
            ApplyHoverVisual(HighlightOnHover && IsMouseOver);
    }

    /// <summary>
    /// Button-style hover: the tile lifts from CardBrush to CardSecondaryBrush and the summary
    /// ink brightens to TextBrush, with no accent outline around the badge.
    /// </summary>
    internal void ApplyHoverVisual(bool hovered)
    {
        SetResourceReference(BackgroundProperty, hovered ? "CardSecondaryBrush" : "CardBrush");
        _summary.SetResourceReference(TextBlock.ForegroundProperty, hovered ? "TextBrush" : "SubTextBrush");
    }

    public void UpdateMetrics(SystemMetricsSnapshot snapshot)
    {
        _snapshot = snapshot;
        RefreshSummary();
    }

    public void UpdateStorage(long? totalBytes)
    {
        if (_storageBytes == totalBytes) return;
        _storageBytes = totalBytes;
        RefreshSummary();
    }

    private void RefreshSummary()
    {
        AutomationProperties.SetName(this, Strings.T("SystemInformation"));
        if (_snapshot is not { } snapshot) return;
        var text = Strings.T("SystemInfoSubtitle", snapshot.CpuModelName, snapshot.PhysicalCores,
            snapshot.LogicalProcessors, snapshot.TotalRamGb);
        if (_storageBytes is > 0) text += " • " + Strings.T("HardwareStorageFormat", DiskMetricFormatting.Bytes(_storageBytes.Value));
        if (_summary.Text == text) return;
        _summary.Text = text;
        UpdateOverflowHelp();
    }

    private void UpdateOverflowHelp()
    {
        var text = new FormattedText(_summary.Text, CultureInfo.CurrentCulture, _summary.FlowDirection,
            new Typeface(_summary.FontFamily, _summary.FontStyle, _summary.FontWeight, _summary.FontStretch),
            _summary.FontSize, _summary.Foreground ?? Brushes.Transparent, VisualTreeHelper.GetDpi(_summary).PixelsPerDip);
        var overflow = text.WidthIncludingTrailingWhitespace > _summary.ActualWidth;
        ToolTip = Strings.T("OpenSystemInfoTip") + (overflow ? "\n" + _summary.Text : string.Empty)
            + (_storageBytes is > 0 ? "\n" + Strings.T("HardwareStorageHint") : string.Empty);
    }
}
