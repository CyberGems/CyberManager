using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using CyberManager.UI.Views;
using Xunit;

namespace CyberManager.Tests;

public class SettingsSearchTests
{
    [Fact]
    public void NormalizeFoldsCaseAccentsAndWhitespace()
    {
        Assert.Equal("configuracion auto", SettingsSearch.Normalize("  Configuración \t AUTO  "));
        Assert.Equal("aplicacion", SettingsSearch.Normalize("Aplicación"));
        Assert.Equal(string.Empty, SettingsSearch.Normalize("   \t\n "));
        Assert.Equal(string.Empty, SettingsSearch.Normalize(null));
    }

    [Fact]
    public void TokenizeSplitsCollapsesAndDeduplicates()
    {
        Assert.Equal(["theme", "auto"], SettingsSearch.Tokenize("  Theme   theme\tAUTO "));
        Assert.Empty(SettingsSearch.Tokenize("   "));
        Assert.Equal(["a", "b"], SettingsSearch.Tokenize("A b a"));
    }

    [Fact]
    public void MatchesRequiresEveryTokenAndIgnoresEmptyQueries()
    {
        Assert.True(SettingsSearch.Matches((string?)null, ["anything"]));
        Assert.True(SettingsSearch.Matches("   ", ["anything"]));
        Assert.True(SettingsSearch.Matches("notification closing", ["Send to notification area when closing", "other"]));
        Assert.False(SettingsSearch.Matches("notification zzz", ["Send to notification area when closing", "other"]));
        Assert.False(SettingsSearch.Matches("closing", ["Send to notification area when minimizing"]));
    }

    [Fact]
    public void FilterMatchesLabelsDescriptionsSectionsOptionsAndExtraTexts()
    {
        using var scope = Strings.UseLanguage(Languages.English);
        static string Localize(string key) => Strings.T(key);

        static string[] Ids(IEnumerable<SettingsSearchEntry> entries) => entries.Select(entry => entry.Id).ToArray();

        var idle = SettingsSearch.Filter("idle", Localize);
        Assert.Contains("process.showIdle", Ids(idle));

        var description = SettingsSearch.Filter("restarting", Localize);
        Assert.Contains("general.theme", Ids(description));

        var section = SettingsSearch.Filter("system integration", Localize);
        var expectedSystem = SettingsSearch.Entries
            .Where(entry => entry.SectionKey == "SystemSettings")
            .Select(entry => entry.Id)
            .ToArray();
        Assert.Equal(expectedSystem, Ids(section));

        var tint = SettingsSearch.Filter("violet", Localize);
        Assert.Contains("general.tint", Ids(tint));

        var intensity = SettingsSearch.Filter("accent intensity", Localize);
        Assert.Contains("general.intensity", Ids(intensity));

        var refreshOption = SettingsSearch.Filter("fast 500", Localize);
        Assert.Equal(["performance.refreshInterval"], Ids(refreshOption));

        var combined = SettingsSearch.Filter("notification area minimizing", Localize);
        Assert.Equal(["system.minimizeToTray"], Ids(combined));

        var extra = SettingsSearch.Filter(
            "deutsch",
            Localize,
            entry => entry.Id == "general.language" ? ["Deutsch (German)"] : []);
        Assert.Equal(["general.language"], Ids(extra));
    }

    [Fact]
    public void FilterFoldsAccentsInSpanishAndKeepsTokenOrderIndependent()
    {
        using var scope = Strings.UseLanguage(Languages.Spanish);
        static string Localize(string key) => Strings.T(key);

        var accented = SettingsSearch.Filter("aplicacion", Localize);
        Assert.Contains("process.groupByApp", accented.Select(entry => entry.Id));
        Assert.Contains("process.hideSystem", accented.Select(entry => entry.Id));

        var upper = SettingsSearch.Filter("IDIOMA", Localize).Select(entry => entry.Id).ToArray();
        Assert.Contains("general.language", upper);
        Assert.Contains("general.welcomeGuide", upper);
    }

    [Fact]
    public void FilterTreatsWhitespaceAsAllEntriesAndHandlesNoMatchAndDuplicateTokens()
    {
        using var scope = Strings.UseLanguage(Languages.English);
        static string Localize(string key) => Strings.T(key);

        var all = SettingsSearch.Filter("   \t ", Localize);
        Assert.Equal(22, SettingsSearch.Entries.Count);
        Assert.Equal(SettingsSearch.Entries.Count, all.Count);

        Assert.Empty(SettingsSearch.Filter("zzzz-no-setting", Localize));

        var once = SettingsSearch.Filter("group", Localize).Select(entry => entry.Id).ToArray();
        var duplicated = SettingsSearch.Filter("group group GROUP", Localize).Select(entry => entry.Id).ToArray();
        Assert.Equal(once, duplicated);
    }

