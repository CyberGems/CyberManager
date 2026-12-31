using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using CyberManager.UI.Views;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Runtime checks for the accent intensity row: the title, the live swatches,
/// the previews and the click-to-jump configuration required by SUITE-TINTS.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class AccentIntensityViewTests
{
    [Fact]
    public Task SettingsShowsAccentIntensityAndLiveSwatchesWithClickToJump() => OnSta(() =>
    {
        using var fixture = new ViewFixture();
        var view = fixture.View;
        var slider = Find<Slider>(view, "AccentIntensitySlider");
        var value = Find<TextBlock>(view, "AccentIntensityValueText");
        var title = Find<TextBlock>(view, "IntensityTitleLbl");
        var host = Find<StackPanel>(view, "TintSwatchHost");

        Assert.Equal("Accent Intensity", title.Text);
        Assert.True(slider.IsMoveToPointEnabled, "the slider must jump to the clicked track position");
        Assert.Equal(0, slider.Minimum);
        Assert.Equal(100, slider.Maximum);
        Assert.Equal(5, slider.SmallChange);
        Assert.Equal(5, slider.LargeChange);
        Assert.Equal(5, slider.TickFrequency);
        Assert.True(slider.IsSnapToTickEnabled);
        Assert.Equal(100, slider.Value);
        Assert.Equal("100%", value.Text);

        var swatches = host.Children.OfType<TintSwatchControl>().ToArray();
        Assert.Equal(AccentTints.All.Length, swatches.Length);
        var selected = swatches.Single(swatch => swatch.IsChecked == true);
        Assert.Equal(AccentTints.DefaultId, selected.Tag);
        Assert.True(selected.IsCheckVisible);
        Assert.All(swatches.Where(swatch => swatch != selected), swatch => Assert.False(swatch.IsCheckVisible));
        Assert.All(swatches, swatch => Assert.Equal(Strings.T((string)swatch.Tag), swatch.ToolTip));

        var previewAtFull = FindPreviewAccent(view, "ThemeCyberManagerPreview");
        Assert.Equal(
            ColorConverter.ConvertFromString(AccentTints.ForFill(AppTheme.CyberManager, AccentTints.DefaultId, 100).Fill),
            previewAtFull);
        Assert.Equal(
            ColorConverter.ConvertFromString(AccentTints.ForFill(AppTheme.CyberManager, AccentTints.DefaultId, 100).Fill),
            selected.FillColor);

        // Moving the slider previews a softer tint without persisting until release.
        slider.Value = 0;
        WpfTestFocus.WaitUntil(
            () => selected.FillColor == (Color)ColorConverter.ConvertFromString(
                AccentTints.ForFill(AppTheme.CyberManager, AccentTints.DefaultId, 0).Fill)!,
            "live swatch repaint");
        Assert.Equal(100, App.Settings.ColorIntensity);
        Assert.Equal("0%", value.Text);
        Assert.Equal(
            ColorConverter.ConvertFromString(AccentTints.ForFill(AppTheme.CyberManager, AccentTints.DefaultId, 0).Fill),
            FindPreviewAccent(view, "ThemeCyberManagerPreview"));

        var changed = 0;
        view.SettingsChanged += () => changed++;
        view.Deactivate();

        Assert.Equal(0, App.Settings.ColorIntensity);
        Assert.Equal(0, ThemeManager.AccentIntensity);
        Assert.Equal(1, changed);
        Assert.Equal(
            ColorConverter.ConvertFromString(AccentTints.ForFill(AppTheme.CyberManager, AccentTints.DefaultId, 0).Fill),
            selected.FillColor);
    });

    [Fact]
    public Task OnboardingThemeAndTintShareOneCardWithLiveSwatches() => OnSta(() =>
    {
        var settings = new AppSettings
        {
            Language = Languages.English,
            Theme = AppTheme.CyberManager,
            AccentTint = "cyan",
            ColorIntensity = 40,
            OnboardingCompleted = false
        };
        using var _ = Strings.UseLanguage(Languages.English);
        var window = new CyberManager.UI.Dialogs.OnboardingWindow(settings: settings, persist: false);
        try
        {
            var themeSection = (TextBlock)window.FindName("ThemeSectionText");
            var tintSection = (TextBlock)window.FindName("TintSectionText");
            var shared = themeSection.Parent;
            var themeDesc = (TextBlock)window.FindName("ThemeDescText");
            var tintDesc = (TextBlock)window.FindName("TintDescText");
            var host = (StackPanel)window.FindName("TintSwatchHost");

            Assert.Same(shared, tintSection.Parent);
            Assert.Same(shared, host.Parent);
            Assert.Equal(Strings.T("OnboardingThemeLabel").ToUpperInvariant(), themeSection.Text);
            Assert.Equal(Strings.T("ThemeDesc"), themeDesc.Text);
            Assert.Equal(Strings.T("AccentTintLabel").ToUpperInvariant(), tintSection.Text);
            Assert.Equal(Strings.T("AccentTintDesc"), tintDesc.Text);

            var swatches = host.Children.OfType<TintSwatchControl>().ToArray();
            Assert.Equal(AccentTints.All.Length, swatches.Length);
            var selected = swatches.Single(swatch => swatch.IsChecked == true);
            Assert.True(selected.IsCheckVisible);
            Assert.Equal(
                ColorConverter.ConvertFromString(AccentTints.ForFill(AppTheme.CyberManager, "cyan", 40).Fill),
                selected.FillColor);
            Assert.All(swatches, swatch =>
            {
                Assert.Equal(Strings.T((string)swatch.Tag), swatch.ToolTip);
                Assert.Equal(Strings.T((string)swatch.Tag), AutomationProperties.GetName(swatch));
            });

            window.SelectTintOption("rose");
            Assert.Equal("rose", settings.AccentTint);
            var updated = swatches.Single(swatch => swatch.IsChecked == true);
            Assert.Equal("rose", updated.Tag);
            Assert.True(updated.IsCheckVisible);
            Assert.Equal(
                ColorConverter.ConvertFromString(AccentTints.ForFill(AppTheme.CyberManager, "rose", 40).Fill),
                updated.FillColor);
        }
        finally
        {
            window.Close();
        }
    });

    private static Color FindPreviewAccent(FrameworkElement view, string previewName)
    {
        var preview = Find<Border>(view, previewName);
        var grid = Assert.IsType<Grid>(preview.Child);
        var dot = grid.Children.OfType<System.Windows.Shapes.Ellipse>().First();
        return Assert.IsType<SolidColorBrush>(dot.Fill).Color;
    }

    private static T Find<T>(FrameworkElement root, string name) where T : FrameworkElement =>
        Assert.IsType<T>(root.FindName(name));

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
            var settings = new AppSettings
            {
                Language = Languages.English,
                Theme = AppTheme.CyberManager,
                AccentTint = AccentTints.DefaultId,
                ColorIntensity = 100
            };
            _settingsProperty.SetValue(null, settings);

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
                ThemeManager.Apply(AppTheme.CyberManager, AccentTints.DefaultId, AccentTints.DefaultIntensity);
                _settingsProperty.SetValue(null, _originalSettings);
                _languageScope.Dispose();
                AppSettings.SettingsDirectoryOverride = null;
                AppSettings.LegacySettingsDirectoryOverride = null;
                try { System.IO.Directory.Delete(_settingsRoot, recursive: true); } catch { }
            }
        }
    }
}
