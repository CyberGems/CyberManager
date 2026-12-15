using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class CompactMetricLayoutTests
{
    private static readonly double[] Widths = [500, 560, 700];
    private static readonly double[] Percentages = [0, 9.9, 10, 99.9, 100];
    private static readonly string[] MetricNames = ["CompactCpuMetricHost", "CompactRamMetricHost", "DiskMetricChip", "SettingsButton"];

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task PercentagesKeepTheirBoundsAndFitTheTitlebar(AppTheme theme) => OnSta(() =>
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
            foreach (var language in Languages.All)
            {
                using var languageScope = Strings.UseLanguage(language);
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language.Code);
                view.ApplyLanguage(); disk.RefreshLocalization();
                foreach (var width in Widths)
                {
                    Rect[]? baseline = null;
                    foreach (var value in Percentages)
                    {
                        view.SetSystemMetrics(value, value, 8, "CyberGems", 16);
                        disk.UpdateMetrics(new DiskTelemetrySnapshot { Status = DiskMetricsStatus.Ready, Combined = new DiskMetrics { ActivePercent = value } });
                        view.Measure(new Size(width, 400));
                        view.Arrange(new Rect(0, 0, width, 400)); view.UpdateLayout();
                        var names = MetricNames;
                        var bounds = names.Select(name => (FrameworkElement)view.FindName(name))
                            .Select(element => element.TransformToAncestor(view).TransformBounds(new Rect(element.RenderSize))).ToArray();
                        baseline ??= bounds;
                        for (var index = 0; index < bounds.Length; index++)
                        {
                            Assert.Equal(baseline[index].X, bounds[index].X, 5);
                            Assert.Equal(baseline[index].Width, bounds[index].Width, 5);
                            if (index > 0) Assert.True(bounds[index].Left >= bounds[index - 1].Right, $"{language.Code} at {width}: {names[index]} overlaps");
                        }
                        foreach (var text in new[] { (TextBlock)view.FindName("CompactCpuText"), (TextBlock)view.FindName("CompactRamText"), (TextBlock)disk.FindName("CompactValue") })
                        {
                            var probe = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight };
                            Typography.SetNumeralAlignment(probe, FontNumeralAlignment.Tabular);
                            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                            Assert.True(probe.DesiredSize.Width <= text.ActualWidth + 0.5, $"Clipped percentage: {language.Code} {text.Text}");
                        }
                    }
                }
            }
        }
        finally { Strings.Current = previousLanguage; CultureInfo.CurrentCulture = previousCulture; }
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
