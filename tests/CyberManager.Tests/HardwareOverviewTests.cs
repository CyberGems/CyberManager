using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class HardwareOverviewTests
{
    private static readonly string[] CategoryKeys = ["CategoryAllCount", "CategoryAppsCount", "CategoryBgCount"];
    private static readonly int[] Counts = [0, 1, 8, 9, 10, 99, 100, 999, 1000, 99999];

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task HoverUsesTheButtonTileAndInkWithoutAccentOutline(AppTheme theme) => OnSta(() =>
    {
        var control = new HardwareOverview();
        ThemeManager.FillResources(control.Resources, theme, AccentTints.DefaultId);
        control.ApplyTemplate();
        var summary = Assert.IsType<TextBlock>(Assert.IsType<Grid>(control.Content).Children[1]);
        Color ColorOf(string key) => ((SolidColorBrush)control.Resources[key]).Color;

        control.ApplyHoverVisual(false);
        Assert.Equal(ColorOf("CardBrush"), ((SolidColorBrush)control.Background).Color);
        Assert.Equal(ColorOf("BorderBrush"), ((SolidColorBrush)control.BorderBrush).Color);
        Assert.Equal(ColorOf("SubTextBrush"), ((SolidColorBrush)summary.Foreground).Color);

        control.ApplyHoverVisual(true);
        Assert.Equal(ColorOf("CardSecondaryBrush"), ((SolidColorBrush)control.Background).Color);
        Assert.Equal(ColorOf("BorderBrush"), ((SolidColorBrush)control.BorderBrush).Color);
        Assert.Equal(ColorOf("TextBrush"), ((SolidColorBrush)summary.Foreground).Color);
    });

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception exception) { completion.SetException(exception); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task SummaryAdaptsToWidthAndLanguage(AppTheme theme)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var control = new HardwareOverview();
                var invoked = 0;
                control.Click += (_, _) => invoked++;
                control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(1, invoked);
                ThemeManager.FillResources(control.Resources, theme, AccentTints.DefaultId);
                var snapshot = new SystemMetricsSnapshot { CpuModelName = "CyberGems CPU", PhysicalCores = 4,
                    LogicalProcessors = 8, TotalPhysicalBytes = 32L * 1024 * 1024 * 1024 };
                control.ApplyTemplate();
                var summary = Assert.IsType<TextBlock>(Assert.IsType<Grid>(control.Content).Children[1]);
                foreach (var language in Languages.All)
                {
                    using var scope = Strings.UseLanguage(language);
                    var chips = CategoryKeys
                        .Select(key => (Key: key, Button: new RadioButton { FontSize = 11, Padding = new Thickness(12, 5, 12, 5) })).ToArray();
                    foreach (var chip in chips) CategoryChipSizing.ReserveCountWidth(chip.Button, chip.Key);
                    double? reserved = null;
                    foreach (var count in Counts)
                    {
                        foreach (var chip in chips)
                        {
                            chip.Button.Content = Strings.T(chip.Key, count);
                            chip.Button.Measure(new Size(double.PositiveInfinity, 50));
                        }
                        var width = chips.Sum(c => c.Button.DesiredSize.Width);
                        if (reserved.HasValue) Assert.Equal(reserved.Value, width);
                        reserved = width;
                    }
                    control.UpdateMetrics(snapshot);
                    Assert.Equal(Strings.T("SystemInfoSubtitle", snapshot.CpuModelName, 4, 8, 32d), summary.Text);
                    control.Measure(new Size(180, 50)); control.Arrange(new Rect(0, 0, 180, 50)); control.UpdateLayout();
                    Assert.Contains(summary.Text, Assert.IsType<string>(control.ToolTip));
                    Assert.True(summary.ActualWidth < 180);
                    control.Measure(new Size(1000, 50)); control.Arrange(new Rect(0, 0, 1000, 50)); control.UpdateLayout();
                    Assert.Equal(Strings.T("OpenSystemInfoTip"), control.ToolTip);
                    control.UpdateStorage(2_000_000_000_000);
                    Assert.EndsWith(Strings.T("HardwareStorageFormat", "2 TB"), summary.Text);
                    Assert.Contains(Strings.T("HardwareStorageHint"), Assert.IsType<string>(control.ToolTip));
                    control.UpdateStorage(null);
                    Assert.Equal(Strings.T("SystemInfoSubtitle", snapshot.CpuModelName, 4, 8, 32d), summary.Text);
                    Assert.InRange(control.ActualHeight, 1, 50);
                }
                completion.SetResult();
            }
            catch (Exception exception) { completion.SetException(exception); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
