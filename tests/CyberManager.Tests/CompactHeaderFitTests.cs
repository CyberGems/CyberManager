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

/// <summary>
/// The compact title bar carries branding and the window actions only: CPU and RAM totals live
/// in the column headers and the disk chip in the footer. The wordmark must therefore fit at
/// every width the window reaches on a normal monitor, and keep its safety gate for tiny work
/// areas without flickering.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class CompactHeaderFitTests
{
    private static readonly bool[] UpdateStates = [false, true];
    // 500 is the compact window minimum, 700 a comfortable width.
    private static readonly double[] Widths = [500, 536, 560, 700];

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task WordmarkFitsEveryShippedWidthWithoutSqueezingTheActions(AppTheme theme) => OnSta(() =>
    {
        var previousLanguage = Strings.Current;
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            var view = new CompactProcessView(CreateHeaderResources(theme)) { FontFamily = new FontFamily("Segoe UI") };
            var disk = (DiskMetricDisplay)view.FindName("DiskMetricChip");
            var updatePill = (UpdateAvailableButton)view.FindName("UpdatePill");
            var title = (TextBlock)view.FindName("CompactBrandTitle");

            foreach (var language in Languages.All)
            {
                using var languageScope = Strings.UseLanguage(language);
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language.Code);
                view.ApplyLanguage();

                foreach (var showUpdate in UpdateStates)
                {
                    updatePill.SetUpdate(showUpdate ? "9.9.9" : null);
                    foreach (var width in Widths)
                    {
                        Feed(view, disk, 100);
                        view.Width = width;
                        Layout(view, width);

                        var label = $"{language.Code} width={width} update={showUpdate}";
                        AssertTitleFits(view, title, label);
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
            var view = new CompactProcessView(CreateHeaderResources(AppTheme.CyberManager)) { FontFamily = new FontFamily("Segoe UI") };
            VerifyCompactHeaderSweep(view, "dpi=current", step: 2);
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
                new CompactProcessView(CreateHeaderResources(AppTheme.CyberManager), pixelsPerDipOverride: 1.25) { FontFamily = new FontFamily("Segoe UI") },
                "dpi=1.25", step: 4);
            var at150 = VerifyCompactHeaderSweep(
                new CompactProcessView(CreateHeaderResources(AppTheme.CyberManager), pixelsPerDipOverride: 1.5) { FontFamily = new FontFamily("Segoe UI") },
                "dpi=1.50", step: 4);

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

    private static ResourceDictionary CreateHeaderResources(AppTheme theme)
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["BoolToVisConverter"] = new BooleanToVisibilityConverter()
        };
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
        return resources;
    }

    private static void Feed(CompactProcessView view, DiskMetricDisplay disk, double percent)
    {
        view.SetSystemMetrics(percent, percent, 16, "CyberGems", 32);
        disk.UpdateMetrics(new DiskTelemetrySnapshot
        {
            Status = DiskMetricsStatus.Ready,
            Combined = new DiskMetrics { ActivePercent = percent }
        });
    }

    private static void Layout(CompactProcessView view, double width)
    {
        view.Measure(new Size(width, 400));
        view.Arrange(new Rect(0, 0, width, 400));
        view.UpdateLayout();
    }

    private static Rect Bounds(FrameworkElement element, Visual ancestor) =>
        element.TransformToAncestor(ancestor).TransformBounds(new Rect(element.RenderSize));

    private static void AssertTitleFits(CompactProcessView view, TextBlock title, string label)
    {
        var branding = (FrameworkElement)view.FindName("BrandingPanel");
        var actions = (FrameworkElement)view.FindName("CompactTitleBarActions");
        var bar = (FrameworkElement)view.FindName("CompactTitleBar");

        Assert.Equal(Visibility.Visible, title.Visibility);
        // DesiredSize includes the TextBlock margin, so compare against the rendered text width
        // plus that margin to detect any clipping.
        var titleLayoutWidth = title.ActualWidth + title.Margin.Left + title.Margin.Right;
        Assert.True(titleLayoutWidth >= title.DesiredSize.Width - 0.5,
            $"{label}: title is clipped (actual={title.ActualWidth:F1}, desired={title.DesiredSize.Width:F1}, bar={bar.ActualWidth:F1}, brand={branding.ActualWidth:F1}, actions={actions.ActualWidth:F1})");
        Assert.Equal(TextTrimming.None, title.TextTrimming);
        var brandBounds = Bounds(branding, view);
        var actionsBounds = Bounds(actions, view);
        var barBounds = Bounds(bar, view);
        Assert.True(brandBounds.Right + 10 <= actionsBounds.Left + 0.5, $"{label}: title is glued to the actions");
        Assert.True(actionsBounds.Right <= barBounds.Right + 0.5, $"{label}: actions overflow the title bar");
        Assert.True(actionsBounds.Left >= barBounds.Left - 0.5, $"{label}: actions fall outside the title bar");
    }

    /// <summary>
    /// Sweeps the title bar below the compact minimum, where only a tiny work area can push the
    /// window, in both directions and for every language and update state. Fails on any
    /// visible to hidden transition while widening, hidden to visible transition while
    /// narrowing, clipped wordmark, or missing gap to the actions. Returns the first visible
    /// width per case so the DPI test can compare scales.
    /// </summary>
    private static Dictionary<string, double> VerifyCompactHeaderSweep(CompactProcessView view, string context, double step)
    {
        var disk = (DiskMetricDisplay)view.FindName("DiskMetricChip");
        var updatePill = (UpdateAvailableButton)view.FindName("UpdatePill");
        var title = (TextBlock)view.FindName("CompactBrandTitle");
        var actions = (FrameworkElement)view.FindName("CompactTitleBarActions");
        var bar = (FrameworkElement)view.FindName("CompactTitleBar");

        string Diagnostics() =>
            $"(bar={bar.ActualWidth:F1}, actions={actions.ActualWidth:F1}, titleActual={title.ActualWidth:F1}, titleDesired={title.DesiredSize.Width:F1})";

        var firstVisibleByCase = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var language in Languages.All)
        {
            using var languageScope = Strings.UseLanguage(language);
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language.Code);
            view.ApplyLanguage();

            foreach (var showUpdate in UpdateStates)
            {
                updatePill.SetUpdate(showUpdate ? "9.9.9" : null);
                var caseKey = $"{language.Code} update={showUpdate}";
                var caseLabel = $"{context} {caseKey}";

                bool? previousVisible = null;
                double previousWidth = 0;
                double? firstVisible = null;
                for (double width = 380; width <= 540; width += step)
                {
                    Feed(view, disk, 100);
                    view.Width = width;
                    Layout(view, width);
                    var visible = title.Visibility == Visibility.Visible;
                    if (visible)
                    {
                        firstVisible ??= width;
                        AssertTitleFits(view, title, $"{caseLabel} width={width}");
                    }
                    if (!visible && previousVisible == true)
                    {
                        Assert.Fail(
                            $"{caseLabel} width={width}: title disappeared after appearing at width={previousWidth} {Diagnostics()}");
                    }

                    previousVisible = visible;
                    previousWidth = width;
                }
                // At the top of the sweep the bar has room for the wordmark in every locale.
                Assert.True(previousVisible, $"{caseLabel}: title hidden at width={previousWidth} {Diagnostics()}");
                Assert.True(firstVisible.HasValue, $"{caseLabel}: title never appeared across the width sweep");
                firstVisibleByCase[caseKey] = firstVisible!.Value;

                bool? previousVisibleDown = null;
                double previousWidthDown = 0;
                var sawHidden = false;
                for (double width = 540; width >= 380; width -= step)
                {
                    Feed(view, disk, 100);
                    view.Width = width;
                    Layout(view, width);
                    var visible = title.Visibility == Visibility.Visible;
                    if (visible) AssertTitleFits(view, title, $"{caseLabel} width={width}");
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
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(60));
    }
}
