using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;

namespace CyberManager.UI.Views;

public partial class SettingsView : UserControl
{
    private const string DefaultGlobalHotkey = "Alt+Shift+M";
    private const string DefaultWidgetHotkey = "Alt+Shift+F1";

    public event Action? SettingsChanged;
    public event Action? DefaultsReset;
    public event Func<string, bool>? HotkeyChangeRequested;
    public event Func<string, bool>? WidgetHotkeyChangeRequested;
    public event RoutedEventHandler? AboutRequested;
    public event Action? WelcomeGuideRequested;
    public event Action? CloseRequested;

    private bool _initializing = true;
    private bool _syncingStartup;
    private bool _capturingHotkey;
    private ModifierKeys _heldHotkeyModifiers;
    private TextBox? _activeHotkeyBox;
    private string _committedHotkey = DefaultGlobalHotkey;
    private string _committedWidgetHotkey = DefaultWidgetHotkey;
    private readonly DispatcherTimer _saveDebounceTimer = new();
    private readonly DispatcherTimer _toastTimer = new();
    private readonly DispatcherTimer _intensityPreviewTimer = new();
    private int _pendingAccentIntensity = AccentTints.DefaultIntensity;
    private bool _intensityPreviewPending;
    private bool _tintSwatchesBuilt;
    private bool _suppressSearchChange;
    private string _searchQuery = string.Empty;

    public bool IsCapturingHotkey => _capturingHotkey;

