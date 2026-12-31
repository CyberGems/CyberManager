using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using CyberManager.UI.Views;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// SUITE-BRANDING settings brand footer: full-width 58 px bottom bar with a
/// single top border, icon, wordmark, version and copyright that closes
/// Settings and opens About.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class SettingsBrandFooterTests
{
    [Fact]
    public Task FooterIsAFullWidthBrandButtonThatClosesSettingsAndOpensAbout() => OnSta(() =>
    {
        using var fixture = new ViewFixture();
        var view = fixture.View;
        var footer = Assert.IsType<Button>(view.FindName("FooterAboutButton"));
        Assert.Null(view.FindName("FooterAboutBorder"));

        Assert.Equal(58, footer.Height);
        Assert.Equal(new Thickness(0, 1, 0, 0), footer.BorderThickness);
        Assert.True(footer.Focusable);
        Assert.True(footer.IsTabStop);
        Assert.NotNull(footer.FocusVisualStyle);
        Assert.True(footer.ActualWidth >= view.ActualWidth - 0.5,
            $"footer width {footer.ActualWidth} must span the Settings panel ({view.ActualWidth})");

        var version = Assert.IsType<TextBlock>(view.FindName("FooterVersionText"));
        var copyright = Assert.IsType<TextBlock>(view.FindName("FooterCopyrightText"));
        Assert.False(string.IsNullOrWhiteSpace(version.Text));
        Assert.Equal(Strings.T("Copyright"), copyright.Text);
        Assert.Equal("© 2026 CyberGems", copyright.Text);
        Assert.Same(footer, FindVisualParent<Button>(version));
        Assert.Same(footer, FindVisualParent<Button>(copyright));

        var order = new List<string>();
        view.CloseRequested += () => order.Add("close");
        view.AboutRequested += (_, _) => order.Add("about");
        footer.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(["close", "about"], order);
    });

    private static T? FindVisualParent<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source != null)
        {
            if (source is T match) return match;
            source = System.Windows.Media.VisualTreeHelper.GetParent(source);
        }
        return null;
    }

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
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(45));
    }

    private sealed class ViewFixture : IDisposable
    {
        private readonly PropertyInfo _settingsProperty;
        private readonly object? _originalSettings;
        private readonly IDisposable _languageScope;
        private readonly string _settingsRoot;

        public SettingsView View { get; }
        public Window Window { get; }

        public ViewFixture()
        {
            _settingsProperty = typeof(App).GetProperty(nameof(App.Settings), BindingFlags.Static | BindingFlags.Public)!;
            _originalSettings = _settingsProperty.GetValue(null);
            _languageScope = Strings.UseLanguage(Languages.English);
            _settingsRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CyberManager-tests", Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_settingsRoot);
            AppSettings.SettingsDirectoryOverride = _settingsRoot;
            AppSettings.LegacySettingsDirectoryOverride = _settingsRoot;
            _settingsProperty.SetValue(null, new AppSettings
            {
                Language = Languages.English,
                Theme = AppTheme.CyberManager,
                AccentTint = AccentTints.DefaultId,
                ColorIntensity = 100
            });

            TextFieldContextMenu.InstallGlobalHandler();
            View = new SettingsView();
            ThemeManager.FillResources(View.Resources, AppTheme.CyberManager, AccentTints.DefaultId);
            Window = new Window
            {
                Content = View,
                Width = 1100,
                Height = 760,
                Left = -10000,
                Top = -10000,
                Opacity = 0,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            Window.Show();
            Window.UpdateLayout();
            WpfTestFocus.Drain();
            View.Activate();
            Window.UpdateLayout();
            WpfTestFocus.Drain();
        }

        public void Dispose()
        {
            try { Window.Close(); }
            finally
            {
                _settingsProperty.SetValue(null, _originalSettings);
                _languageScope.Dispose();
                AppSettings.SettingsDirectoryOverride = null;
                AppSettings.LegacySettingsDirectoryOverride = null;
                try { System.IO.Directory.Delete(_settingsRoot, recursive: true); } catch { }
            }
        }
    }
}