    [Fact]
    public void RegistryIdsAreUniqueAndEveryKeyExistsInAllSixCatalogs()
    {
        var entries = SettingsSearch.Entries;
        Assert.Equal(entries.Count, entries.Select(entry => entry.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(entries, entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Id));
            Assert.False(string.IsNullOrWhiteSpace(entry.SectionKey));
            Assert.NotEmpty(entry.TextKeys);
        });

        foreach (var entry in entries)
        {
            var keys = new[] { entry.SectionKey }
                .Concat(entry.TextKeys)
                .Concat(entry.OptionKeys ?? []);
            foreach (var key in keys)
            {
                foreach (var language in Languages.All)
                {
                    Assert.False(string.IsNullOrWhiteSpace(Strings.Get(key, language)),
                        $"Missing catalog value for {key} in {language.Code}");
                }
            }
        }
    }

    [Fact]
    public void TintOptionsUseTheSingleAccentTintRegistry()
    {
        var tint = SettingsSearch.Entries.Single(entry => entry.Id == "general.tint");
        Assert.NotNull(tint.OptionKeys);
        Assert.Equal(
            AccentTints.All.Select(item => item.Id).OrderBy(id => id, StringComparer.Ordinal),
            tint.OptionKeys!.OrderBy(id => id, StringComparer.Ordinal));
    }

    [Fact]
    public void EveryRegistryEntryIsConsumedByApplySearchAndViceVersa()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", "Views", "SettingsView.xaml.cs"));
        var start = source.IndexOf("private void ApplySearch()", StringComparison.Ordinal);
        Assert.True(start >= 0, "SettingsView.xaml.cs must define ApplySearch().");
        var end = source.IndexOf("private void RefreshThemeCards()", start, StringComparison.Ordinal);
        Assert.True(end > start, "ApplySearch() must precede RefreshThemeCards().");

        var consumed = Regex.Matches(source[start..end], "\\b[MV]\\(\"([^\"]+)\"\\)")
            .Cast<Match>()
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);
        var registered = SettingsSearch.Entries.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);

        var missing = registered.Except(consumed).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var unknown = consumed.Except(registered).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        Assert.True(missing.Length == 0, $"Registry ids without an ApplySearch branch: {string.Join(", ", missing)}");
        Assert.True(unknown.Length == 0, $"ApplySearch ids missing from SettingsSearch.Entries: {string.Join(", ", unknown)}");
    }

    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
}

[Collection(WpfDesktopSequential.Name)]
public class SettingsSearchViewTests
{
    [Fact]
    public Task SearchTemporarilyExpandsBothShortcutsAndRestoresCollapsedSections() => OnSta(() =>
    {
        using var fixture = new ViewFixture();
        var view = fixture.View;
        var section = Find<Expander>(view, "HotkeysGroup");
        var search = Find<TextBox>(view, "SettingsSearchBox");
        section.IsExpanded = false;
        Assert.Contains(section.Name, App.Settings.CollapsedSettingsSections);

        search.Text = Strings.T("ShortcutsSheetTitle");
        Assert.True(section.IsExpanded);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "GlobalHotkeyCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "WidgetHotkeyCard").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Expander>(view, "AlertsGroup").Visibility);

        search.Clear();
        Assert.False(section.IsExpanded);
        Assert.Equal(Visibility.Visible, Find<Expander>(view, "AlertsGroup").Visibility);
        section.IsExpanded = true;
        Assert.DoesNotContain(section.Name, App.Settings.CollapsedSettingsSections);
    });

