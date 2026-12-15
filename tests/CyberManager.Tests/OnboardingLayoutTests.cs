using System.Windows;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection("StringsSequential")]
public class OnboardingLayoutTests
{
    [Theory]
    [InlineData(AppTheme.CyberManager, 550)]
    [InlineData(AppTheme.Gray, 550)]
    [InlineData(AppTheme.Light, 550)]
    [InlineData(AppTheme.CyberManager, 430)]
    [InlineData(AppTheme.Gray, 430)]
    [InlineData(AppTheme.Light, 430)]
    public Task FooterStaysPutAndStepLabelsFitEveryShippedLanguage(AppTheme theme, double height) => OnSta(() =>
    {
        var previousLanguage = Strings.Current;
        try
        {
            var window = new OnboardingWindow(settings: new AppSettings { Theme = theme }, persist: false);
            try
            {
                ThemeManager.FillResources(window.Resources, theme, AccentTints.DefaultId);
                Assert.Equal(SizeToContent.Manual, window.SizeToContent);
                var surface = (Border)window.Content;
                var next = (Button)window.FindName("NextBtn");
                Rect? baseline = null;
                foreach (var language in Languages.All)
                {
                    window.SelectLanguageOption(language);
                    for (var step = 0; step < 3; step++)
                    {
                        window.GoToStep(step);
                        surface.Measure(new Size(590, height));
                        surface.Arrange(new Rect(0, 0, 590, height));
                        surface.UpdateLayout();
                        var bounds = next.TransformToAncestor(surface).TransformBounds(new Rect(next.RenderSize));
                        baseline ??= bounds;
                        Assert.Equal(baseline.Value.X, bounds.X, precision: 5);
                        Assert.Equal(baseline.Value.Y, bounds.Y, precision: 5);
                        Assert.Equal(baseline.Value.Width, bounds.Width, precision: 5);
                        Assert.Equal(baseline.Value.Height, bounds.Height, precision: 5);
                        var branding = (FrameworkElement)window.FindName("BrandingPanel");
                        var close = (FrameworkElement)window.FindName("CloseBtn");
                        var left = branding.TransformToAncestor(surface).TransformBounds(new Rect(branding.RenderSize)).Right;
                        foreach (var index in Enumerable.Range(0, 3))
                        {
                            var badge = (Border)window.FindName($"StepBadge{index}");
                            var text = (TextBlock)window.FindName($"StepBadgeText{index}");
                            var badgeBounds = badge.TransformToAncestor(surface).TransformBounds(new Rect(badge.RenderSize));
                            Assert.True(badgeBounds.Left >= left, language.Code);
                            Assert.True(badgeBounds.Right <= close.TransformToAncestor(surface).Transform(new Point()).X, language.Code);
                            var probe = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight };
                            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                            Assert.True(probe.DesiredSize.Width <= text.ActualWidth + 0.5, $"{language.Code}: {text.Text}");
                            if (step == index)
                            {
                                Assert.Same(window.Resources["AccentDeepBrush"], badge.Background);
                                Assert.Same(window.Resources["AccentDeepFgBrush"], text.Foreground);
                            }
                            left = badgeBounds.Right;
                        }
                    }
                }
            }
            finally { window.Close(); }
        }
        finally { Strings.Current = previousLanguage; }
    });

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