    public SettingsView()
    {
        InitializeComponent();

        _saveDebounceTimer.Interval = TimeSpan.FromMilliseconds(200);
        _saveDebounceTimer.Tick += async (_, _) =>
        {
            _saveDebounceTimer.Stop();
            await App.Settings.SaveAsync();
        };

        // Coalesce re-themes while the intensity slider moves; the full commit
        // (previews, persistence, settings event) waits for the release.
        _intensityPreviewTimer.Interval = TimeSpan.FromMilliseconds(50);
        _intensityPreviewTimer.Tick += (_, _) =>
        {
            _intensityPreviewTimer.Stop();
            if (!_intensityPreviewPending) return;
            ThemeManager.Apply(App.Settings.Theme, App.Settings.AccentTint, _pendingAccentIntensity);
            RefreshThemeCards(_pendingAccentIntensity);
            RefreshTintSwatches(_pendingAccentIntensity);
        };

        _toastTimer.Interval = TimeSpan.FromSeconds(2.5);
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            if (SystemParameters.ClientAreaAnimation)
            {
                var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(400));
                ToastText.BeginAnimation(OpacityProperty, fadeOut);
            }
            else
            {
                ToastText.BeginAnimation(OpacityProperty, null);
                ToastText.Opacity = 0;
            }
        };

        ConfirmationPreferences.PreferencesChanged += (_, _) => SaveAndNotify();
        ConfirmationPreferences.PreferencesChanged += (_, _) => RefreshConfirmationSummary();
        Loaded += (_, _) => LoadCurrentSettings();
    }

    public void Activate()
    {
        ClearSearch(focusField: false);
        LoadCurrentSettings();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (IsVisible && IsLoaded) FocusSearch();
        });
    }

    public bool FocusSearch()
    {
        if (_capturingHotkey || !IsVisible) return false;
        SettingsSearchBox.Focus();
        SettingsSearchBox.SelectAll();
        return true;
    }

    public void Deactivate()
    {
        CommitAccentIntensity();
        _saveDebounceTimer.Stop();
        App.Settings.Save();
    }

    public void LoadCurrentSettings()
    {
        _initializing = true;
        _intensityPreviewTimer.Stop();
        _intensityPreviewPending = false;
        _pendingAccentIntensity = App.Settings.ColorIntensity;

        // Process View Settings
        ShowIdleSwitch.IsChecked = App.Settings.ShowIdleProcess;
        GroupByAppSwitch.IsChecked = App.Settings.GroupProcesses;
        HighlightSuspendedSwitch.IsChecked = App.Settings.ShowSuspended;
        HighlightNewProcessesSwitch.IsChecked = App.Settings.HighlightNewProcesses;
        HideSystemSwitch.IsChecked = App.Settings.HideSystemProcesses;

        // Language
        PopulateLanguageCombo();
        LangComboBox.SelectedIndex = LanguageIndex(App.Settings.Language);

        // Theme
        switch (App.Settings.Theme)
        {
            case AppTheme.CyberManager:
                ThemeCyberManagerRadio.IsChecked = true;
                break;
            case AppTheme.Gray:
                ThemeGrayRadio.IsChecked = true;
                break;
            case AppTheme.Light:
                ThemeLightRadio.IsChecked = true;
                break;
        }


        BuildTintSwatches();
        AccentIntensitySlider.Value = App.Settings.ColorIntensity;
        AccentIntensityValueText.Text = $"{App.Settings.ColorIntensity}%";

        // Refresh Interval
        RefreshIntervalComboBox.SelectedIndex = App.Settings.RefreshIntervalMs switch
        {
            <= 550 => 0,  // 500 ms
            >= 1500 => 2, // 2000 ms
            _ => 1        // 800 ms
        };

        // System Settings
        if (!AppSettings.UsesIsolatedProfile && StartupManager.RepairAndReconcile(App.Settings))
        {
            App.Settings.Save();
        }
        StartWithWinSwitch.IsChecked = App.Settings.StartWithWindows;
        MinimizeToTrayOnMinimizeSwitch.IsChecked = App.Settings.MinimizeToTrayOnMinimize;
        MinimizeToTrayOnCloseSwitch.IsChecked = App.Settings.MinimizeToTrayOnClose;
        AlwaysOnTopSwitch.IsChecked = App.Settings.AlwaysOnTop;
        UpdateNotificationsToggle.IsChecked = App.Settings.AutoCheckForUpdates;
        SuiteSuggestionsSwitch.IsChecked = App.Settings.ShowSuiteRecommendations;
        _committedHotkey = App.Settings.GlobalHotkey;
        HotkeyBox.Text = FormatStoredHotkey(_committedHotkey);
        _committedWidgetHotkey = App.Settings.WidgetHotkey;
        WidgetHotkeyBox.Text = FormatStoredHotkey(_committedWidgetHotkey);

        RefreshLocalization();
        _initializing = false;
        ApplySearch();
        BuildAlertRows();
    }

    private void UpdateNotificationsToggle_Click(object sender, RoutedEventArgs e)
    {
        App.Settings.AutoCheckForUpdates = UpdateNotificationsToggle.IsChecked == true;
        App.Settings.Save();
    }

    private void SettingChanged(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;

        App.Settings.ShowIdleProcess = ShowIdleSwitch.IsChecked == true;
        App.Settings.GroupProcesses = GroupByAppSwitch.IsChecked == true;
        App.Settings.ShowSuspended = HighlightSuspendedSwitch.IsChecked == true;
        App.Settings.HighlightNewProcesses = HighlightNewProcessesSwitch.IsChecked == true;
        App.Settings.HideSystemProcesses = HideSystemSwitch.IsChecked == true;
        App.Settings.StartWithWindows = StartWithWinSwitch.IsChecked == true;
        App.Settings.MinimizeToTrayOnMinimize = MinimizeToTrayOnMinimizeSwitch.IsChecked == true;
        App.Settings.MinimizeToTrayOnClose = MinimizeToTrayOnCloseSwitch.IsChecked == true;
        App.Settings.AlwaysOnTop = AlwaysOnTopSwitch.IsChecked == true;
        App.Settings.ShowSuiteRecommendations = SuiteSuggestionsSwitch.IsChecked == true;

        // Sync Start with Windows Registry
        if (sender == StartWithWinSwitch)
        {
            if (!_syncingStartup &&
                !StartupManager.SetAutoStart(App.Settings.StartWithWindows, requestElevation: true))
            {
                App.Settings.StartWithWindows = StartupManager.IsAutoStartEnabled();
                _syncingStartup = true;
                try
                {
                    StartWithWinSwitch.IsChecked = App.Settings.StartWithWindows;
                }
                finally
                {
                    _syncingStartup = false;
                }
                ShowToast(Strings.T("AutoStartFailed"));
            }
        }

        SaveAndNotify();
    }

    private void LangComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;

        var index = LangComboBox.SelectedIndex;
        if (index < 0 || index >= Languages.All.Count) return;

        var newLang = Languages.All[index];
        if (App.Settings.Language != newLang)
        {
            App.Settings.Language = newLang;
            Strings.Current = newLang;
            RefreshLocalization();
            BuildAlertRows();
            SaveAndNotify();
        }
    }

    /// <summary>Rebuilds the picker from the registry so it never carries a hardcoded list.</summary>
    private void PopulateLanguageCombo()
    {
        if (LangComboBox.Items.Count == Languages.All.Count) return;

        LangComboBox.Items.Clear();
        foreach (var language in Languages.All)
        {
            LangComboBox.Items.Add(new ComboBoxItem { Content = language.NativeName });
        }
    }

    private static int LanguageIndex(Lang language)
    {
        for (var i = 0; i < Languages.All.Count; i++)
        {
            if (Languages.All[i] == language) return i;
        }

        return 0;
    }

    private void ThemeRadio_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;

        AppTheme theme = AppTheme.CyberManager;
        if (ThemeGrayRadio.IsChecked == true) theme = AppTheme.Gray;
        else if (ThemeLightRadio.IsChecked == true) theme = AppTheme.Light;

        if (App.Settings.Theme != theme)
        {
            App.Settings.Theme = theme;
            ThemeManager.Apply(theme, App.Settings.AccentTint, App.Settings.ColorIntensity);
            SaveAndNotify();
        }

        RefreshThemeCards();
        RefreshTintSwatches();
    }

    /// <summary>
    /// Builds one radio swatch per tint. GroupName keeps them mutually exclusive
    /// and the Checked handler persists the pick, the same pattern the theme
    /// cards already use.
    /// </summary>
    private void BuildTintSwatches()
    {
        if (_tintSwatchesBuilt) return;
        _tintSwatchesBuilt = true;

        foreach (var tint in AccentTints.All)
        {
            var swatch = new TintSwatchControl
            {
                Tag = tint.Id,
                GroupName = "AccentTintGroup",
                IsChecked = string.Equals(tint.Id, App.Settings.AccentTint, StringComparison.OrdinalIgnoreCase),
                Margin = new Thickness(0, 0, 10, 0),
            };
            AutomationProperties.SetName(swatch, Strings.T(tint.Id));
            // The swatch shows the colour only, so the name lives in the tooltip.
            swatch.ToolTip = Strings.T(tint.Id);
            swatch.Checked += TintSwatch_Checked;
            swatch.Refresh(App.Settings.Theme, App.Settings.ColorIntensity);
            TintSwatchHost.Children.Add(swatch);
        }
    }

    /// <summary>Repaints the swatch row for the live theme and intensity.</summary>
    private void RefreshTintSwatches(int? intensity = null)
    {
        var value = intensity ?? App.Settings.ColorIntensity;
        foreach (var swatch in TintSwatchHost.Children.OfType<TintSwatchControl>())
        {
            if (swatch.Tag is string id)
            {
                swatch.ToolTip = Strings.T(id);
                AutomationProperties.SetName(swatch, Strings.T(id));
            }
            swatch.Refresh(App.Settings.Theme, value);
        }
    }

    private void TintSwatch_Checked(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        if (sender is not TintSwatchControl { Tag: string id }) return;
        if (string.Equals(id, App.Settings.AccentTint, StringComparison.OrdinalIgnoreCase)) return;

        App.Settings.AccentTint = id;
        ThemeManager.Apply(App.Settings.Theme, id, App.Settings.ColorIntensity);
        // The theme cards paint the accent too, so they have to follow the tint
        // immediately instead of waiting for the next theme switch.
        RefreshThemeCards();
        SaveAndNotify();
    }

    private void AccentIntensitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        var value = AccentTints.NormalizeIntensity((int)Math.Round(e.NewValue));
        if (AccentIntensityValueText is not null) AccentIntensityValueText.Text = $"{value}%";
        if (_initializing) return;
        if (value == App.Settings.ColorIntensity)
        {
            _intensityPreviewPending = false;
            _intensityPreviewTimer.Stop();
            ThemeManager.Apply(App.Settings.Theme, App.Settings.AccentTint, value);
            RefreshThemeCards(value);
            RefreshTintSwatches(value);
            return;
        }
        _pendingAccentIntensity = value;
        _intensityPreviewPending = true;
        if (!_intensityPreviewTimer.IsEnabled) _intensityPreviewTimer.Start();
    }

    private void AccentIntensitySlider_Release(object sender, RoutedEventArgs e)
    {
        CommitAccentIntensity();
    }

    /// <summary>
    /// Applies the draft while the slider moves, coalesced by the preview timer,
    /// then commits once on release: re-themes, refreshes previews and saves.
    /// </summary>
    private void CommitAccentIntensity()
    {
        _intensityPreviewTimer.Stop();
        if (!_intensityPreviewPending) return;
        _intensityPreviewPending = false;
        App.Settings.ColorIntensity = _pendingAccentIntensity;
        ThemeManager.Apply(App.Settings.Theme, App.Settings.AccentTint, App.Settings.ColorIntensity);
        RefreshThemeCards();
        RefreshTintSwatches();
        SaveAndNotify();
    }

    private void RefreshIntervalComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing) return;

        double ms = RefreshIntervalComboBox.SelectedIndex switch
        {
            0 => 500,
            2 => 2000,
            _ => 800
        };

        App.Settings.RefreshIntervalMs = ms;
        SaveAndNotify();
    }

    private void ResetBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDialog.Show(
                Window.GetWindow(this),
                Strings.T("RestoreFactorySettings"),
                Strings.T("RestoreFactorySettingsConfirm"),
                Strings.T("Restore"),
                Strings.T("Cancel"),
                isDanger: true))
        {
            return;
        }

        _initializing = true;
        var previousHotkey = App.Settings.GlobalHotkey;
        var previousWidgetHotkey = App.Settings.WidgetHotkey;
        App.Settings.ResetToDefaults();
        Strings.Current = App.Settings.Language;
        ThemeManager.Apply(App.Settings.Theme, App.Settings.AccentTint, App.Settings.ColorIntensity);

        if (HotkeyChangeRequested?.Invoke(App.Settings.GlobalHotkey) == false)
        {
            App.Settings.GlobalHotkey = previousHotkey;
            ShowToast(Strings.T("GlobalHotkeyUnavailable"));
        }

        if (WidgetHotkeyChangeRequested?.Invoke(App.Settings.WidgetHotkey) == false)
        {
            App.Settings.WidgetHotkey = previousWidgetHotkey;
            ShowToast(Strings.T("GlobalHotkeyUnavailable"));
        }

        var autoStartApplied = StartupManager.SetAutoStart(App.Settings.StartWithWindows, requestElevation: true);
        if (!autoStartApplied)
        {
            App.Settings.StartWithWindows = StartupManager.IsAutoStartEnabled();
        }
        LoadCurrentSettings();
        DefaultsReset?.Invoke();
        SaveAndNotify();
        ShowToast(Strings.T(autoStartApplied ? "SettingsSaved" : "AutoStartFailed"));
    }

    private void SaveAndNotify()
    {
        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
        SettingsChanged?.Invoke();
    }

    private void ShowToast(string message)
    {
        ToastText.Text = message;
        if (SystemParameters.ClientAreaAnimation)
        {
            var anim = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200));
            ToastText.BeginAnimation(OpacityProperty, anim);
        }
        else
        {
            ToastText.BeginAnimation(OpacityProperty, null);
            ToastText.Opacity = 1;
        }

        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void HotkeyBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not TextBox box) return;

        _capturingHotkey = true;
        _activeHotkeyBox = box;
        _heldHotkeyModifiers = ModifierKeys.None;
        box.Text = Strings.T("GlobalHotkeyCaptureHint");
        box.SelectAll();
    }

    private void HotkeyBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!_capturingHotkey || sender is not TextBox box) return;

        _capturingHotkey = false;
        _activeHotkeyBox = null;
        _heldHotkeyModifiers = ModifierKeys.None;
        box.Text = FormatStoredHotkey(CommittedHotkeyFor(box));
    }

    private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_capturingHotkey || sender is not TextBox box) return;

        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            Keyboard.ClearFocus();
            return;
        }

        var modifier = GlobalHotkeyService.GetModifier(key);
        if (modifier != ModifierKeys.None)
        {
            _heldHotkeyModifiers |= modifier;
            UpdateHotkeyPreview();
            return;
        }

        if (key == Key.None) return;

        var modifiers = _heldHotkeyModifiers | Keyboard.Modifiers;
        var candidate = GlobalHotkeyService.FormatHotkey(modifiers, key);
        box.Text = candidate;
        if (modifiers == ModifierKeys.None) return;
        if (!GlobalHotkeyService.HasRequiredModifiers(candidate))
        {
            ShowToast(Strings.T("GlobalHotkeyNeedsTwoModifiers"));
            return;
        }

        TryApplyHotkey(box, candidate);
        Keyboard.ClearFocus();
    }

    private void HotkeyBox_PreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (!_capturingHotkey) return;

        var modifier = GlobalHotkeyService.GetModifier(e.Key);
        if (modifier == ModifierKeys.None) return;

        _heldHotkeyModifiers &= ~modifier;
        UpdateHotkeyPreview();
        e.Handled = true;
    }

    private void HotkeyResetBtn_Click(object sender, RoutedEventArgs e) =>
        ApplyPresetHotkey(HotkeyBox, DefaultGlobalHotkey);

    private void HotkeyClearBtn_Click(object sender, RoutedEventArgs e) =>
        ApplyPresetHotkey(HotkeyBox, "");

    private void WidgetHotkeyResetBtn_Click(object sender, RoutedEventArgs e) =>
        ApplyPresetHotkey(WidgetHotkeyBox, DefaultWidgetHotkey);

    private void WidgetHotkeyClearBtn_Click(object sender, RoutedEventArgs e) =>
        ApplyPresetHotkey(WidgetHotkeyBox, "");

    private void ApplyPresetHotkey(TextBox box, string hotkey)
    {
        if (TryApplyHotkey(box, hotkey))
        {
            ShowToast(Strings.T("SettingsSaved"));
        }
    }

    private void FooterAboutButton_Click(object sender, RoutedEventArgs e)
    {
        CommitAccentIntensity();
        CloseRequested?.Invoke();
        AboutRequested?.Invoke(this, new RoutedEventArgs());
    }

    private bool _showConfirmationDetails;

    private void ConfirmationDetails_Click(object sender, RoutedEventArgs e)
    {
        _showConfirmationDetails = !_showConfirmationDetails;
        RefreshConfirmationSummary();
    }

    private void AskAll_Click(object sender, RoutedEventArgs e)
    {
        ConfirmationPreferences.AskAllAgain();
    }

    private void RefreshConfirmationSummary()
    {
        var prompts = Services.ConfirmationPreferences.All;
        var skipped = prompts.Count(prompt => prompt.IsSuppressed(App.Settings));
        ConfirmationSummary.Text = Strings.T("ConfirmationSummary", prompts.Count - skipped, prompts.Count);
        AskAllBtn.IsEnabled = skipped > 0;
        var searching = SettingsSearch.Tokenize(_searchQuery).Count > 0;
        ConfirmationDetails.Visibility = searching || _showConfirmationDetails ? Visibility.Visible : Visibility.Collapsed;
        ConfirmationDetailsBtn.Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
        ConfirmationDetailsBtn.Content = Strings.T(_showConfirmationDetails ? "HidePromptList" : "ShowPromptList");
    }

    private void WelcomeGuideBtn_Click(object sender, RoutedEventArgs e)
    {
        WelcomeGuideRequested?.Invoke();
    }

    private bool TryApplyHotkey(TextBox box, string hotkey)
    {
        if (!string.IsNullOrWhiteSpace(hotkey) && !GlobalHotkeyService.HasRequiredModifiers(hotkey))
        {
            ShowToast(Strings.T("GlobalHotkeyNeedsTwoModifiers"));
            return false;
        }

        var isWidget = ReferenceEquals(box, WidgetHotkeyBox);
        var requested = isWidget ? WidgetHotkeyChangeRequested : HotkeyChangeRequested;

        if (requested?.Invoke(hotkey) == false)
        {
            box.Text = FormatStoredHotkey(CommittedHotkeyFor(box));
            ShowToast(Strings.T("GlobalHotkeyUnavailable"));
            return false;
        }

        if (isWidget)
        {
            App.Settings.WidgetHotkey = hotkey;
            _committedWidgetHotkey = hotkey;
        }
        else
        {
            App.Settings.GlobalHotkey = hotkey;
            _committedHotkey = hotkey;
        }

        box.Text = FormatStoredHotkey(CommittedHotkeyFor(box));
        SaveAndNotify();
        return true;
    }

    private string CommittedHotkeyFor(TextBox box) =>
        ReferenceEquals(box, WidgetHotkeyBox) ? _committedWidgetHotkey : _committedHotkey;

    private void UpdateHotkeyPreview()
    {
        if (_activeHotkeyBox == null) return;

        var modifiers = _heldHotkeyModifiers | Keyboard.Modifiers;
        _activeHotkeyBox.Text = modifiers == ModifierKeys.None
            ? Strings.T("GlobalHotkeyCaptureHint")
            : GlobalHotkeyService.FormatHotkey(modifiers, Key.None) + " + ...";
    }

    private static string FormatStoredHotkey(string hotkey) =>
        string.Join(
            " + ",
            hotkey.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    public void RefreshLocalization()
    {
        TitleText.Text = Strings.T("SettingsTitle");
        SubtitleText.Text = Strings.T("SettingsSubtitle");

        // Section Headers
        SecProcessViewLbl.Text = Strings.T("ProcessViewSettings");
        SecGeneralLbl.Text = Strings.T("GeneralSettings");
        SecPerfLbl.Text = Strings.T("PerformanceSettings");
        SecSystemLbl.Text = Strings.T("SystemSettings");

        // Process View items
        ShowIdleTitleLbl.Text = Strings.T("ShowIdleProcessTitle");
        ShowIdleDescLbl.Text = Strings.T("ShowIdleProcessDesc");
        GroupByAppTitleLbl.Text = Strings.T("GroupByAppTitle");
        GroupByAppDescLbl.Text = Strings.T("GroupByAppDesc");
        HighlightSuspendedTitleLbl.Text = Strings.T("HighlightSuspendedTitle");
        HighlightSuspendedDescLbl.Text = Strings.T("HighlightSuspendedDesc");
        HighlightNewProcessesTitleLbl.Text = Strings.T("HighlightNewProcessesTitle");
        HighlightNewProcessesDescLbl.Text = Strings.T("HighlightNewProcessesDesc");
        HideSystemTitleLbl.Text = Strings.T("HideSystemProcessesTitle");
        HideSystemDescLbl.Text = Strings.T("HideSystemProcessesDesc");

        // General
        LanguageTitleLbl.Text = Strings.T("Language");
        LanguageDescLbl.Text = Strings.T("LanguageDesc");
        AutomationProperties.SetName(LangComboBox, Strings.T("Language"));
        ThemeTitleLbl.Text = Strings.T("Theme");
        ThemeDescLbl.Text = Strings.T("ThemeDesc");
        ThemeInstantNote.Text = Strings.T("ThemeInstantNote");
        WelcomeGuideTitleLbl.Text = Strings.T("SettingsWelcomeGuideTitle");
        WelcomeGuideDescLbl.Text = Strings.T("SettingsWelcomeGuideDesc");
        WelcomeGuideBtn.Content = Strings.T("SettingsWelcomeGuideBtn");
        AutomationProperties.SetName(WelcomeGuideBtn, Strings.T("SettingsWelcomeGuideBtn"));
        RefreshThemeCards();

        ConfirmationPreferences.LoadPreferences(App.Settings);
        RefreshConfirmationSummary();

        // Performance
        RefreshRateTitleLbl.Text = Strings.T("RefreshIntervalTitle");
        RefreshRateDescLbl.Text = Strings.T("RefreshIntervalDesc");

        // System
        StartWithWinTitleLbl.Text = Strings.T("StartWithWindowsTitle");
        StartWithWinDescLbl.Text = Strings.T("StartWithWindowsDesc");
        MinimizeToTrayOnMinimizeTitleLbl.Text = Strings.T("MinimizeToTrayOnMinimizeTitle");
        MinimizeToTrayOnMinimizeDescLbl.Text = Strings.T("MinimizeToTrayOnMinimizeDesc");
        MinimizeToTrayOnCloseTitleLbl.Text = Strings.T("MinimizeToTrayOnCloseTitle");
        MinimizeToTrayOnCloseDescLbl.Text = Strings.T("MinimizeToTrayOnCloseDesc");
        AlwaysOnTopTitleLbl.Text = Strings.T("AlwaysOnTopTitle");
        AlwaysOnTopDescLbl.Text = Strings.T("AlwaysOnTopDesc");
        UpdateNotificationsTitleLbl.Text = Strings.T("AutoUpdateTitle");
        UpdateNotificationsDescLbl.Text = Strings.T("AutoUpdateDesc");
        SuiteSuggestionsTitleLbl.Text = Strings.T("SuiteSuggestionsTitle");
        SuiteSuggestionsDescLbl.Text = Strings.T("SuiteSuggestionsDesc");
        AutomationProperties.SetName(SuiteSuggestionsSwitch, Strings.T("SuiteSuggestionsTitle"));
        HotkeyTitleLbl.Text = Strings.T("GlobalHotkeyTitle");
        HotkeyDescLbl.Text = Strings.T("GlobalHotkeyDesc");
        HotkeyResetBtn.ToolTip = Strings.T("GlobalHotkeyReset");
        HotkeyClearBtn.ToolTip = Strings.T("GlobalHotkeyClear");
        HotkeyBox.ToolTip = Strings.T("GlobalHotkeyCaptureHint");
        AutomationProperties.SetName(HotkeyBox, Strings.T("GlobalHotkeyTitle"));
        WidgetHotkeyTitleLbl.Text = Strings.T("WidgetHotkeyTitle");
        WidgetHotkeyDescLbl.Text = Strings.T("WidgetHotkeyDesc");
        WidgetHotkeyResetBtn.ToolTip = Strings.T("GlobalHotkeyReset");
        WidgetHotkeyClearBtn.ToolTip = Strings.T("GlobalHotkeyClear");
        WidgetHotkeyBox.ToolTip = Strings.T("GlobalHotkeyCaptureHint");
        AutomationProperties.SetName(WidgetHotkeyBox, Strings.T("WidgetHotkeyTitle"));
        AutomationProperties.SetName(HotkeyClearBtn, Strings.T("GlobalHotkeyClear"));
        AutomationProperties.SetName(HotkeyResetBtn, Strings.T("GlobalHotkeyReset"));
        FooterVersionText.Text = UpdateService.GetCurrentVersionLabel();
        FooterCopyrightText.Text = Strings.T("Copyright");
        FooterAboutButton.ToolTip = Strings.T("AboutCyberManager");
        AutomationProperties.SetName(FooterAboutButton, Strings.T("AboutCyberManager"));

        // Search field and empty state
        SettingsSearchPlaceholderLbl.Text = Strings.T("SettingsSearchPlaceholder");
        SettingsSearchEmptyLbl.Text = Strings.T("SettingsSearchEmpty");
        AutomationProperties.SetName(SettingsSearchBox, Strings.T("SettingsSearchLabel"));
        SettingsSearchClearBtn.ToolTip = Strings.T("SettingsSearchClear");
        AutomationProperties.SetName(SettingsSearchClearBtn, Strings.T("SettingsSearchClear"));
        RefreshTintSwatches();
        if (RefreshIntervalComboBox.Items.Count >= 3)
        {
            ((ComboBoxItem)RefreshIntervalComboBox.Items[0]).Content = Strings.T("RefreshFast");
            ((ComboBoxItem)RefreshIntervalComboBox.Items[1]).Content = Strings.T("RefreshNormal");
            ((ComboBoxItem)RefreshIntervalComboBox.Items[2]).Content = Strings.T("RefreshSlow");
        }

        // Buttons
        ResetBtn.Content = Strings.T("RestoreFactorySettings");
        ApplySearch();
    }

    private void SettingsSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressSearchChange) return;
        _searchQuery = SettingsSearchBox.Text ?? string.Empty;
        UpdateSearchChrome();
        ApplySearch();
    }

    private void SettingsSearchClearBtn_Click(object sender, RoutedEventArgs e) => ClearSearch(focusField: true);

    private void ClearSearch(bool focusField = true)
    {
        _suppressSearchChange = true;
        SettingsSearchBox.Text = string.Empty;
        _suppressSearchChange = false;
        _searchQuery = string.Empty;
        UpdateSearchChrome();
        ApplySearch();
        if (focusField && IsLoaded)
        {
            SettingsSearchBox.Focus();
            SettingsSearchBox.SelectAll();
        }
    }

    private void UpdateSearchChrome()
    {
        var hasText = !string.IsNullOrEmpty(SettingsSearchBox.Text);
        SettingsSearchPlaceholderLbl.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        SettingsSearchClearBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SettingsView_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        if (TryHandleEscapeKey()) e.Handled = true;
    }

    internal bool TryHandleEscapeKey()
    {
        if (_capturingHotkey || _activeHotkeyBox != null ||
            HotkeyBox.IsKeyboardFocusWithin || WidgetHotkeyBox.IsKeyboardFocusWithin)
            return false;
        if (LangComboBox.IsDropDownOpen || RefreshIntervalComboBox.IsDropDownOpen) return false;
        if (SettingsSearchBox.ContextMenu is { IsOpen: true }) return false;

        if (!string.IsNullOrWhiteSpace(_searchQuery))
        {
            ClearSearch(focusField: true);
            return true;
        }

        CloseRequested?.Invoke();
        return true;
    }

    private IEnumerable<string> ExtraSearchTexts(SettingsSearchEntry entry) => entry.Id switch
    {
        "general.language" => ComboOptionTexts(LangComboBox),
        "general.theme" => [ThemeCyberManagerNameText.Text, ThemeGrayNameText.Text, ThemeLightNameText.Text],
        "confirmations.list" => ConfirmationSearchTexts(),
        _ => []
    };

    private static IEnumerable<string> ComboOptionTexts(ComboBox box)
    {
        foreach (var item in box.Items)
        {
            if (item is ComboBoxItem { Content: string text } && !string.IsNullOrWhiteSpace(text))
                yield return text;
        }
    }

    private static IEnumerable<string> ConfirmationSearchTexts()
    {
        foreach (var preference in CyberManager.UI.Services.ConfirmationPreferences.All)
            yield return preference.DisplayName;
    }

    private bool _syncingSections;

    private void SectionChanged(object sender, RoutedEventArgs e)
    {
        if (_initializing || _syncingSections || sender is not Expander section || e.OriginalSource != section) return;
        if (SettingsSearch.Tokenize(_searchQuery).Count > 0)
        {
            section.IsExpanded = true;
            return;
        }

        if (section.IsExpanded) App.Settings.CollapsedSettingsSections.Remove(section.Name);
        else App.Settings.CollapsedSettingsSections.Add(section.Name);
        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
    }

    private void ApplySearch()
    {
        var tokens = SettingsSearch.Tokenize(_searchQuery);
        var active = tokens.Count > 0;

        string[] confirmationSectionTexts =
        [
            Strings.T("ConfirmationsTitle"),
            Strings.T("ConfirmationsDescription"),
            Strings.T("ConfirmationsOnlyOmitted"),
            Strings.T("AskAllAgain"),
            Strings.T("ShowPromptList"),
            Strings.T("HidePromptList"),
            Strings.T("ReactivateConfirmation")
        ];
        var confirmationSectionMatched = !active || SettingsSearch.Matches(_searchQuery, confirmationSectionTexts);

        var matched = SettingsSearch.Filter(_searchQuery, key => Strings.T(key), ExtraSearchTexts)
            .Select(entry => entry.Id)
            .ToHashSet(StringComparer.Ordinal);

        bool M(string id) => matched.Contains(id);
        Visibility V(string id) => M(id) ? Visibility.Visible : Visibility.Collapsed;
        static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

        AlertCard.Visibility = V("alerts");
        // General & Appearance
        bool lang = M("general.language");
        bool theme = M("general.theme");
        bool tint = M("general.tint");
        bool intensity = M("general.intensity");
        bool welcome = M("general.welcomeGuide");
        LangRow.Visibility = Show(lang);
        // Theme, tint and intensity share one card: each block hides on its own
        // and a separator only shows when both neighbouring blocks are on screen.
        ThemeBlock.Visibility = Show(theme);
        TintSection.Visibility = Show(tint);
        TintSep.Visibility = Show(theme && tint);
        IntensitySection.Visibility = Show(intensity);
        IntensitySep.Visibility = Show(tint && intensity);
        ThemeSection.Visibility = Show(theme || tint || intensity);
        WelcomeGuideRow.Visibility = Show(welcome);
        bool generalAny = lang || theme || tint || intensity;
        GeneralCard.Visibility = Show(generalAny);
        SecGeneralLbl.Visibility = Show(generalAny);
        SecGeneralDescLbl.Visibility = SecGeneralLbl.Visibility;
        LangSep.Visibility = Show(lang && (theme || tint || intensity));

        // Process List
        ShowIdleRow.Visibility = V("process.showIdle");
        GroupByAppRow.Visibility = V("process.groupByApp");
        HighlightSuspendedRow.Visibility = V("process.dimSuspended");
        HighlightNewProcessesRow.Visibility = V("process.highlightNew");
        HideSystemRow.Visibility = V("process.hideSystem");
        bool showIdle = M("process.showIdle");
        bool groupByApp = M("process.groupByApp");
        bool dimSuspended = M("process.dimSuspended");
        bool highlightNew = M("process.highlightNew");
        bool hideSystem = M("process.hideSystem");
        ProcessViewCard.Visibility = Show(showIdle || groupByApp || dimSuspended || highlightNew || hideSystem);
        SecProcessViewLbl.Visibility = ProcessViewCard.Visibility;
        SecProcessViewDescLbl.Visibility = SecProcessViewLbl.Visibility;
        ProcessSep1.Visibility = Show(showIdle && groupByApp);
        ProcessSep2.Visibility = Show(groupByApp && dimSuspended);
        ProcessSep3.Visibility = Show(dimSuspended && highlightNew);
        ProcessSep4.Visibility = Show(highlightNew && hideSystem);

        // Performance & Engine
        bool refresh = M("performance.refreshInterval");
        RefreshRow.Visibility = Show(refresh);
        PerformanceCard.Visibility = Show(refresh);
        SecPerfLbl.Visibility = Show(refresh);
        SecPerfDescLbl.Visibility = SecPerfLbl.Visibility;

        // System & Integration
        StartWithWinRow.Visibility = V("system.startWithWindows");
        MinimizeTrayRow.Visibility = V("system.minimizeToTray");
        CloseTrayRow.Visibility = V("system.closeToTray");
        AlwaysOnTopRow.Visibility = V("system.alwaysOnTop");
        UpdateNotificationsRow.Visibility = V("system.updateNotifications");
        SuiteSuggestionsRow.Visibility = V("system.suiteSuggestions");
        bool startWithWindows = M("system.startWithWindows");
        bool minimizeToTray = M("system.minimizeToTray");
        bool closeToTray = M("system.closeToTray");
        bool alwaysOnTop = M("system.alwaysOnTop");
        bool updateNotifications = M("system.updateNotifications");
        bool suiteSuggestions = M("system.suiteSuggestions");
        bool systemAny = startWithWindows || minimizeToTray || closeToTray || alwaysOnTop || updateNotifications || suiteSuggestions;
        SystemCard.Visibility = Show(systemAny);
        SecSystemLbl.Visibility = Show(systemAny);
        SecSystemDescLbl.Visibility = SecSystemLbl.Visibility;
        SysSep1.Visibility = Show(startWithWindows && minimizeToTray);
        SysSep2.Visibility = Show(minimizeToTray && closeToTray);
        SysSep3.Visibility = Show(closeToTray && alwaysOnTop);
        SysSep4.Visibility = Show(alwaysOnTop && updateNotifications);
        SysSep5.Visibility = Show(updateNotifications && suiteSuggestions);

        // Global and widget hotkeys
        GlobalHotkeyCard.Visibility = V("hotkeys.global");
        WidgetHotkeyCard.Visibility = V("hotkeys.widget");

        // Confirmations
        bool confirmations = M("confirmations.list");
        ConfirmationsHeader.Visibility = Show(confirmations);
        ConfirmationsCard.Visibility = Show(confirmations);
        ConfirmationPreferences.ApplySearch(tokens, confirmationSectionMatched);
        RefreshConfirmationSummary();

        // More
        ResetDefaultsRow.Visibility = V("reset.factory");
        MoreSep.Visibility = Show(welcome && M("reset.factory"));

        _syncingSections = true;
        try
        {
            void UpdateSection(Expander section, Visibility visibility)
            {
                section.Visibility = visibility;
                section.IsExpanded = active || !App.Settings.CollapsedSettingsSections.Contains(section.Name);
            }
            UpdateSection(GeneralGroup, GeneralCard.Visibility);
            UpdateSection(ProcessViewGroup, ProcessViewCard.Visibility);
            UpdateSection(PerfGroup, PerformanceCard.Visibility);
            UpdateSection(SystemGroup, SystemCard.Visibility);
            UpdateSection(HotkeysGroup, Show(M("hotkeys.global") || M("hotkeys.widget")));
            UpdateSection(ConfirmationsGroup, ConfirmationsCard.Visibility);
            UpdateSection(AlertsGroup, AlertCard.Visibility);
            UpdateSection(MoreGroup, Show(welcome || M("reset.factory")));
        }
        finally
        {
            _syncingSections = false;
        }

        SettingsSearchEmptyPanel.Visibility = Show(active && matched.Count == 0);
        if (active)
        {
            var count = matched.Count;
            SettingsSearchStatusLbl.Text = count == 1
                ? Strings.T("SettingsSearchResultOne")
                : Strings.T("SettingsSearchResultMany", count);
            SettingsSearchStatusLbl.Visibility = Visibility.Visible;
        }
        else
        {
            SettingsSearchStatusLbl.Text = string.Empty;
            SettingsSearchStatusLbl.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>
    /// The existing theme keys carry both parts of a card label ("Dark — Charcoal &amp; Indigo"),
    /// so the bold name and the muted descriptor are split from the one translated value instead
    /// of duplicating the palette names in XAML.
    /// </summary>
    /// <summary>
    /// Refreshes the three theme cards: palette-driven mini previews, localized names and
    /// the selected card highlight. Runs on localization refresh and whenever the user
    /// picks a theme, because the selection visuals are code-driven.
    /// </summary>
    private void RefreshThemeCards() => RefreshThemeCards(App.Settings.ColorIntensity);

    private void RefreshThemeCards(int intensity)
    {
        ApplyThemeCard(ThemeCyberManagerRadio, ThemeCyberManagerNameText, ThemeCyberManagerPreview, "ThemeCyberManager", AppTheme.CyberManager, intensity);
        ApplyThemeCard(ThemeGrayRadio, ThemeGrayNameText, ThemeGrayPreview, "ThemeGray", AppTheme.Gray, intensity);
        ApplyThemeCard(ThemeLightRadio, ThemeLightNameText, ThemeLightPreview, "ThemeLight", AppTheme.Light, intensity);
    }

    private static void ApplyThemeCard(RadioButton card, TextBlock name, Border preview, string key, AppTheme theme, int intensity)
    {
        var label = Strings.T(key);
        var separator = label.IndexOf(" \u2014 ", StringComparison.Ordinal);
        var themeName = separator < 0 ? label : label[..separator];

        name.Text = themeName;
        AutomationProperties.SetName(card, themeName);

        var palette = ThemeManager.Get(theme);
        FillPreview(preview, theme, App.Settings.AccentTint, intensity);

        var selected = card.IsChecked == true;
        name.FontWeight = selected ? FontWeights.Bold : FontWeights.Normal;
        name.SetResourceReference(TextBlock.ForegroundProperty, selected ? "TextBrush" : "SubTextBrush");

        if (selected)
        {
            var (accent, _) = AccentTints.ForFill(theme, App.Settings.AccentTint, intensity);
            preview.BorderBrush = PalBrush(accent);
            preview.Effect = new DropShadowEffect
            {
                Color = (Color)ColorConverter.ConvertFromString(accent)!,
                BlurRadius = 14,
                ShadowDepth = 0,
                Opacity = 0.8
            };
        }
        else
        {
            preview.BorderBrush = PalBrush(palette.Border);
            preview.Effect = null;
        }
    }

    /// <summary>Builds the mini mockup of a theme: accent dots, one bright line, two dim lines.</summary>
    internal static void FillPreview(Border preview, AppTheme theme, string? tint, int intensity = AccentTints.DefaultIntensity)
    {
        var palette = ThemeManager.Get(theme);
        var (accent, _) = AccentTints.ForFill(theme, tint, intensity);
        preview.Background = PalBrush(palette.Bg);
        var grid = new Grid { Margin = new Thickness(14, 11, 14, 11) };

        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        AddPreviewLine(lines, 66, palette.Text, 0);
        AddPreviewLine(lines, 50, palette.SubText, 6);
        AddPreviewLine(lines, 58, palette.SubText, 6);

        grid.Children.Add(lines);
        grid.Children.Add(new System.Windows.Shapes.Ellipse
        {
            Width = 7,
            Height = 7,
            Fill = PalBrush(accent),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        });
        grid.Children.Add(new System.Windows.Shapes.Ellipse
        {
            Width = 7,
            Height = 7,
            Fill = PalBrush(accent),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom
        });

        preview.Child = grid;
    }

    private static void AddPreviewLine(StackPanel panel, double width, string colorHex, double topMargin)
    {
        panel.Children.Add(new Border
        {
            Width = width,
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Background = PalBrush(colorHex),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, topMargin, 0, 0)
        });
    }

    private static SolidColorBrush PalBrush(string hex) =>
        new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
}
