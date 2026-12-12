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
public class HardwareOverviewTests
{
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
                ThemeManager.FillResources(control.Resources, theme, AccentTints.DefaultId);
                var snapshot = new SystemMetricsSnapshot { CpuModelName = "CyberGems CPU", PhysicalCores = 4,
                    LogicalProcessors = 8, TotalPhysicalBytes = 32L * 1024 * 1024 * 1024 };
                var summary = Assert.IsType<TextBlock>(Assert.IsType<Grid>(control.Child).Children[1]);
                foreach (var language in Languages.All)
                {
                    using var scope = Strings.UseLanguage(language);
                    control.UpdateMetrics(snapshot);
                    Assert.Equal(Strings.T("SystemInfoSubtitle", snapshot.CpuModelName, 4, 8, 32d), summary.Text);
                    control.Measure(new Size(180, 50)); control.Arrange(new Rect(0, 0, 180, 50)); control.UpdateLayout();
                    Assert.Equal(summary.Text, control.ToolTip);
                    Assert.True(summary.ActualWidth < 180);
                    control.Measure(new Size(1000, 50)); control.Arrange(new Rect(0, 0, 1000, 50)); control.UpdateLayout();
                    Assert.Null(control.ToolTip);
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
