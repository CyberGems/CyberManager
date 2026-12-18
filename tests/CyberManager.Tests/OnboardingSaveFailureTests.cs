using System.Windows;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection("SettingsFiles")]
public class OnboardingSaveFailureTests : IDisposable
{
    private readonly string _root;
    private readonly string _blocker;

    public OnboardingSaveFailureTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "cm-onboarding", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _blocker = Path.Combine(_root, "blocker");
        File.WriteAllText(_blocker, "x");
        AppSettings.SettingsDirectoryOverride = _blocker;
        AppSettings.LegacySettingsDirectoryOverride = _blocker;
    }

    public void Dispose()
    {
        AppSettings.SettingsDirectoryOverride = null;
        AppSettings.LegacySettingsDirectoryOverride = null;
        try { Directory.Delete(_root, true); } catch (IOException) { }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public Task SaveFailureKeepsWindowOpenAndShowsRetryBanner() => OnSta(() =>
    {
        var prevLang = Strings.Current;
        try
        {
            var settings = new AppSettings
            {
                Language = Lang.English,
                OnboardingCompleted = false
            };
            Strings.Current = Lang.English;

            var window = new OnboardingWindow(settings: settings, persist: true);
            window.GoToStep(2);
            window.Close();

            Assert.False(settings.OnboardingCompleted);
            Assert.False(window.CompletedNormally);
            var banner = (FrameworkElement)window.FindName("SaveErrorBanner");
            Assert.Equal(Visibility.Visible, banner.Visibility);
            Assert.Equal(Strings.T("OnboardingSaveError"), ((TextBlock)window.FindName("SaveErrorText")).Text);

            AppSettings.SettingsDirectoryOverride = _root;
            AppSettings.LegacySettingsDirectoryOverride = _root;
            window.Close();

            Assert.True(settings.OnboardingCompleted);
            Assert.True(window.CompletedNormally);
            Assert.Equal(Visibility.Collapsed, banner.Visibility);
            Assert.True(File.Exists(Path.Combine(_root, "settings.json")));
        }
        finally { Strings.Current = prevLang; }
    });

    [Fact]
    public Task ReplaySaveFailureDoesNotCloseOrCompleteOnboarding() => OnSta(() =>
    {
        var prevLang = Strings.Current;
        try
        {
            var settings = new AppSettings
            {
                Language = Lang.English,
                OnboardingCompleted = true
            };
            Strings.Current = Lang.English;

            var window = new OnboardingWindow(isReplay: true, settings: settings, persist: true);
            window.Close();

            Assert.False(window.CompletedNormally);
            Assert.Equal(Visibility.Visible, ((FrameworkElement)window.FindName("SaveErrorBanner")).Visibility);
        }
        finally { Strings.Current = prevLang; }
    });

    [Fact]
    public void ReconcileFollowsOsStateWithoutSideEffects()
    {
        var settings = new AppSettings { StartWithWindows = false };
        Assert.True(StartupManager.Reconcile(settings, isEnabled: true));
        Assert.True(settings.StartWithWindows);
        Assert.False(StartupManager.Reconcile(settings, isEnabled: true));

        Assert.True(StartupManager.Reconcile(settings, isEnabled: false));
        Assert.False(settings.StartWithWindows);
        Assert.False(StartupManager.Reconcile(settings, isEnabled: false));
    }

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
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
