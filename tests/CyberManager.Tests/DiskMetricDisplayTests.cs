using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class DiskMetricDisplayTests
{
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task CardShowsActivityAndClearStaleData(AppTheme theme) => OnSta(() =>
    {
        var display = new DiskMetricDisplay();
        ThemeManager.FillResources(display.Resources, theme, AccentTints.DefaultId);
        var snapshot = new DiskTelemetrySnapshot
        {
            Status = DiskMetricsStatus.Ready,
            Combined = new DiskMetrics { ActivePercent = 42.5, ReadBytesPerSecond = 3_000_000,
                WriteBytesPerSecond = 1_000_000, ActiveHistory = [10, 20, 42.5f] }
        };
        display.UpdateMetrics(snapshot);
        var value = Assert.IsType<TextBlock>(display.FindName("FullValue"));
        Assert.Equal($"{42.5:F1}%", value.Text);
        var button = Assert.IsType<DraggableWidgetButton>(display.FindName("ActivityButton"));
        Assert.False(button.IsWindowDragEnabled);
        button.ApplyTemplate();
        Assert.DoesNotContain(button.Template.Triggers.OfType<Trigger>(),
            trigger => trigger.Property == UIElement.IsMouseOverProperty);
        Assert.Contains(DiskMetricFormatting.Rate(3_000_000), System.Windows.Automation.AutomationProperties.GetHelpText(button), StringComparison.Ordinal);
        var graph = Assert.IsType<SparklineControl>(display.FindName("ActivityGraph"));
        Assert.Equal(100, graph.MaxValue);
        Assert.Equal(snapshot.Combined.ActiveHistory, graph.Values);
        display.UpdateMetrics(new DiskTelemetrySnapshot { Status = DiskMetricsStatus.Unavailable });
        Assert.Equal("—", value.Text);
        Assert.Equal(Strings.T("DiskUnavailable"), System.Windows.Automation.AutomationProperties.GetHelpText(button));
        Assert.Empty(Assert.IsType<float[]>(graph.Values));
        var opened = false;
        display.OpenRequested += (_, _) => opened = true;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(opened);
    });

    [Theory]
    [InlineData(900, false)]
    [InlineData(1100, false)]
    [InlineData(1500, true)]
    public Task ToolbarPreservesSearchSpaceAndKeepsMetricsTogether(double width, bool wide) => OnSta(() =>
    {
        var toolbar = new Grid();
        toolbar.ColumnDefinitions.Add(new ColumnDefinition());
        toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        toolbar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        toolbar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var search = new Border { MinWidth = 200, Height = 38 };
        var metrics = new Border { Width = 540, Height = 38 };
        var actions = new Border { Width = 320, Height = 38 };
        Grid.SetColumn(metrics, 1);
        Grid.SetColumn(actions, 2);
        toolbar.Children.Add(search); toolbar.Children.Add(metrics); toolbar.Children.Add(actions);
        toolbar.Measure(new Size(width, 200)); toolbar.Arrange(new Rect(0, 0, width, 200));
        ResponsiveMetricsToolbar.Arrange(toolbar, search, metrics, actions);
        toolbar.Measure(new Size(width, 200)); toolbar.Arrange(new Rect(0, 0, width, 200));
        Assert.True(search.ActualWidth >= 200);
        Assert.Equal(wide ? 0 : 1, Grid.GetRow(metrics));
        Assert.Equal(wide ? 1 : 3, Grid.GetColumnSpan(metrics));
        Assert.Equal(wide ? 540 : width, metrics.ActualWidth, 2);
        Assert.True(search.TranslatePoint(new Point(search.ActualWidth, 0), toolbar).X <= actions.TranslatePoint(new Point(), toolbar).X + 0.01);
    });

    [Fact]
    public Task SharedCardKeepsItsSmallerCaptionAndLampUnlessTheWidgetOverridesThem() => OnSta(() =>
    {
        var display = new DiskMetricDisplay();
        display.Measure(new Size(260, 38));
        display.Arrange(new Rect(0, 0, 260, 38));
        display.UpdateLayout();
        var label = Assert.IsType<TextBlock>(display.FindName("FullLabel"));
        var value = Assert.IsType<TextBlock>(display.FindName("FullValue"));
        var led = Assert.IsType<DiskActivityLed>(display.FindName("FullActivityLed"));
        var graph = Assert.IsType<SparklineControl>(display.FindName("ActivityGraph"));
        Assert.Equal(10.5, display.LabelFontSize);
        Assert.Equal(FontWeights.Bold, display.LabelFontWeight);
        Assert.Equal(8, display.LedSize);
        Assert.Equal(13.5, display.ValueFontSize);
        Assert.Equal(new Thickness(10, 3, 10, 3), display.ContentMargin);
        Assert.Equal(new Thickness(0, 0, 10, 0), display.LabelMargin);
        Assert.Equal(28, display.GraphHeight);
        Assert.Equal(10.5, label.FontSize);
        Assert.Equal(FontWeights.Bold, label.FontWeight);
        Assert.Equal(8, led.LensSize);
        Assert.Equal(13.5, value.FontSize);
        Assert.Equal(28, graph.Height);

        display.LabelFontSize = 11;
        display.LabelFontWeight = FontWeights.SemiBold;
        display.LedSize = 8.4;
        display.ValueFontSize = 19;
        display.ContentMargin = new Thickness(0);
        display.LabelMargin = new Thickness(0, 0, 12, 0);
        display.GraphHeight = 34;
        display.UpdateLayout();
        Assert.Equal(11, label.FontSize);
        Assert.Equal(FontWeights.SemiBold, label.FontWeight);
        Assert.Equal(8.4, led.LensSize, 1);
        Assert.Equal(19, value.FontSize);
        Assert.Equal(34, graph.Height);
    });

    [Fact]
    public Task CardCarriesTheLampAndTheTooltipDescribesItsState() => OnSta(() =>
    {
        var display = new DiskMetricDisplay();
        ThemeManager.FillResources(display.Resources, AppTheme.CyberManager, AccentTints.DefaultId);
        display.UpdateMetrics(new DiskTelemetrySnapshot
        {
            Status = DiskMetricsStatus.Ready,
            Combined = new DiskMetrics { ActivePercent = 42.5, ReadBytesPerSecond = 3_000_000, WriteBytesPerSecond = 1_000_000 }
        });
        var led = Assert.IsType<DiskActivityLed>(display.FindName("FullActivityLed"));
        var button = Assert.IsType<DraggableWidgetButton>(display.FindName("ActivityButton"));
        Assert.Equal(DiskActivityState.Unavailable, led.State);

        // The state line mirrors the lamp, next to the read/write summary already in the tooltip.
        Assert.Contains(Strings.T("DiskIdle"), AutomationProperties.GetHelpText(button), StringComparison.Ordinal);
        display.SetActivity(new DiskActivityReading(true, true, false));
        Assert.Equal(DiskActivityState.Reading, led.State);
        Assert.Equal(DiskActivityState.Reading, display.ActivityState);
        var reading = AutomationProperties.GetHelpText(button);
        Assert.Contains(Strings.T("DiskReading"), reading, StringComparison.Ordinal);
        Assert.Contains(DiskMetricFormatting.Rate(3_000_000), reading, StringComparison.Ordinal);

        display.SetActivity(new DiskActivityReading(true, false, true));
        Assert.Equal(DiskActivityState.Writing, led.State);
        Assert.Contains(Strings.T("DiskWriting"), AutomationProperties.GetHelpText(button), StringComparison.Ordinal);

        display.SetActivity(new DiskActivityReading(true, true, true));
        Assert.Contains(Strings.T("DiskReadingWriting"), AutomationProperties.GetHelpText(button), StringComparison.Ordinal);

        display.SetActivity(default);
        Assert.Equal(DiskActivityState.Unavailable, led.State);
    });

    [Fact]
    public Task CardLampSitsRightOfTheDiskLabel() => OnSta(() =>
    {
        var display = new DiskMetricDisplay();
        ThemeManager.FillResources(display.Resources, AppTheme.CyberManager, AccentTints.DefaultId);
        display.UpdateMetrics(new DiskTelemetrySnapshot
        {
            Status = DiskMetricsStatus.Ready,
            Combined = new DiskMetrics { ActivePercent = 23.8 }
        });
        display.Width = 260;
        display.Height = 38;
        display.Measure(new Size(260, 38));
        display.Arrange(new Rect(0, 0, 260, 38));
        display.UpdateLayout();

        var label = (FrameworkElement)display.FindName("FullLabel");
        var led = (FrameworkElement)display.FindName("FullActivityLed");
        var value = (FrameworkElement)display.FindName("FullValue");
        var labelBounds = label.TransformToAncestor(display).TransformBounds(new Rect(label.RenderSize));
        var ledBounds = led.TransformToAncestor(display).TransformBounds(new Rect(led.RenderSize));
        var valueBounds = value.TransformToAncestor(display).TransformBounds(new Rect(value.RenderSize));
        Assert.True(labelBounds.Width > 0 && ledBounds.Width > 0, "the label or lamp did not lay out");
        Assert.True(labelBounds.Right <= ledBounds.Left + 0.5, "the lamp overlaps the DISK label");
        Assert.True(ledBounds.Left - labelBounds.Right <= 8, "the lamp is not next to the DISK label");
        Assert.True(Math.Abs((ledBounds.Top + ledBounds.Bottom) / 2 - (labelBounds.Top + labelBounds.Bottom) / 2) <= 1.5,
            "the lamp is not on the label's line");
        Assert.True(valueBounds.Top >= labelBounds.Bottom - 0.5, "the value should sit below the label row");
    });

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception ex) { completion.SetException(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