    [Fact]
    public Task SearchFiltersRealControlsCountsResultsAndClearRestoresTheView() => OnSta(() =>
    {
        using var fixture = new ViewFixture();
        var view = fixture.View;
        var search = Find<TextBox>(view, "SettingsSearchBox");
        var placeholder = Find<TextBlock>(view, "SettingsSearchPlaceholderLbl");
        var clear = Find<Button>(view, "SettingsSearchClearBtn");
        var status = Find<TextBlock>(view, "SettingsSearchStatusLbl");
        var empty = Find<Border>(view, "SettingsSearchEmptyPanel");

        WpfTestFocus.Activate(fixture.Window);
        view.FocusSearch();
        WpfTestFocus.WaitUntil(() => search.IsKeyboardFocusWithin, "settings search focus");
        Drain();

        Assert.True(search.IsKeyboardFocusWithin);
        Assert.Equal(Visibility.Visible, placeholder.Visibility);
        Assert.Equal(Visibility.Collapsed, clear.Visibility);
        Assert.Equal(Visibility.Collapsed, status.Visibility);
        Assert.Equal(Visibility.Collapsed, empty.Visibility);
        Assert.Equal(Strings.T("SettingsSearchLabel"), AutomationProperties.GetName(search));

        // The search input uses the shared, app-styled context menu.
        var menu = Assert.IsType<ContextMenu>(search.ContextMenu);
        var menuItems = menu.Items.OfType<MenuItem>().ToArray();
        Assert.Equal(7, menuItems.Length);
        Assert.Contains(menuItems, item => item.InputGestureText == "Ctrl+Z");
        Assert.Contains(menuItems, item => item.InputGestureText == "Ctrl+A");

        search.Text = "notification area";
        Drain();

        Assert.Equal("2 settings match", status.Text);
        Assert.Equal(Visibility.Visible, status.Visibility);
        Assert.Equal(Visibility.Collapsed, placeholder.Visibility);
        Assert.Equal(Visibility.Visible, clear.Visibility);
        Assert.Equal(Visibility.Collapsed, empty.Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "GeneralCard").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "ProcessViewCard").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "PerformanceCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "SystemCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "MinimizeTrayRow").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "CloseTrayRow").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Grid>(view, "StartWithWinRow").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Grid>(view, "AlwaysOnTopRow").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "SysSep1").Visibility);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "SysSep2").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "SysSep3").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "GlobalHotkeyCard").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "WidgetHotkeyCard").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Grid>(view, "ConfirmationsHeader").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "ConfirmationsCard").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Grid>(view, "ResetDefaultsRow").Visibility);
        Assert.Equal(Visibility.Visible, Find<Button>(view, "FooterAboutButton").Visibility);
        Assert.True(Find<CheckBox>(view, "MinimizeToTrayOnMinimizeSwitch").IsEnabled);
        Assert.True(Find<CheckBox>(view, "MinimizeToTrayOnCloseSwitch").IsEnabled);
        Assert.False(search.IsReadOnly);

        search.Text = "notification closing";
        Drain();
        Assert.Equal("1 setting matches", status.Text);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "CloseTrayRow").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Grid>(view, "MinimizeTrayRow").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "SysSep2").Visibility);

        search.Text = "group app";
        Drain();
        Assert.Equal("1 setting matches", status.Text);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "ProcessViewCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "GroupByAppRow").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Grid>(view, "ShowIdleRow").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Grid>(view, "HideSystemRow").Visibility);
        Assert.True(Find<CheckBox>(view, "GroupByAppSwitch").IsEnabled);

        search.Text = "zzzz-no-setting";
        Drain();
        Assert.Equal("0 settings match", status.Text);
        Assert.Equal(Visibility.Visible, empty.Visibility);
        Assert.Equal(Visibility.Visible, Find<TextBlock>(view, "SettingsSearchEmptyLbl").Visibility);
        Assert.Equal(Strings.T("SettingsSearchEmpty"), Find<TextBlock>(view, "SettingsSearchEmptyLbl").Text);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "SystemCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Button>(view, "FooterAboutButton").Visibility);
        Assert.True(search.IsEnabled);

        clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Drain();

        Assert.Equal(string.Empty, search.Text);
        Assert.Equal(Visibility.Collapsed, status.Visibility);
        Assert.Equal(Visibility.Collapsed, clear.Visibility);
        Assert.Equal(Visibility.Visible, placeholder.Visibility);
        Assert.Equal(Visibility.Collapsed, empty.Visibility);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "GeneralCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "ProcessViewCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "PerformanceCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "SystemCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "GlobalHotkeyCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "WidgetHotkeyCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "ConfirmationsHeader").Visibility);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "ConfirmationsCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "ResetDefaultsRow").Visibility);
        Assert.Equal(Visibility.Visible, Find<Button>(view, "FooterAboutButton").Visibility);
        Assert.True(search.IsKeyboardFocusWithin);
    });

    [Fact]
    public Task MoreGroupsBothActionsAndBulkRestorePreservesUnknownChoices() => OnSta(() =>
    {
        using var fixture = new ViewFixture();
        var view = fixture.View;
        var search = Find<TextBox>(view, "SettingsSearchBox");
        search.Text = Strings.T("SettingsMore");
        Assert.Equal(Visibility.Visible, Find<Expander>(view, "MoreGroup").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "WelcomeGuideRow").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "ResetDefaultsRow").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "GeneralCard").Visibility);

        search.Clear();
        var settings = App.Settings;
        settings.SetConfirmationSuppressed("startup.disable", true);
        settings.SetConfirmationSuppressed("process.kill", true);
        settings.SetConfirmationSuppressed("future.action", true);
        view.RefreshLocalization();
        var details = Find<StackPanel>(view, "ConfirmationDetails");
        var restore = Find<Button>(view, "AskAllBtn");
        Assert.Equal(Visibility.Collapsed, details.Visibility);
        Assert.True(restore.IsEnabled);
        restore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.All(ConfirmationPreferences.All, prompt => Assert.False(prompt.IsSuppressed(settings)));
        Assert.True(settings.IsConfirmationSuppressed("future.action"));
        Assert.False(restore.IsEnabled);
    });

    [Fact]
    public Task SearchFiltersDynamicConfirmationsWhilePreservingOnlyOmitted() => OnSta(() =>
    {
        using var fixture = new ViewFixture();
        var view = fixture.View;
        var search = Find<TextBox>(view, "SettingsSearchBox");
        var control = Assert.IsType<ConfirmationPreferencesControl>(view.FindName("ConfirmationPreferences"));
        Border[] Rows() => control.Children.OfType<Border>().ToArray();
        int VisibleRows() => Rows().Count(row => row.Visibility == Visibility.Visible);

        search.Text = "close window";
        Drain();
        Assert.Equal(Visibility.Visible, Find<Border>(view, "ConfirmationsCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "ConfirmationsHeader").Visibility);
        Assert.Equal(1, VisibleRows());
        Assert.True(control.HasVisibleRows);

        search.Text = "processes";
        Drain();
        Assert.Equal(6, VisibleRows());
        Assert.Equal(Visibility.Visible, Find<Border>(view, "ConfirmationsCard").Visibility);

        search.Text = "confirmations";
        Drain();
        Assert.Equal(ConfirmationPreferences.All.Count, VisibleRows());
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "GeneralCard").Visibility);

        control.OnlyOmitted = true;
        Drain();
        Assert.Equal(0, VisibleRows());
        Assert.False(control.HasVisibleRows);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "ConfirmationsCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<TextBlock>(view, "ConfirmationsNoOmittedText").Visibility);

        control.OnlyOmitted = false;
        Drain();
        Assert.Equal(ConfirmationPreferences.All.Count, VisibleRows());
        Assert.True(control.HasVisibleRows);
    });

    [Fact]
    public Task EscapeClearsThenLeavesAndShortcutRecorderOwnsTheKeyboard() => OnSta(() =>
    {
        using var fixture = new ViewFixture();
        var view = fixture.View;
        var search = Find<TextBox>(view, "SettingsSearchBox");
        var hotkey = Find<TextBox>(view, "HotkeyBox");
        var closed = 0;
        view.CloseRequested += () => closed++;

        search.Text = "notification closing";
        Drain();
        Assert.Equal("1 setting matches", Find<TextBlock>(view, "SettingsSearchStatusLbl").Text);

        WpfTestFocus.Activate(fixture.Window);
        view.FocusSearch();
        WpfTestFocus.WaitUntil(
            () => search.IsKeyboardFocusWithin && search.SelectionLength == search.Text.Length,
            "search focus and selection after opening Settings");
        Drain();
        Assert.True(search.IsKeyboardFocusWithin);
        Assert.Equal(search.Text.Length, search.SelectionLength);

        var clearArgs = EscapeOn(search);
        Assert.True(clearArgs.Handled);
        Assert.Equal(string.Empty, search.Text);
        Assert.Equal(0, closed);
        WpfTestFocus.WaitUntil(() => search.IsKeyboardFocusWithin, "search focus after Escape cleared the query");
        Assert.True(search.IsKeyboardFocusWithin);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "GeneralCard").Visibility);

        var closeArgs = EscapeOn(search);
        Assert.True(closeArgs.Handled);
        Assert.Equal(1, closed);

        // While a shortcut recorder owns the keyboard, Esc and Ctrl+F are not settings actions.
        search.Text = "global hotkey";
        Drain();
        Assert.Equal(Visibility.Visible, Find<Border>(view, "GlobalHotkeyCard").Visibility);
        hotkey.Focus();
        WpfTestFocus.WaitUntil(() => hotkey.IsKeyboardFocusWithin, "shortcut recorder focus");
        Assert.True(view.IsCapturingHotkey);
        Assert.True(hotkey.IsKeyboardFocusWithin);
        Assert.False(view.TryHandleEscapeKey());
        Assert.Equal("global hotkey", search.Text);
        Assert.False(view.FocusSearch());
        Assert.Equal("global hotkey", search.Text);

        Keyboard.ClearFocus();
        Drain();
        Assert.False(view.IsCapturingHotkey);
        Assert.True(view.FocusSearch());
        WpfTestFocus.WaitUntil(
            () => search.IsKeyboardFocusWithin && search.SelectionLength == search.Text.Length,
            "search focus and selection after closing the shortcut recorder");
        Assert.Equal(search.Text.Length, search.SelectionLength);
    });

    [Fact]
    public Task LanguageSwitchUpdatesCopyCountAndMatchesWithoutClearingQuery() => OnSta(() =>
    {
        using var fixture = new ViewFixture();
        var view = fixture.View;
        var search = Find<TextBox>(view, "SettingsSearchBox");
        var status = Find<TextBlock>(view, "SettingsSearchStatusLbl");
        var placeholder = Find<TextBlock>(view, "SettingsSearchPlaceholderLbl");
        var empty = Find<Border>(view, "SettingsSearchEmptyPanel");

        search.Text = "language";
        Drain();
        Assert.Equal("2 settings match", status.Text);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "GeneralCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "LangRow").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "WelcomeGuideRow").Visibility);

        fixture.SetLanguage(Languages.Spanish);
        App.Settings.Language = Languages.Spanish;
        view.RefreshLocalization();
        Drain();

        Assert.Equal("language", search.Text);
        Assert.Equal("Buscar ajustes…", placeholder.Text);
        Assert.Equal("Buscar ajustes", AutomationProperties.GetName(search));
        Assert.Equal("0 ajustes coinciden", status.Text);
        Assert.Equal(Visibility.Visible, empty.Visibility);
        Assert.Equal("Ningún ajuste coincide con tu búsqueda.", Find<TextBlock>(view, "SettingsSearchEmptyLbl").Text);

        search.Text = "idioma";
        Drain();
        Assert.Equal("2 ajustes coinciden", status.Text);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "GeneralCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "LangRow").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "WelcomeGuideRow").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<StackPanel>(view, "ThemeSection").Visibility);

        search.Text = "claro";
        Drain();
        Assert.Equal("1 ajuste coincide", status.Text);
        Assert.Equal(Visibility.Visible, Find<StackPanel>(view, "ThemeSection").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<StackPanel>(view, "TintSection").Visibility);

        search.Text = "rapido";
        Drain();
        Assert.Equal("1 ajuste coincide", status.Text);
        Assert.Equal(Visibility.Visible, Find<Border>(view, "PerformanceCard").Visibility);
        Assert.Equal(Visibility.Visible, Find<Grid>(view, "RefreshRow").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "ProcessViewCard").Visibility);

        search.Text = "zzz";
        Drain();
        Assert.Equal("Ningún ajuste coincide con tu búsqueda.", Find<TextBlock>(view, "SettingsSearchEmptyLbl").Text);
    });

    [Fact]
    public Task SearchInputTextCaretAndPlaceholderShareTheFieldCenterline() => OnSta(() =>
    {
        using var fixture = new ViewFixture();
        var view = fixture.View;
        var search = Find<TextBox>(view, "SettingsSearchBox");
        var placeholder = Find<TextBlock>(view, "SettingsSearchPlaceholderLbl");
        var field = Find<SearchField>(view, "SettingsSearchField");

        WpfTestFocus.Activate(fixture.Window);
        view.FocusSearch();
        WpfTestFocus.WaitUntil(() => search.IsKeyboardFocusWithin, "settings search focus");
        Settle(fixture.Window);

        var placeholderCenter = CenterIn(placeholder, field);
        var fieldCenter = field.ActualHeight / 2;
        Assert.True(Math.Abs(placeholderCenter - fieldCenter) <= 1.5,
            $"placeholder center {placeholderCenter:F2} vs field center {fieldCenter:F2} " +
            $"(field height {field.ActualHeight:F2}, placeholder height {placeholder.ActualHeight:F2})");

        search.Text = "language";
        Settle(fixture.Window);
        var line = search.GetRectFromCharacterIndex(search.Text.Length, trailingEdge: true);
        var lineInField = search.TransformToAncestor(field).TransformBounds(line);
        var lineCenter = (lineInField.Top + lineInField.Bottom) / 2;
        Assert.InRange(Math.Abs(lineCenter - field.ActualHeight / 2), 0, 1.5);
        Assert.InRange(Math.Abs(lineCenter - placeholderCenter), 0, 1.5);
    });

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task SearchFieldUsesThemeTokensInEveryTheme(AppTheme theme) => OnSta(() =>
    {
        using var fixture = new ViewFixture(theme);
        var view = fixture.View;
        var field = Find<SearchField>(view, "SettingsSearchField");
        var placeholder = Find<TextBlock>(view, "SettingsSearchPlaceholderLbl");
        var input = Find<TextBox>(view, "SettingsSearchBox");

        // The shared SearchField template lives in App.xaml, which these view tests do not
        // load; SearchFieldTests checks its accent layers per theme. Here the hosted field
        // must still inherit the app palette for its text, placeholder and caret.
        Assert.Equal(((SolidColorBrush)view.Resources["SubTextBrush"]).Color, ((SolidColorBrush)placeholder.Foreground).Color);
        Assert.Equal(((SolidColorBrush)view.Resources["TextBrush"]).Color, ((SolidColorBrush)input.Foreground).Color);
        Assert.Equal(((SolidColorBrush)view.Resources["AccentBrush"]).Color, ((SolidColorBrush)input.CaretBrush).Color);

        WpfTestFocus.Activate(fixture.Window);
        view.FocusSearch();
        WpfTestFocus.WaitUntil(() => input.IsKeyboardFocusWithin, "settings search focus");
        Drain();
        Assert.True(input.IsKeyboardFocusWithin);
        Assert.True(field.IsKeyboardFocusWithin);

        input.Text = "language";
        Drain();
        Assert.Equal(Visibility.Visible, Find<Border>(view, "GeneralCard").Visibility);
        Assert.Equal(Visibility.Collapsed, Find<Border>(view, "ProcessViewCard").Visibility);
    });

    private static KeyEventArgs EscapeOn(UIElement target)
    {
        var args = new KeyEventArgs(
            Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(target),
            Environment.TickCount,
            Key.Escape)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent
        };
        target.RaiseEvent(args);
        Drain();
        return args;
    }

    private static T Find<T>(FrameworkElement root, string name) where T : FrameworkElement =>
        Assert.IsType<T>(root.FindName(name));

    private static void Drain() => WpfTestFocus.Drain();

    /// <summary>
    /// Pumps pending dispatcher work and forces a full window layout pass. A single
    /// <c>view.UpdateLayout()</c> right after focus can observe a mid-pass arrange under load,
    /// where the placeholder transform and the field height come from different passes.
    /// </summary>
    private static void Settle(Window window)
    {
        Drain();
        window.UpdateLayout();
        Drain();
        window.UpdateLayout();
    }

    private static double CenterIn(FrameworkElement child, FrameworkElement ancestor)
    {
        var rect = child.TransformToAncestor(ancestor)
            .TransformBounds(new Rect(0, 0, child.ActualWidth, child.ActualHeight));
        return (rect.Top + rect.Bottom) / 2;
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
        private IDisposable? _languageScope;

        public SettingsView View { get; }
        public Window Window { get; }

        public ViewFixture(AppTheme theme = AppTheme.CyberManager)
        {
            _settingsProperty = typeof(App).GetProperty(nameof(App.Settings), BindingFlags.Static | BindingFlags.Public)!;
            _originalSettings = _settingsProperty.GetValue(null);

            _languageScope = Strings.UseLanguage(Languages.English);
            var settings = new AppSettings
            {
                Language = Languages.English,
                Theme = theme,
                AccentTint = AccentTints.DefaultId
            };
            _settingsProperty.SetValue(null, settings);

            TextFieldContextMenu.InstallGlobalHandler();
            View = new SettingsView();
            ThemeManager.FillResources(View.Resources, theme, AccentTints.DefaultId);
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
            Drain();
            WpfTestFocus.Activate(Window);
            View.Activate();
            Window.UpdateLayout();
            Drain();
        }

        public void SetLanguage(Lang language)
        {
            _languageScope?.Dispose();
            _languageScope = Strings.UseLanguage(language);
        }

        public void Dispose()
        {
            try { Window.Close(); }
            finally
            {
                _settingsProperty.SetValue(null, _originalSettings);
                _languageScope?.Dispose();
                _languageScope = null;
            }
        }
    }
}
