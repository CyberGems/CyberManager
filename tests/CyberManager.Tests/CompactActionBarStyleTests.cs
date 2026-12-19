using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using CyberManager.Common.Models;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class CompactActionBarStyleTests
{
    private static readonly string[] MetricPillNames = ["CompactCpuMetricHost", "CompactRamMetricHost", "DiskMetricChip"];
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task ActionBarButtonsShareTheBrightCardTileAndTitlebarStates(AppTheme theme) => OnSta(() =>
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
        };
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
        var view = new CompactProcessView(resources) { FontFamily = new FontFamily("Segoe UI") };
        view.Measure(new Size(560, 360));
        view.Arrange(new Rect(0, 0, 560, 360));
        view.UpdateLayout();

        Color ColorOf(string key) => ((SolidColorBrush)resources[key]).Color;

        var plainButtons = new Button[]
        {
            (Button)view.FindName("NewTaskButton"),
            (Button)view.FindName("RefreshButton"),
            (Button)view.FindName("CategoryFilterButton"),
            (Button)view.FindName("EndTaskButton"),
            (Button)view.FindName("RestartButton")
        };
        foreach (var button in plainButtons)
        {
            Assert.Equal(ColorOf("CardBrush"), ((SolidColorBrush)button.Background).Color);
            Assert.Equal(ColorOf("TextBrush"), ((SolidColorBrush)button.Foreground).Color);
            Assert.Equal(ColorOf("CardBrush"), BorderBackground(button));
        }

        var pause = (ToggleButton)view.FindName("PauseDetectionButton");
        var pauseIcon = (System.Windows.Shapes.Path)view.FindName("PauseDetectionIcon");
        Assert.Equal(ColorOf("CardBrush"), BorderBackground(pause));
        Assert.Equal(ColorOf("TextBrush"), ((SolidColorBrush)pause.Foreground).Color);
        Assert.Equal(ColorOf("TextBrush"), ((SolidColorBrush)pauseIcon.Fill).Color);

        view.SetDetectionPaused(true);
        view.UpdateLayout();
        Assert.Equal(ColorOf("AccentGlowBrush"), BorderBackground(pause));
        Assert.Equal(ColorOf("AccentBrush"), ((SolidColorBrush)pause.Foreground).Color);
        Assert.Equal(ColorOf("AccentBrush"), ((SolidColorBrush)pauseIcon.Fill).Color);

        view.SetDetectionPaused(false);
        view.UpdateLayout();
        Assert.Equal(ColorOf("CardBrush"), BorderBackground(pause));
        Assert.Equal(ColorOf("TextBrush"), ((SolidColorBrush)pauseIcon.Fill).Color);

        var heavy = (ToggleButton)view.FindName("HeavyFilterToggle");
        view.SetHeavyFilter(true);
        view.UpdateLayout();
        Assert.Equal(ColorOf("AccentGlowBrush"), BorderBackground(heavy));
        Assert.Equal(ColorOf("AccentBrush"), ((SolidColorBrush)heavy.Foreground).Color);

        view.SetHeavyFilter(false);
        view.UpdateLayout();
        Assert.Equal(ColorOf("CardBrush"), BorderBackground(heavy));
        Assert.Equal(ColorOf("TextBrush"), ((SolidColorBrush)heavy.Foreground).Color);

        var group = (ToggleButton)view.FindName("GroupToggleButton");
        view.SetGroupByApp(true);
        view.UpdateLayout();
        Assert.Equal(ColorOf("AccentGlowBrush"), BorderBackground(group));
        Assert.Equal(ColorOf("AccentBrush"), ((SolidColorBrush)group.Foreground).Color);

        view.SetGroupByApp(false);
        view.UpdateLayout();
        Assert.Equal(ColorOf("CardBrush"), BorderBackground(group));
        Assert.Equal(ColorOf("TextBrush"), ((SolidColorBrush)group.Foreground).Color);

        var systemFilter = (ToggleButton)view.FindName("SystemFilterToggleButton");
        view.SetHideSystemProcesses(true);
        view.UpdateLayout();
        Assert.Equal(ColorOf("AccentGlowBrush"), BorderBackground(systemFilter));
        Assert.Equal(ColorOf("AccentBrush"), ((SolidColorBrush)systemFilter.Foreground).Color);

        view.SetHideSystemProcesses(false);
        view.UpdateLayout();
        Assert.Equal(ColorOf("CardBrush"), BorderBackground(systemFilter));
        Assert.Equal(ColorOf("TextBrush"), ((SolidColorBrush)systemFilter.Foreground).Color);

        var widgetToggle = (ToggleButton)view.FindName("WidgetToggleButton");
        view.SetWidgetVisible(true);
        view.UpdateLayout();
        Assert.Equal(ColorOf("AccentGlowBrush"), BorderBackground(widgetToggle));
        Assert.Equal(ColorOf("AccentBrush"), ((SolidColorBrush)widgetToggle.Foreground).Color);

        view.SetWidgetVisible(false);
        view.UpdateLayout();
        Assert.Equal(Colors.Transparent, BorderBackground(widgetToggle));
        Assert.Equal(ColorOf("SubTextBrush"), ((SolidColorBrush)widgetToggle.Foreground).Color);

        var category = (Button)view.FindName("CategoryFilterButton");
        var categoryIcon = (System.Windows.Shapes.Path)view.FindName("CategoryFilterIcon");
        view.UpdateCategoryFilterState(ProcessCategoryFilter.Applications, 12, 4, 8);
        view.UpdateLayout();
        Assert.Equal(ColorOf("AccentGlowBrush"), BorderBackground(category));
        Assert.Equal(ColorOf("AccentBrush"), ((SolidColorBrush)categoryIcon.Fill).Color);
        Assert.Null(categoryIcon.Stroke);

        view.UpdateCategoryFilterState(ProcessCategoryFilter.All, 12, 4, 8);
        view.UpdateLayout();
        Assert.Equal(ColorOf("CardBrush"), BorderBackground(category));
        Assert.Equal(ColorOf("TextBrush"), ((SolidColorBrush)categoryIcon.Fill).Color);

        var endTaskIcon = Assert.IsType<System.Windows.Shapes.Path>(((Button)view.FindName("EndTaskButton")).Content);
        Assert.Equal(ColorOf("DangerBrush"), ((SolidColorBrush)endTaskIcon.Fill).Color);
        Assert.Null(endTaskIcon.Stroke);
    });

    [Fact]
    public Task MetricPillsShareHandCursorAndHoverScale() => OnSta(() =>
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
        };
        ThemeManager.FillResources(resources, AppTheme.CyberManager, AccentTints.DefaultId);
        var view = new CompactProcessView(resources) { FontFamily = new FontFamily("Segoe UI") };
        view.Measure(new Size(560, 360));
        view.Arrange(new Rect(0, 0, 560, 360));
        view.UpdateLayout();

        foreach (var name in MetricPillNames)
        {
            var pill = (FrameworkElement)view.FindName(name);
            Assert.Equal(System.Windows.Input.Cursors.Hand, pill.Cursor);
            pill.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0)
            {
                RoutedEvent = System.Windows.Input.Mouse.MouseEnterEvent
            });
            Assert.IsType<ScaleTransform>(pill.RenderTransform);
        }

        view.SetWidgetToggleHint("Widget flotante (Visible)", "Alt+Shift+F1");
        var widget = (ToggleButton)view.FindName("WidgetToggleButton");
        Assert.Equal("Widget flotante (Visible)", System.Windows.Automation.AutomationProperties.GetName(widget));
        Assert.NotNull(widget.ToolTip);
    });

    private static Color BorderBackground(Control control)
    {
        control.ApplyTemplate();
        var border = Assert.IsType<Border>(control.Template.FindName("Bd", control));
        return ((SolidColorBrush)border.Background).Color;
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
