using System.Windows;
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
    [InlineData(AppTheme.CyberManager, false)]
    [InlineData(AppTheme.CyberManager, true)]
    [InlineData(AppTheme.Gray, false)]
    [InlineData(AppTheme.Gray, true)]
    [InlineData(AppTheme.Light, false)]
    [InlineData(AppTheme.Light, true)]
    public Task CardAndChipShowActivityAndClearStaleData(AppTheme theme, bool compact) => OnSta(() =>
    {
        var display = new DiskMetricDisplay { IsCompact = compact };
        ThemeManager.FillResources(display.Resources, theme, AccentTints.DefaultId);
        var snapshot = new DiskTelemetrySnapshot
        {
            Status = DiskMetricsStatus.Ready,
            Combined = new DiskMetrics { ActivePercent = 42.5, ReadBytesPerSecond = 3_000_000,
                WriteBytesPerSecond = 1_000_000, ActiveHistory = [10, 20, 42.5f] }
        };
        display.UpdateMetrics(snapshot);
        var value = Assert.IsType<TextBlock>(display.FindName(compact ? "CompactValue" : "FullValue"));
        Assert.Equal($"{42.5:F1}%", value.Text);
        var button = Assert.IsType<DraggableWidgetButton>(display.FindName("ActivityButton"));
        Assert.False(button.IsWindowDragEnabled);
        button.ApplyTemplate();
        Assert.DoesNotContain(button.Template.Triggers.OfType<Trigger>(),
            trigger => trigger.Property == UIElement.IsMouseOverProperty);
        Assert.Contains(DiskMetricFormatting.Rate(3_000_000), System.Windows.Automation.AutomationProperties.GetHelpText(button), StringComparison.Ordinal);
        var graph = Assert.IsType<SparklineControl>(display.FindName("ActivityGraph"));
        Assert.Equal(100, graph.MaxValue);
        if (!compact) Assert.Equal(snapshot.Combined.ActiveHistory, graph.Values);
        display.UpdateMetrics(new DiskTelemetrySnapshot { Status = DiskMetricsStatus.Unavailable });
        Assert.Equal("—", value.Text);
        Assert.Equal(Strings.T("DiskUnavailable"), System.Windows.Automation.AutomationProperties.GetHelpText(button));
        if (!compact) Assert.Empty(Assert.IsType<float[]>(graph.Values));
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
