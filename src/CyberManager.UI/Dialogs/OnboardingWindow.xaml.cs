using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;

namespace CyberManager.UI.Dialogs;

public partial class OnboardingWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action? _onLiveSettingsChanged;
    private readonly bool _isReplay;
    private readonly bool _persist;
    private bool _syncingControls;
    private bool _allowClose;
    private bool _completing;
    private readonly IInputElement? _openerFocus;
    private readonly Dictionary<Lang, Button> _languageCards = new();
    private readonly List<TintSwatchControl> _tintSwatches = new();

    public int CurrentStep { get; private set; }

    public bool CompletedNormally { get; private set; }

    public OnboardingWindow(
        bool isReplay = false,
        Action? onLiveSettingsChanged = null,
        AppSettings? settings = null,
        bool persist = true)
    {
        _isReplay = isReplay;
        _onLiveSettingsChanged = onLiveSettingsChanged;
        _settings = settings ?? App.Settings;
        _persist = persist;
        _openerFocus = Keyboard.FocusedElement;

        InitializeComponent();
        // Match About's borderless transparent host; native chrome adds a second
        // outline on Windows 11 around the custom rounded surface.
        PreviewKeyDown += OnPreviewKeyDown;
        Closed += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            if (_openerFocus is UIElement opener && opener.IsVisible)
            {
                opener.Focus();
            }
        }));
        Loaded += (_, _) =>
        {
            FitToWorkArea();
            FocusCurrentStep();
        };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(FitToWorkArea));

        BuildLanguageCards();
        BuildTintSwatches();
        SyncControlsFromSettings();
        ApplyLocalization();
        ShowStep(0, focus: false);
    }

    public void GoToStep(int step)
    {
        ShowStep(step);
    }

    public void SelectThemeOption(AppTheme theme)
    {
        if (_settings.Theme != theme)
        {
            _settings.Theme = theme;
            if (Application.Current != null)
            {
                ThemeManager.Apply(theme, _settings.AccentTint, _settings.ColorIntensity);
            }
            PersistLive();
            _onLiveSettingsChanged?.Invoke();
        }
        RefreshSelections();
    }

    public void SelectTintOption(string tintId)
    {
        var resolved = AccentTints.Resolve(tintId).Id;
        if (!string.Equals(_settings.AccentTint, resolved, StringComparison.OrdinalIgnoreCase))
        {
            _settings.AccentTint = resolved;
            if (Application.Current != null)
            {
                ThemeManager.Apply(_settings.Theme, resolved, _settings.ColorIntensity);
            }
            PersistLive();
            _onLiveSettingsChanged?.Invoke();
        }
        RefreshSelections();
    }

    public void SelectLanguageOption(Lang lang)
    {
        if (_settings.Language != lang || Strings.Current != lang)
        {
            _settings.Language = lang;
            Strings.Current = lang;
            PersistLive();
            ApplyLocalization();
            _onLiveSettingsChanged?.Invoke();
        }
        RefreshSelections();
    }

    private void FitToWorkArea()
    {
        var area = WorkAreaMaximize.GetWorkAreaDip(this);
        MaxHeight = Math.Max(1, area.Height - 32);
        MinHeight = Math.Min(430, MaxHeight);
        Height = Math.Min(550, MaxHeight);
        Width = Math.Min(600, Math.Max(1, area.Width - 32));
        Left = Math.Clamp(Left, area.Left + 16, Math.Max(area.Left + 16, area.Right - Width - 16));
        Top = Math.Clamp(Top, area.Top + 16, Math.Max(area.Top + 16, area.Bottom - Height - 16));
    }

    private void SyncControlsFromSettings()
    {
        _syncingControls = true;
        try
        {
            TrayOnCloseToggle.IsChecked = _settings.MinimizeToTrayOnClose;
            GroupProcessesToggle.IsChecked = _settings.GroupProcesses;
            foreach (var swatch in _tintSwatches)
            {
                if (swatch.Tag is string id)
                {
                    swatch.IsChecked = string.Equals(id, _settings.AccentTint, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
        finally
        {
            _syncingControls = false;
        }
    }

    private void ShowStep(int step, bool focus = true)
    {
        CurrentStep = Math.Clamp(step, 0, 2);

        StepWelcomePanel.Visibility = CurrentStep == 0 ? Visibility.Visible : Visibility.Collapsed;
        StepBehaviorPanel.Visibility = CurrentStep == 1 ? Visibility.Visible : Visibility.Collapsed;
        StepReadyPanel.Visibility = CurrentStep == 2 ? Visibility.Visible : Visibility.Collapsed;

        BackBtn.Visibility = CurrentStep > 0 ? Visibility.Visible : Visibility.Collapsed;
        SkipBtn.Visibility = CurrentStep < 2 ? Visibility.Visible : Visibility.Collapsed;

        UpdateActionLabels();
        UpdateStepBadges();
        RefreshSelections();
        StepBodyScrollViewer.ScrollToTop();
        if (focus)
        {
            if (IsLoaded)
            {
                FocusCurrentStep();
            }
            else
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                {
                    if (IsLoaded) FocusCurrentStep();
                }));
            }
        }
    }

    private void UpdateActionLabels()
    {
        var primary = CurrentStep < 2
            ? Strings.T("OnboardingNext")
            : (_isReplay ? Strings.T("Close") : Strings.T("OnboardingFinish"));
        NextBtnText.Text = primary;
        AutomationProperties.SetName(NextBtn, primary);
        AutomationProperties.SetAcceleratorKey(NextBtn, "Enter");

        SkipBtnText.Text = Strings.T("OnboardingSkip");
        AutomationProperties.SetName(SkipBtn, Strings.T("OnboardingSkip"));
        AutomationProperties.SetAcceleratorKey(SkipBtn, "Esc");

        BackBtn.Content = Strings.T("OnboardingBack");
        AutomationProperties.SetName(BackBtn, Strings.T("OnboardingBack"));
    }

    private void ApplyLocalization()
    {
        Title = Strings.T("OnboardingTitle");
        AutomationProperties.SetName(CloseBtn, Strings.T("Close"));

        StepBadgeText0.Text = Strings.T("OnboardingStep1");
        StepBadgeText1.Text = Strings.T("OnboardingStep2");
        StepBadgeText2.Text = Strings.T("OnboardingStep3");

        WelcomeHeadingText.Text = Strings.T("OnboardingWelcomeHeading");
        WelcomeSubtitleText.Text = Strings.T("OnboardingWelcomeSubtitle");
        LanguageSectionText.Text = Strings.T("OnboardingLanguageLabel").ToUpperInvariant();
        ThemeSectionText.Text = Strings.T("OnboardingThemeLabel").ToUpperInvariant();
        ThemeDescText.Text = Strings.T("ThemeDesc");
        TintSectionText.Text = Strings.T("AccentTintLabel").ToUpperInvariant();
        TintDescText.Text = Strings.T("AccentTintDesc");

        BehaviorHeadingText.Text = Strings.T("OnboardingBehaviorHeading");
        BehaviorSubtitleText.Text = Strings.T("OnboardingBehaviorSubtitle");
        RefreshRateSectionText.Text = Strings.T("OnboardingRefreshRateLabel").ToUpperInvariant();
        RefreshFastText.Text = Strings.T("RefreshFast");
        RefreshNormalText.Text = Strings.T("RefreshNormal");
        RefreshSlowText.Text = Strings.T("RefreshSlow");

        TrayOnCloseTitleText.Text = Strings.T("MinimizeToTrayOnCloseTitle");
        TrayOnCloseDescText.Text = Strings.T("OnboardingTrayOnCloseDesc");
        GroupProcessesTitleText.Text = Strings.T("GroupByAppTitle");
        GroupProcessesDescText.Text = Strings.T("OnboardingGroupProcessesDesc");
        AutomationProperties.SetName(TrayOnCloseToggle, Strings.T("MinimizeToTrayOnCloseTitle"));
        AutomationProperties.SetName(GroupProcessesToggle, Strings.T("GroupByAppTitle"));

        ReadyHeadingText.Text = Strings.T("OnboardingReadyHeading");
        ReadySubtitleText.Text = Strings.T("OnboardingReadySubtitle");
        TipHotkeyTitleText.Text = Strings.T("OnboardingTipHotkeyTitle");
        TipHotkeyDescText.Text = Strings.T("OnboardingTipHotkeyDesc");
        TipCompactTitleText.Text = Strings.T("OnboardingTipCompactTitle");
        TipCompactDescText.Text = Strings.T("OnboardingTipCompactDesc");
        TipTrayTitleText.Text = Strings.T("OnboardingTipTrayTitle");
        TipTrayDescText.Text = Strings.T("OnboardingTipTrayDesc");

        SaveErrorText.Text = Strings.T("OnboardingSaveError");
        foreach (var swatch in _tintSwatches)
        {
            if (swatch.Tag is string id)
            {
                var name = Strings.T(id);
                AutomationProperties.SetName(swatch, name);
                swatch.ToolTip = name;
            }
        }

        UpdateActionLabels();
        UpdateStepBadges();
        RefreshSelections();
    }

    private void UpdateStepBadges()
    {
        var labels = new[] { Strings.T("OnboardingStep1"), Strings.T("OnboardingStep2"), Strings.T("OnboardingStep3") };
        var badges = new[] { (StepBadge0, StepBadgeText0), (StepBadge1, StepBadgeText1), (StepBadge2, StepBadgeText2) };
        for (var i = 0; i < badges.Length; i++)
        {
            var (badge, text) = badges[i];
            var active = i == CurrentStep;
            var done = i < CurrentStep;
            badge.SetResourceReference(Border.BackgroundProperty, active ? "AccentDeepBrush" : "HeaderBgBrush");
            text.SetResourceReference(TextBlock.ForegroundProperty, active ? "AccentDeepFgBrush" : (done ? "TextBrush" : "SubTextBrush"));
            AutomationProperties.SetName(text, Strings.T("OnboardingStepProgress", i + 1, labels[i]));
            AutomationProperties.SetItemStatus(text, active ? Strings.T("OnboardingStepCurrent") : string.Empty);
        }
    }

    /// <summary>
    /// Builds one choice card per shipped language from the registry, showing the
    /// name in its own language so six cards fit without a hardcoded pair.
    /// </summary>
    private void BuildLanguageCards()
    {
        if (_languageCards.Count > 0) return;

        LanguageCardsHost.Children.Clear();
        var style = (Style)FindResource("OnbChoiceCardBtn");

        for (var index = 0; index < Languages.All.Count; index++)
        {
            var language = Languages.All[index];
            var name = new TextBlock
            {
                Text = language.NativeName,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

            var card = new Button
            {
                Style = style,
                Content = name,
                Padding = new Thickness(8, 8, 8, 8),
                Margin = new Thickness(0, 0, index == Languages.All.Count - 1 ? 0 : 5, 0)
            };
            AutomationProperties.SetName(card, language.NativeName);
            card.Click += (_, _) => SelectLanguageOption(language);

            _languageCards[language] = card;
            LanguageCardsHost.Children.Add(card);
        }
    }

    private void BuildTintSwatches()
    {
        if (_tintSwatches.Count > 0) return;

        TintSwatchHost.Children.Clear();
        foreach (var tint in AccentTints.All)
        {
            var swatch = new TintSwatchControl
            {
                Tag = tint.Id,
                GroupName = "OnboardingAccentTintGroup",
                IsChecked = string.Equals(tint.Id, _settings.AccentTint, StringComparison.OrdinalIgnoreCase),
                Margin = new Thickness(0, 0, 10, 0)
            };
            swatch.Checked += TintSwatch_Checked;
            // The swatch shows the colour only, so the name lives in the tooltip.
            swatch.ToolTip = Strings.T(tint.Id);
            AutomationProperties.SetName(swatch, Strings.T(tint.Id));
            swatch.Refresh(_settings.Theme, _settings.ColorIntensity);
            TintSwatchHost.Children.Add(swatch);
            _tintSwatches.Add(swatch);
        }
    }

    private void TintSwatch_Checked(object sender, RoutedEventArgs e)
    {
        if (_syncingControls) return;
        if (sender is TintSwatchControl { Tag: string id })
        {
            SelectTintOption(id);
        }
    }

    private void RefreshTintSwatches()
    {
        _syncingControls = true;
        try
        {
            foreach (var swatch in _tintSwatches)
            {
                if (swatch.Tag is string id)
                {
                    swatch.IsChecked = string.Equals(id, _settings.AccentTint, StringComparison.OrdinalIgnoreCase);
                    swatch.ToolTip = Strings.T(id);
                    AutomationProperties.SetName(swatch, Strings.T(id));
                }
                swatch.Refresh(_settings.Theme, _settings.ColorIntensity);
            }
        }
        finally
        {
            _syncingControls = false;
        }
    }

    private void RefreshSelections()
    {
        foreach (var (language, card) in _languageCards)
        {
            SetCardSelected(card, _settings.Language == language);
        }

        ApplyThemeCard(ThemeDefaultBtn, ThemeDefaultPreview, ThemeDefaultNameText, "ThemeCyberManager", AppTheme.CyberManager);
        ApplyThemeCard(ThemeGrayBtn, ThemeGrayPreview, ThemeGrayNameText, "ThemeGray", AppTheme.Gray);
        ApplyThemeCard(ThemeLightBtn, ThemeLightPreview, ThemeLightNameText, "ThemeLight", AppTheme.Light);
        RefreshTintSwatches();

        SetCardSelected(RefreshFastBtn, _settings.RefreshIntervalMs <= 550);
        SetCardSelected(RefreshNormalBtn, _settings.RefreshIntervalMs > 550 && _settings.RefreshIntervalMs < 1500);
        SetCardSelected(RefreshSlowBtn, _settings.RefreshIntervalMs >= 1500);
    }

    private void ApplyThemeCard(Button button, Border preview, TextBlock nameText, string stringKey, AppTheme theme)
    {
        var fullLabel = Strings.T(stringKey);
        var dashIdx = fullLabel.IndexOf(" \u2014 ", StringComparison.Ordinal);
        var title = dashIdx < 0 ? fullLabel : fullLabel[..dashIdx];

        nameText.Text = title;
        AutomationProperties.SetName(button, title);

        var selected = _settings.Theme == theme;
        SetCardSelected(button, selected);
        nameText.SetResourceReference(TextBlock.ForegroundProperty, selected ? "TextBrush" : "SubTextBrush");
        nameText.FontWeight = selected ? FontWeights.Bold : FontWeights.SemiBold;

        var palette = ThemeManager.Get(theme);
        var (accent, _) = AccentTints.ForFill(theme, _settings.AccentTint, _settings.ColorIntensity);
        preview.Background = PalBrush(palette.Bg);
        preview.BorderBrush = selected
            ? PalBrush(accent)
            : PalBrush(palette.Border);
        preview.Child = BuildThemePreviewContent(palette, accent);
    }

    private static Grid BuildThemePreviewContent(ThemeManager.Palette palette, string accent)
    {
        var grid = new Grid { Margin = new Thickness(8, 7, 8, 7) };
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(new Border
        {
            Height = 4,
            Width = 54,
            CornerRadius = new CornerRadius(2),
            Background = PalBrush(palette.Text),
            HorizontalAlignment = HorizontalAlignment.Left
        });
        stack.Children.Add(new Border
        {
            Height = 3,
            Width = 38,
            CornerRadius = new CornerRadius(1.5),
            Background = PalBrush(palette.SubText),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 5, 0, 0)
        });
        stack.Children.Add(new Border
        {
            Height = 3,
            Width = 46,
            CornerRadius = new CornerRadius(1.5),
            Background = PalBrush(accent),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 5, 0, 0)
        });
        grid.Children.Add(stack);
        return grid;
    }

    private static void SetCardSelected(Button button, bool selected)
    {
        button.SetResourceReference(Button.BorderBrushProperty, selected ? "AccentBrush" : "BorderBrush");
        button.SetResourceReference(Button.BackgroundProperty, selected ? "SelectionBgBrush" : "CardSecondaryBrush");
        button.BorderThickness = selected ? new Thickness(1.5) : new Thickness(1);
    }

    private static SolidColorBrush PalBrush(string hex) =>
        new((Color)ColorConverter.ConvertFromString(hex)!);

    private void SelectRefreshInterval(double intervalMs)
    {
        _settings.RefreshIntervalMs = intervalMs;
        PersistLive();
        _onLiveSettingsChanged?.Invoke();
        RefreshSelections();
    }

    private void ThemeDefaultBtn_Click(object sender, RoutedEventArgs e) => SelectThemeOption(AppTheme.CyberManager);

    private void ThemeGrayBtn_Click(object sender, RoutedEventArgs e) => SelectThemeOption(AppTheme.Gray);

    private void ThemeLightBtn_Click(object sender, RoutedEventArgs e) => SelectThemeOption(AppTheme.Light);

    private void RefreshFastBtn_Click(object sender, RoutedEventArgs e) => SelectRefreshInterval(500);

    private void RefreshNormalBtn_Click(object sender, RoutedEventArgs e) => SelectRefreshInterval(800);

    private void RefreshSlowBtn_Click(object sender, RoutedEventArgs e) => SelectRefreshInterval(2000);

    private void BehaviorToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingControls) return;

        _settings.MinimizeToTrayOnClose = TrayOnCloseToggle.IsChecked == true;
        _settings.GroupProcesses = GroupProcessesToggle.IsChecked == true;
        PersistLive();
        _onLiveSettingsChanged?.Invoke();
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        ShowStep(CurrentStep - 1);
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        AdvanceOnboarding();
    }

    private void AdvanceOnboarding()
    {
        if (CurrentStep < 2)
        {
            ShowStep(CurrentStep + 1);
            return;
        }
        FinishOnboarding();
    }

    private void Skip_Click(object sender, RoutedEventArgs e) => FinishOnboarding();

    private void Close_Click(object sender, RoutedEventArgs e) => FinishOnboarding();

    private void FinishOnboarding()
    {
        if (!TryCompleteOnboarding()) return;
        _allowClose = true;
        Close();
    }

    private bool TryCompleteOnboarding()
    {
        if (_completing) return false;
        _completing = true;
        try
        {
            if (!_isReplay)
            {
                var previous = _settings.OnboardingCompleted;
                _settings.OnboardingCompleted = true;
                if (_persist && !_settings.TrySave())
                {
                    _settings.OnboardingCompleted = previous;
                    ShowSaveError();
                    return false;
                }
            }
            else if (_persist && !_settings.TrySave())
            {
                ShowSaveError();
                return false;
            }

            HideSaveError();
            CompletedNormally = true;
            return true;
        }
        finally
        {
            _completing = false;
        }
    }

    private bool PersistLive()
    {
        if (!_persist) return true;
        if (_settings.TrySave())
        {
            HideSaveError();
            return true;
        }
        ShowSaveError();
        return false;
    }

    private void ShowSaveError()
    {
        SaveErrorText.Text = Strings.T("OnboardingSaveError");
        SaveErrorBanner.Visibility = Visibility.Visible;
        StepBodyScrollViewer.ScrollToTop();
    }

    private void HideSaveError()
    {
        SaveErrorBanner.Visibility = Visibility.Collapsed;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_allowClose)
        {
            base.OnClosing(e);
            return;
        }
        if (!TryCompleteOnboarding())
        {
            e.Cancel = true;
            return;
        }
        _allowClose = true;
        base.OnClosing(e);
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (FindVisualParent<ButtonBase>(e.OriginalSource as DependencyObject) != null) return;
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            FinishOnboarding();
            return;
        }

        if (e.Key == Key.Tab)
        {
            if (MoveFocusByTab((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift))
            {
                e.Handled = true;
            }
            return;
        }

        if (e.Key == Key.Enter &&
            Keyboard.Modifiers == ModifierKeys.None &&
            !IsInteractiveControl(Keyboard.FocusedElement as DependencyObject))
        {
            e.Handled = true;
            AdvanceOnboarding();
        }
    }

    private void FocusCurrentStep()
    {
        if (!IsLoaded) return;

        FrameworkElement target = CurrentStep switch
        {
            0 => _languageCards.TryGetValue(_settings.Language, out var languageCard)
                ? languageCard
                : WelcomeHeadingText,
            1 => SelectedRefreshButton(),
            _ => ReadyHeadingText
        };
        target.Focus();
        Keyboard.Focus(target);
    }

    private Button SelectedRefreshButton()
    {
        if (_settings.RefreshIntervalMs <= 550) return RefreshFastBtn;
        if (_settings.RefreshIntervalMs >= 1500) return RefreshSlowBtn;
        return RefreshNormalBtn;
    }

    private bool MoveFocusByTab(bool shift)
    {
        var controls = new List<Control>();
        CollectFocusableControls(this, controls);
        if (controls.Count == 0) return false;

        var focused = Keyboard.FocusedElement as DependencyObject;
        var index = -1;
        for (var i = 0; i < controls.Count; i++)
        {
            if (ReferenceEquals(controls[i], focused) ||
                (focused is DependencyObject element && controls[i].IsAncestorOf(element)))
            {
                index = i;
                break;
            }
        }

        int next;
        if (index < 0)
        {
            next = shift ? controls.Count - 1 : 0;
        }
        else
        {
            next = shift ? (index - 1 + controls.Count) % controls.Count : (index + 1) % controls.Count;
        }

        var target = controls[next];
        if (!target.Focus()) return false;
        Keyboard.Focus(target);
        return true;
    }

    private static void CollectFocusableControls(DependencyObject root, List<Control> result)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Control control &&
                control.Focusable &&
                control.IsVisible &&
                control.IsEnabled &&
                control.Visibility == Visibility.Visible &&
                KeyboardNavigation.GetIsTabStop(control))
            {
                result.Add(control);
            }
            CollectFocusableControls(child, result);
        }
    }

    private static bool IsInteractiveControl(DependencyObject? source)
    {
        while (source != null)
        {
            if (source is ButtonBase or TextBoxBase or ComboBox or Slider or ScrollBar) return true;
            source = VisualTreeWalk.GetParent(source) ?? LogicalTreeHelper.GetParent(source);
        }
        return false;
    }

    private static T? FindVisualParent<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source != null)
        {
            if (source is T match) return match;
            source = VisualTreeWalk.GetParent(source);
        }
        return null;
    }
}
