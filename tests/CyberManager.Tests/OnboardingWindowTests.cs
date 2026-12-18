using System.Windows;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

// Selecting a language card switches Strings.Current process-wide, exactly as the app does,
// so this test must stay outside the parallel set.
[Collection("StringsSequential")]
public class OnboardingWindowTests
{
    [Fact]
    public Task OnboardingWindow_SwitchesStepsLanguagesAndThemesCleanly() => OnSta(() =>
    {
        var prevLang = Strings.Current;
        try
        {
            var settings = new AppSettings
            {
                Language = Lang.English,
                Theme = AppTheme.CyberManager,
                RefreshIntervalMs = 800,
                OnboardingCompleted = false
            };

            Strings.Current = Lang.English;

            var window = new OnboardingWindow(isReplay: false, onLiveSettingsChanged: null, settings: settings, persist: false)
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000
            };

            Assert.Equal(0, window.CurrentStep);
            Assert.Equal(Visibility.Visible, ((FrameworkElement)window.FindName("StepWelcomePanel")).Visibility);
            Assert.Equal(Visibility.Collapsed, ((FrameworkElement)window.FindName("StepBehaviorPanel")).Visibility);
            Assert.Equal(Visibility.Collapsed, ((FrameworkElement)window.FindName("StepReadyPanel")).Visibility);

            foreach (var theme in new[] { AppTheme.CyberManager, AppTheme.Gray, AppTheme.Light })
            {
                window.SelectThemeOption(theme);
                Assert.Equal(theme, settings.Theme);
            }

            Assert.Equal(FontWeights.Bold, ((TextBlock)window.FindName("ThemeLightNameText")).FontWeight);
            Assert.Equal(FontWeights.SemiBold, ((TextBlock)window.FindName("ThemeDefaultNameText")).FontWeight);

            window.SelectLanguageOption(Lang.Spanish);
            Assert.Equal(Lang.Spanish, settings.Language);
            Assert.Equal(Lang.Spanish, Strings.Current);
            Assert.Equal(Strings.T("OnboardingWelcomeHeading"), ((TextBlock)window.FindName("WelcomeHeadingText")).Text);

            window.SelectLanguageOption(Lang.English);
            Assert.Equal(Lang.English, settings.Language);
            Assert.Equal(Strings.T("OnboardingWelcomeHeading"), ((TextBlock)window.FindName("WelcomeHeadingText")).Text);

            window.GoToStep(1);
            Assert.Equal(1, window.CurrentStep);
            Assert.Equal(Visibility.Visible, ((FrameworkElement)window.FindName("StepBehaviorPanel")).Visibility);
            Assert.Equal(Visibility.Visible, ((FrameworkElement)window.FindName("BackBtn")).Visibility);

            window.GoToStep(2);
            Assert.Equal(2, window.CurrentStep);
            Assert.Equal(Visibility.Visible, ((FrameworkElement)window.FindName("StepReadyPanel")).Visibility);
            Assert.Equal(Visibility.Collapsed, ((FrameworkElement)window.FindName("SkipBtn")).Visibility);
            Assert.Equal(Strings.T("OnboardingFinish"), ((TextBlock)window.FindName("NextBtnText")).Text);

            window.Close();
        }
        finally
        {
            Strings.Current = prevLang;
        }
    });

    [Fact]
    public Task OnboardingWindow_OffersTintsAndDropsStartupToggle() => OnSta(() =>
    {
        var prevLang = Strings.Current;
        try
        {
            var settings = new AppSettings
            {
                Language = Lang.English,
                AccentTint = "cyan",
                OnboardingCompleted = false
            };
            Strings.Current = Lang.English;

            var window = new OnboardingWindow(settings: settings, persist: false);
            try
            {
                Assert.Null(window.FindName("StartWithWinToggle"));
                var host = (StackPanel)window.FindName("TintSwatchHost");
                Assert.Equal(AccentTints.All.Length, host.Children.Count);

                window.SelectTintOption("coral");
                Assert.Equal("coral", settings.AccentTint);

                window.GoToStep(0);
                Assert.Equal(
                    Strings.T("OnboardingStepProgress", 1, Strings.T("OnboardingStep1")),
                    System.Windows.Automation.AutomationProperties.GetName((TextBlock)window.FindName("StepBadgeText0")));
                Assert.Equal(
                    Strings.T("OnboardingStepCurrent"),
                    System.Windows.Automation.AutomationProperties.GetItemStatus((TextBlock)window.FindName("StepBadgeText0")));
            }
            finally { window.Close(); }

            var replay = new OnboardingWindow(isReplay: true, settings: settings, persist: false);
            try
            {
                replay.GoToStep(2);
                Assert.Equal(Strings.T("Close"), ((TextBlock)replay.FindName("NextBtnText")).Text);
            }
            finally { replay.Close(); }
        }
        finally { Strings.Current = prevLang; }
    });

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action();
                completion.SetResult();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }
}
