using System.Globalization;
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
public class CompactHeaderFitTests
{
    private static readonly bool[] UpdateStates = [false, true];
    private static readonly double[] Widths = [500, 536, 560];

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task NarrowTitlebarKeepsMetricPillsInsideAndHidesTheDiskCaption(AppTheme theme) => OnSta(() =>
    {
        var previousLanguage = Strings.Current;
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            var resources = new ResourceDictionary
            {
                ["SuiteFocusVisual"] = new Style(typeof(Control)),
                ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
            };
            ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
            var view = new CompactProcessView(resources) { FontFamily = new FontFamily("Segoe UI") };
            var disk = (DiskMetricDisplay)view.FindName("DiskMetricChip");
            var updatePill = (UpdateAvailableButton)view.FindName("UpdatePill");
            var diskLabel = (TextBlock)disk.FindName("CompactLabel");

            foreach (var language in Languages.All)
            {
                using var languageScope = Strings.UseLanguage(language);
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language.Code);
                view.ApplyLanguage();
                disk.RefreshLocalization();

                foreach (var showUpdate in UpdateStates)
                {
                    updatePill.SetUpdate(showUpdate ? "9.9.9" : null);
                    foreach (var width in Widths)
                    {
                        view.SetSystemMetrics(100, 100, 16, "CyberGems", 32);
                        disk.UpdateMetrics(new DiskTelemetrySnapshot
                        {
                            Status = DiskMetricsStatus.Ready,
                            Combined = new DiskMetrics { ActivePercent = 100 }
                        });
                        view.Width = width;
                        view.Measure(new Size(width, 400));
                        view.Arrange(new Rect(0, 0, width, 400));
                        view.UpdateLayout();

                        var bar = (FrameworkElement)view.FindName("CompactTitleBar");
                        var branding = (FrameworkElement)view.FindName("BrandingPanel");
                        var metrics = (FrameworkElement)view.FindName("CompactMetricsPanel");
                        var actions = (FrameworkElement)view.FindName("CompactTitleBarActions");
                        var cpu = (FrameworkElement)view.FindName("CompactCpuMetricHost");
                        var ram = (FrameworkElement)view.FindName("CompactRamMetricHost");

                        Rect Bounds(FrameworkElement element) =>
                            element.TransformToAncestor(view).TransformBounds(new Rect(element.RenderSize));

                        var barBounds = Bounds(bar);
                        var brandBounds = Bounds(branding);
                        var metricsBounds = Bounds(metrics);
                        var actionsBounds = Bounds(actions);
                        var label = $"{language.Code} width={width} update={showUpdate}";
                        var expectedLabel = width >= 536;
                        Assert.Equal(expectedLabel ? Visibility.Visible : Visibility.Collapsed, diskLabel.Visibility);

                        Assert.True(brandBounds.Right <= metricsBounds.Left + 0.5, $"{label}: metrics overlap branding");
                        Assert.True(metricsBounds.Right <= actionsBounds.Left + 0.5, $"{label}: metrics overlap actions");
                        Assert.True(metricsBounds.Left >= barBounds.Left - 0.5 && metricsBounds.Right <= barBounds.Right + 0.5,
                            $"{label}: metrics overflow the title bar");
                        Assert.True(actionsBounds.Right <= barBounds.Right + 0.5, $"{label}: actions overflow the title bar");

                        foreach (var pill in new FrameworkElement[] { cpu, ram, disk })
                        {
                            var pillBounds = Bounds(pill);
                            Assert.True(pillBounds.Width > 0 && pillBounds.Height > 0, $"{label}: empty pill");
                            Assert.True(pillBounds.Left >= metricsBounds.Left - 0.5 && pillBounds.Right <= metricsBounds.Right + 0.5,
                                $"{label}: pill overflows the metrics group");
                        }
                    }
                }
            }
        }
        finally
        {
            Strings.Current = previousLanguage;
            CultureInfo.CurrentCulture = previousCulture;
        }
    });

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
