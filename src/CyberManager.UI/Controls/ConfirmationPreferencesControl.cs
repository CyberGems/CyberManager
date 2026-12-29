using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;

namespace CyberManager.UI.Controls;

/// <summary>Shows the current prompt policy and only offers reactivation, never silent suppression.</summary>
public sealed class ConfirmationPreferencesControl : StackPanel
{
    public static readonly DependencyProperty OnlyOmittedProperty = DependencyProperty.Register(
        nameof(OnlyOmitted), typeof(bool), typeof(ConfirmationPreferencesControl),
        new PropertyMetadata(false, (sender, _) => ((ConfirmationPreferencesControl)sender).ApplyFilter()));
    private static readonly DependencyPropertyKey HasVisibleRowsPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(HasVisibleRows), typeof(bool), typeof(ConfirmationPreferencesControl), new PropertyMetadata(false));
    public static readonly DependencyProperty HasVisibleRowsProperty = HasVisibleRowsPropertyKey.DependencyProperty;
    private readonly List<(ConfirmationPreference Preference, Border Row)> _rows = [];
    private AppSettings? _settings;
    private IReadOnlyList<string> _searchTokens = [];
    private bool _showAllForSearch = true;

    public bool OnlyOmitted { get => (bool)GetValue(OnlyOmittedProperty); set => SetValue(OnlyOmittedProperty, value); }
    public bool HasVisibleRows => (bool)GetValue(HasVisibleRowsProperty);
    public event EventHandler? PreferencesChanged;

    public void AskAllAgain()
    {
        if (_settings is null) return;
        foreach (var preference in ConfirmationPreferences.All)
            preference.AskAgain(_settings);
        LoadPreferences(_settings);
        PreferencesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void LoadPreferences(AppSettings settings)
    {
        Children.Clear();
        _rows.Clear();
        _settings = settings;
        foreach (var preference in ConfirmationPreferences.All)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = new TextBlock { Text = preference.DisplayName, FontSize = 13, TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            var state = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            var button = new Button { Content = Strings.T("ReactivateConfirmation"), Padding = new Thickness(10, 5, 10, 5),
                MinHeight = 30, VerticalAlignment = VerticalAlignment.Center };
            button.SetResourceReference(StyleProperty, "SecondaryActionBtn");
            AutomationProperties.SetName(button, Strings.T("ReactivateConfirmationFor", preference.DisplayName));
            void RefreshState()
            {
                var suppressed = preference.IsSuppressed(settings);
                state.Text = Strings.T(suppressed ? "ConfirmationSkipped" : "ConfirmationAsks");
                state.SetResourceReference(TextBlock.ForegroundProperty, suppressed ? "SubTextBrush" : "SuccessBrush");
                button.IsEnabled = suppressed;
                button.Opacity = suppressed ? 1 : 0.45;
            }
            button.Click += (_, _) =>
            {
                preference.AskAgain(settings);
                RefreshState();
                ApplyFilter();
                PreferencesChanged?.Invoke(this, EventArgs.Empty);
            };
            RefreshState();
            Grid.SetColumn(state, 1); Grid.SetColumn(button, 2);
            row.Children.Add(name); row.Children.Add(state); row.Children.Add(button);
            var border = new Border { Child = row, Padding = new Thickness(12, 8, 12, 8),
                CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 6) };
            border.SetResourceReference(Border.BackgroundProperty, "CardSecondaryBrush");
            Children.Add(border);
            _rows.Add((preference, border));
        }
        ApplyFilter();
    }

    /// <summary>
    /// Applies the settings search to the preference rows without disturbing the
    /// "Only skipped" filter. When the query matches the section heading or its
    /// description, every row stays available; otherwise only matching rows remain.
    /// </summary>
    internal void ApplySearch(IReadOnlyList<string> tokens, bool showAllRows)
    {
        _searchTokens = tokens;
        _showAllForSearch = showAllRows;
        ApplyFilter();
    }

    private bool MatchesSearch(ConfirmationPreference preference)
    {
        if (_searchTokens.Count == 0 || _showAllForSearch) return true;

        var texts = new List<string>
        {
            SettingsSearch.Normalize(preference.DisplayName),
            SettingsSearch.Normalize(Strings.T("ReactivateConfirmation"))
        };
        return SettingsSearch.Matches(_searchTokens, texts);
    }

    private void ApplyFilter()
    {
        var visible = false;
        foreach (var (preference, row) in _rows)
        {
            var show = (!OnlyOmitted || (_settings is not null && preference.IsSuppressed(_settings)))
                && MatchesSearch(preference);
            row.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            visible |= show;
        }
        SetValue(HasVisibleRowsPropertyKey, visible);
    }
}
