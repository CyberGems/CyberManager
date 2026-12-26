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
    // 500 is the compact window minimum, 560 still abbreviates, 700 leaves room for full captions.
    private static readonly double[] Widths = [500, 536, 560, 700];

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task NarrowTitlebarAbbreviatesMetricPillsToTheirInitials(AppTheme theme) => OnSta(() =>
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
            var cpuLabel = (TextBlock)view.FindName("CompactCpuLabel");
            var ramLabel = (TextBlock)view.FindName("CompactRamLabel");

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
                        var title = (TextBlock)view.FindName("CompactBrandTitle");

                        Rect Bounds(FrameworkElement element) =>
                            element.TransformToAncestor(view).TransformBounds(new Rect(element.RenderSize));

                        var barBounds = Bounds(bar);
                        var brandBounds = Bounds(branding);
                        var metricsBounds = Bounds(metrics);
                        var actionsBounds = Bounds(actions);
                        var label = $"{language.Code} width={width} update={showUpdate}";
                        // The compact title bar spans the view width minus the 6px root padding and
                        // the 2px title-bar margins; below 580 DIP the pills switch to initials.
                        var abbreviated = bar.ActualWidth < 580;

                        string Caption(string key)
                        {
                            var full = Strings.T(key);
                            return abbreviated ? full.Trim()[..1].ToUpperInvariant() : full;
                        }

                        Assert.Equal(Caption("Cpu"), cpuLabel.Text);
                        Assert.Equal(Caption("Ram"), ramLabel.Text);
                        Assert.Equal(Caption("DiskLedLabel"), diskLabel.Text);
                        Assert.Equal(Visibility.Visible, diskLabel.Visibility);

                        Assert.True(brandBounds.Right <= metricsBounds.Left + 0.5, $"{label}: metrics overlap branding");
                        Assert.True(metricsBounds.Right <= actionsBounds.Left + 0.5, $"{label}: metrics overlap actions");
                        Assert.True(metricsBounds.Left >= barBounds.Left - 0.5 && metricsBounds.Right <= barBounds.Right + 0.5,
                            $"{label}: metrics overflow the title bar");
                        Assert.True(actionsBounds.Right <= barBounds.Right + 0.5, $"{label}: actions overflow the title bar");

                        // The wordmark appears only where the bar has room for it at full width;
                        // narrow widths collapse it instead of clipping or squeezing the metrics.
                        if (width >= 700)
                        {
                            Assert.Equal(Visibility.Visible, title.Visibility);
                            // DesiredSize includes the TextBlock margin, so compare against the
                            // rendered text width plus that margin to detect any clipping.
                            var titleLayoutWidth = title.ActualWidth + title.Margin.Left + title.Margin.Right;
                            Assert.True(titleLayoutWidth >= title.DesiredSize.Width - 0.5,
                                $"{label}: title is clipped (actual={title.ActualWidth:F1}, desired={title.DesiredSize.Width:F1}, bar={bar.ActualWidth:F1}, brand={brandBounds.Width:F1}, metrics={metricsBounds.Width:F1}, actions={actionsBounds.Width:F1})");
                            Assert.Equal(TextTrimming.None, title.TextTrimming);
                            Assert.True(brandBounds.Right + 10 <= metricsBounds.Left + 0.5, $"{label}: title is glued to the metrics");
                        }
                        else
                        {
                            Assert.Equal(Visibility.Collapsed, title.Visibility);
                            Assert.Equal(0, title.ActualWidth);
                        }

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

    [Fact]
    public Task TitleVisibilityDoesNotFlickerWhileResizing() => OnSta(() =>
    {
        var previousLanguage = Strings.Current;
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            var view = new CompactProcessView(CreateHeaderResources()) { FontFamily = new FontFamily("Segoe UI") };
            VerifyCompactHeaderSweep(view, "dpi=current", step: 2, checkDescending: true);
        }
        finally
        {
            Strings.Current = previousLanguage;
            CultureInfo.CurrentCulture = previousCulture;
        }
    });

    [Fact]
    public Task TitleVisibilityIsStableAt125And150PercentDpi() => OnSta(() =>
    {
        var previousLanguage = Strings.Current;
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            var at125 = VerifyCompactHeaderSweep(
                new CompactProcessView(CreateHeaderResources(), pixelsPerDipOverride: 1.25) { FontFamily = new FontFamily("Segoe UI") },
                "dpi=1.25", step: 4, checkDescending: true);
            var at150 = VerifyCompactHeaderSweep(
                new CompactProcessView(CreateHeaderResources(), pixelsPerDipOverride: 1.5) { FontFamily = new FontFamily("Segoe UI") },
                "dpi=1.50", step: 4, checkDescending: true);

            Assert.Equal(at125.Count, at150.Count);
            foreach (var pair in at125)
            {
                Assert.True(at150.TryGetValue(pair.Key, out var highWidth) && Math.Abs(pair.Value - highWidth) < 0.01,
                    $"{pair.Key}: title appears at a different width at 150% DPI ({pair.Value:F0} vs {highWidth:F0})");
            }
        }
        finally
        {
            Strings.Current = previousLanguage;
            CultureInfo.CurrentCulture = previousCulture;
        }
    });

    private static ResourceDictionary CreateHeaderResources()
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
        };
        ThemeManager.FillResources(resources, AppTheme.CyberManager, AccentTints.DefaultId);
        return resources;
    }

    /// <summary>
    /// Sweeps the compact header widths in one direction (or both) for every language and
    /// update state. Fails on any visible -> hidden transition while widening, hidden ->
    /// visible transition while narrowing, clipped wordmark, or missing gap to the metrics.
    /// Returns the first visible width per language/update case so DPI tests can compare scales.
    /// </summary>
    private static Dictionary<string, double> VerifyCompactHeaderSweep(
        CompactProcessView view, string context, double step, bool checkDescending)
    {
        var disk = (DiskMetricDisplay)view.FindName("DiskMetricChip");
        var updatePill = (UpdateAvailableButton)view.FindName("UpdatePill");
        var title = (TextBlock)view.FindName("CompactBrandTitle");
        var branding = (FrameworkElement)view.FindName("BrandingPanel");
        var metrics = (FrameworkElement)view.FindName("CompactMetricsPanel");
        var bar = (FrameworkElement)view.FindName("CompactTitleBar");
        var actions = (FrameworkElement)view.FindName("CompactTitleBarActions");

        void LayoutAt(double width)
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
        }

        Rect Bounds(FrameworkElement element) =>
            element.TransformToAncestor(view).TransformBounds(new Rect(element.RenderSize));

        string Diagnostics() =>
            $"(bar={bar.ActualWidth:F1}, brand={branding.ActualWidth:F1}, metrics={metrics.ActualWidth:F1}, " +
            $"actions={actions.ActualWidth:F1}, titleActual={title.ActualWidth:F1}, titleDesired={title.DesiredSize.Width:F1})";

        void AssertTitleFits(string label)
        {
            var brandBounds = Bounds(branding);
            var metricsBounds = Bounds(metrics);
            var titleLayoutWidth = title.ActualWidth + title.Margin.Left + title.Margin.Right;
            Assert.True(titleLayoutWidth >= title.DesiredSize.Width - 0.5, $"{label}: title is clipped");
            Assert.Equal(TextTrimming.None, title.TextTrimming);
            Assert.True(brandBounds.Right + 10 <= metricsBounds.Left + 0.5,
                $"{label}: title is glued to the metrics");
        }

        var firstVisibleByCase = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var language in Languages.All)
        {
            using var languageScope = Strings.UseLanguage(language);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language.Code);
            view.ApplyLanguage();
            disk.RefreshLocalization();

            foreach (var showUpdate in UpdateStates)
            {
                updatePill.SetUpdate(showUpdate ? "9.9.9" : null);
                var caseKey = $"{language.Code} update={showUpdate}";
                var caseLabel = $"{context} {caseKey}";

                bool? previousVisible = null;
                double previousWidth = 0;
                double? firstVisible = null;
                for (double width = 560; width <= 720; width += step)
                {
                    LayoutAt(width);
                    var visible = title.Visibility == Visibility.Visible;
                    if (visible)
                    {
                        firstVisible ??= width;
                        AssertTitleFits($"{caseLabel} width={width}");
                    }
                    if (!visible && previousVisible == true)
                    {
                        Assert.Fail(
                            $"{caseLabel} width={width}: title disappeared after appearing at width={previousWidth} {Diagnostics()}");
                    }

                    previousVisible = visible;
                    previousWidth = width;
                }
                Assert.True(firstVisible.HasValue, $"{caseLabel}: title never appeared across the width sweep");
                firstVisibleByCase[caseKey] = firstVisible!.Value;

                if (!checkDescending) continue;

                bool? previousVisibleDown = null;
                double previousWidthDown = 0;
                var sawHidden = false;
                for (double width = 720; width >= 560; width -= step)
                {
                    LayoutAt(width);
                    var visible = title.Visibility == Visibility.Visible;
                    if (visible) AssertTitleFits($"{caseLabel} width={width}");
                    if (visible && previousVisibleDown == false)
                    {
                        Assert.Fail(
                            $"{caseLabel} width={width}: title reappeared after hiding at width={previousWidthDown} {Diagnostics()}");
                    }
                    if (!visible) sawHidden = true;

                    previousVisibleDown = visible;
                    previousWidthDown = width;
                }
                Assert.True(sawHidden, $"{caseLabel}: title never hid while narrowing");
                Assert.Equal(Visibility.Collapsed, title.Visibility);
            }
        }
        return firstVisibleByCase;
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
