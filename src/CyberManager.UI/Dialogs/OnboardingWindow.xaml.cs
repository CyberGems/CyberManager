using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;

namespace CyberManager.UI.Dialogs;

public partial class OnboardingWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action? _onLiveSettingsChanged;
    private readonly bool _isReplay;
    private readonly bool _persist;
    private bool _syncingControls;
    private readonly Dictionary<Lang, (Button Card, TextBlock Tag)> _languageCards = new();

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

        InitializeComponent();
        // Match About's borderless transparent host; native chrome adds a second
        // outline on Windows 11 around the custom rounded surface.
        PreviewKeyDown += OnPreviewKeyDown;
        Loaded += (_, _) => FitToWorkArea();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(FitToWorkArea));

        BuildLanguageCards();
        SyncControlsFromSettings();
        ApplyLocalization();
        ShowStep(0);
    }

    public void GoToStep(int step)
    {
        ShowStep(step);
    }

    private void FitToWorkArea()
    {
        var area = WorkAreaMaximize.GetWorkAreaDip(this);
        MaxHeight = Math.Max(1, area.Height - 32);
        MinHeight = Math.Min(430, MaxHeight);
        Height = Math.Min(550, MaxHeight);
        Width = Math.Min(590, Math.Max(1, area.Width - 32));
        Left = Math.Clamp(Left, area.Left + 16, Math.Max(area.Left + 16, area.Right - Width - 16));
        Top = Math.Clamp(Top, area.Top + 16, Math.Max(area.Top + 16, area.Bottom - Height - 16));
    }

    public void SelectThemeOption(AppTheme theme)
    {
        if (_settings.Theme != theme)
        {
            _settings.Theme = theme;
            if (Application.Current != null)
            {
                ThemeManager.Apply(theme, _settings.AccentTint);
            }
            PersistIfNeeded();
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
            PersistIfNeeded();
            ApplyLocalization();
            _onLiveSettingsChanged?.Invoke();
        }
        RefreshSelections();
    }

    private void SyncControlsFromSettings()
    {
        _syncingControls = true;
        try
        {
            StartWithWinToggle.IsChecked = _settings.StartWithWindows;
            TrayOnCloseToggle.IsChecked = _settings.MinimizeToTrayOnClose;
            GroupProcessesToggle.IsChecked = _settings.GroupProcesses;
        }
        finally
        {
            _syncingControls = false;
        }
    }

    private void ShowStep(int step)
    {
        CurrentStep = Math.Clamp(step, 0, 2);

        StepWelcomePanel.Visibility = CurrentStep == 0 ? Visibility.Visible : Visibility.Collapsed;
        StepBehaviorPanel.Visibility = CurrentStep == 1 ? Visibility.Visible : Visibility.Collapsed;
        StepReadyPanel.Visibility = CurrentStep == 2 ? Visibility.Visible : Visibility.Collapsed;

        BackBtn.Visibility = CurrentStep > 0 ? Visibility.Visible : Visibility.Collapsed;
        SkipBtn.Visibility = CurrentStep < 2 ? Visibility.Visible : Visibility.Collapsed;
        NextBtn.Content = CurrentStep < 2 ? Strings.T("OnboardingNext") : Strings.T("OnboardingFinish");

        UpdateStepBadges();
        RefreshSelections();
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

        BehaviorHeadingText.Text = Strings.T("OnboardingBehaviorHeading");
        BehaviorSubtitleText.Text = Strings.T("OnboardingBehaviorSubtitle");
        RefreshRateSectionText.Text = Strings.T("OnboardingRefreshRateLabel").ToUpperInvariant();
        RefreshFastText.Text = Strings.T("RefreshFast");
        RefreshNormalText.Text = Strings.T("RefreshNormal");
        RefreshSlowText.Text = Strings.T("RefreshSlow");

        StartWithWinTitleText.Text = Strings.T("StartWithWindowsTitle");
        StartWithWinDescText.Text = Strings.T("OnboardingStartWithWindowsDesc");
        TrayOnCloseTitleText.Text = Strings.T("MinimizeToTrayOnCloseTitle");
        TrayOnCloseDescText.Text = Strings.T("OnboardingTrayOnCloseDesc");
        GroupProcessesTitleText.Text = Strings.T("GroupByAppTitle");
        GroupProcessesDescText.Text = Strings.T("OnboardingGroupProcessesDesc");
        AutomationProperties.SetName(StartWithWinToggle, Strings.T("StartWithWindowsTitle"));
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

        SkipBtn.Content = Strings.T("OnboardingSkip");
        BackBtn.Content = Strings.T("OnboardingBack");
        NextBtn.Content = CurrentStep < 2 ? Strings.T("OnboardingNext") : Strings.T("OnboardingFinish");

        RefreshSelections();
    }

    private void UpdateStepBadges()
    {
        var badges = new[] { (StepBadge0, StepBadgeText0), (StepBadge1, StepBadgeText1), (StepBadge2, StepBadgeText2) };
        for (var i = 0; i < badges.Length; i++)
        {
            var (badge, text) = badges[i];
            var active = i == CurrentStep;
            var done = i < CurrentStep;
            badge.SetResourceReference(Border.BackgroundProperty, active ? "AccentDeepBrush" : "HeaderBgBrush");
            text.SetResourceReference(TextBlock.ForegroundProperty, active ? "AccentDeepFgBrush" : (done ? "TextBrush" : "SubTextBrush"));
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

        foreach (var language in Languages.All)
        {
            var name = new TextBlock
            {
                Text = language.NativeName,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

            var tag = new TextBlock
            {
                Text = language.Code.ToUpperInvariant(),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            tag.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");

            var content = new Grid();
            content.Children.Add(name);
            content.Children.Add(tag);

            var card = new Button
            {
                Style = style,
                Content = content,
                Margin = new Thickness(0, 0, 0, 10)
            };
            AutomationProperties.SetName(card, language.NativeName);
            card.Click += (_, _) => SelectLanguageOption(language);

            _languageCards[language] = (card, tag);
            LanguageCardsHost.Children.Add(card);
        }
    }

    private void RefreshSelections()
    {
        foreach (var (language, (card, tag)) in _languageCards)
        {
            var selected = _settings.Language == language;
            SetCardSelected(card, selected);
            tag.SetResourceReference(TextBlock.ForegroundProperty, selected ? "AccentBrush" : "SubTextBrush");
        }

        ApplyThemeCard(ThemeDefaultBtn, ThemeDefaultPreview, ThemeDefaultNameText, "ThemeCyberManager", AppTheme.CyberManager);
        ApplyThemeCard(ThemeGrayBtn, ThemeGrayPreview, ThemeGrayNameText, "ThemeGray", AppTheme.Gray);
        ApplyThemeCard(ThemeLightBtn, ThemeLightPreview, ThemeLightNameText, "ThemeLight", AppTheme.Light);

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
        preview.Background = PalBrush(palette.Bg);
        preview.BorderBrush = selected
            ? (TryFindResource("AccentBrush") as Brush ?? PalBrush(palette.Accent))
            : PalBrush(palette.Border);
        preview.Child = BuildThemePreviewContent(palette);
    }

    private static Grid BuildThemePreviewContent(ThemeManager.Palette palette)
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
            Background = PalBrush(palette.Accent),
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
        PersistIfNeeded();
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

        var startWithWin = StartWithWinToggle.IsChecked == true;
        _settings.StartWithWindows = startWithWin;
        _settings.MinimizeToTrayOnClose = TrayOnCloseToggle.IsChecked == true;
        _settings.GroupProcesses = GroupProcessesToggle.IsChecked == true;

        if (_persist && sender == StartWithWinToggle &&
            !StartupManager.SetAutoStart(startWithWin, requestElevation: true))
        {
            _settings.StartWithWindows = StartupManager.IsAutoStartEnabled();
            _syncingControls = true;
            try
            {
                StartWithWinToggle.IsChecked = _settings.StartWithWindows;
            }
            finally
            {
                _syncingControls = false;
            }
        }

        PersistIfNeeded();
        _onLiveSettingsChanged?.Invoke();
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        ShowStep(CurrentStep - 1);
    }

    private void Next_Click(object sender, RoutedEventArgs e)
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
        CompletedNormally = true;
        if (!_isReplay && !_settings.OnboardingCompleted)
        {
            _settings.OnboardingCompleted = true;
            PersistIfNeeded();
        }
        Close();
    }

    private void PersistIfNeeded()
    {
        if (_persist)
        {
            _settings.Save();
        }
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
        }
    }

    private static T? FindVisualParent<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source != null)
        {
            if (source is T match) return match;
            source = VisualTreeHelper.GetParent(source);
        }
        return null;
    }
}
