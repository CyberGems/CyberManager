using System.Globalization;
using System.Text;

namespace CyberManager.Common.Settings;

/// <summary>
/// One logical setting in the Settings view. The id is the marker the view
/// uses to show or hide its real controls, so labels, descriptions, options
/// and section names are the only text the search ever reads.
/// </summary>
public sealed record SettingsSearchEntry(
    string Id,
    string SectionKey,
    IReadOnlyList<string> TextKeys,
    IReadOnlyList<string>? OptionKeys = null,
    IReadOnlyList<string>? Literals = null);

/// <summary>
/// Pure matching rules for the Settings search field. The view supplies the
/// active translations and any runtime option labels (language names, theme
/// captions, confirmation names); this type stays independent of WPF and of
/// the UI state.
/// </summary>
public static class SettingsSearch
{
    public static readonly IReadOnlyList<SettingsSearchEntry> Entries =
    [
        new("alerts", "ResourceAlerts", ["AlertCpu", "AlertRam", "AlertSpace"]),
        new("general.language", "GeneralSettings",
            ["Language", "LanguageDesc"]),
        new("general.theme", "GeneralSettings",
            ["Theme", "ThemeDesc", "ThemeInstantNote"]),
        new("general.tint", "GeneralSettings",
            ["AccentTintLabel", "AccentTintDesc"],
            OptionKeys: ["cyan", "blue", "violet", "pink", "rose", "red", "coral", "amber", "green", "silver"]),
        new("general.intensity", "GeneralSettings",
            ["AccentIntensityLabel", "AccentIntensityDesc", "AccentIntensitySoft", "AccentIntensityMax"]),
        new("general.welcomeGuide", "SettingsMore",
            ["SettingsWelcomeGuideTitle", "SettingsWelcomeGuideDesc", "SettingsWelcomeGuideBtn"]),

        new("process.showIdle", "ProcessViewSettings",
            ["ShowIdleProcessTitle", "ShowIdleProcessDesc"]),
        new("process.groupByApp", "ProcessViewSettings",
            ["GroupByAppTitle", "GroupByAppDesc"]),
        new("process.dimSuspended", "ProcessViewSettings",
            ["HighlightSuspendedTitle", "HighlightSuspendedDesc"]),
        new("process.highlightNew", "ProcessViewSettings",
            ["HighlightNewProcessesTitle", "HighlightNewProcessesDesc"]),
        new("process.hideSystem", "ProcessViewSettings",
            ["HideSystemProcessesTitle", "HideSystemProcessesDesc"]),

        new("performance.refreshInterval", "PerformanceSettings",
            ["RefreshIntervalTitle", "RefreshIntervalDesc"],
            OptionKeys: ["RefreshFast", "RefreshNormal", "RefreshSlow"]),

        new("system.startWithWindows", "SystemSettings",
            ["StartWithWindowsTitle", "StartWithWindowsDesc"]),
        new("system.minimizeToTray", "SystemSettings",
            ["MinimizeToTrayOnMinimizeTitle", "MinimizeToTrayOnMinimizeDesc"]),
        new("system.closeToTray", "SystemSettings",
            ["MinimizeToTrayOnCloseTitle", "MinimizeToTrayOnCloseDesc"]),
        new("system.alwaysOnTop", "SystemSettings",
            ["AlwaysOnTopTitle", "AlwaysOnTopDesc"]),
        new("system.updateNotifications", "SystemSettings",
            ["AutoUpdateTitle", "AutoUpdateDesc"]),
        new("system.suiteSuggestions", "SystemSettings",
            ["SuiteSuggestionsTitle", "SuiteSuggestionsDesc"]),

        new("hotkeys.global", "ShortcutsSheetTitle",
            ["GlobalHotkeyTitle", "GlobalHotkeyDesc", "GlobalHotkeyCaptureHint",
             "GlobalHotkeyClear", "GlobalHotkeyReset", "GlobalHotkeyUnavailable"]),
        new("hotkeys.widget", "ShortcutsSheetTitle",
            ["WidgetHotkeyTitle", "WidgetHotkeyDesc", "GlobalHotkeyCaptureHint",
             "GlobalHotkeyClear", "GlobalHotkeyReset", "GlobalHotkeyUnavailable"]),

        new("confirmations.list", "ConfirmationsTitle",
            ["ConfirmationsTitle", "ConfirmationsDescription", "ConfirmationsOnlyOmitted",
             "ReactivateConfirmation", "AskAllAgain", "ShowPromptList", "HidePromptList"]),

        new("reset.factory", "SettingsMore",
            ["FactoryDefaultsTitle", "RestoreFactorySettings"])
    ];

    /// <summary>
    /// Unicode decomposition, combining-mark removal, invariant lowercasing and
    /// whitespace collapsing. Search compares normalized text only, so accents
    /// and case never decide whether a setting is found.
    /// </summary>
    public static string Normalize(string? value)
    {
        var raw = value ?? string.Empty;
        string decomposed;
        try
        {
            decomposed = raw.Normalize(NormalizationForm.FormD);
        }
        catch (ArgumentException)
        {
            decomposed = raw;
        }

        var builder = new StringBuilder(decomposed.Length);
        var pendingSpace = false;

        foreach (var ch in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category is UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark
                or UnicodeCategory.EnclosingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(ch))
            {
                if (builder.Length > 0) pendingSpace = true;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(char.ToLowerInvariant(ch));
        }

        return builder.ToString();
    }

    /// <summary>Whitespace-separated tokens of a normalized query, without duplicates.</summary>
    public static IReadOnlyList<string> Tokenize(string? query)
    {
        var normalized = Normalize(query);
        if (normalized.Length == 0) return [];

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var tokens = new List<string>();
        foreach (var token in normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (seen.Add(token)) tokens.Add(token);
        }

        return tokens;
    }

    /// <summary>True when the query is empty or every token appears in at least one text.</summary>
    public static bool Matches(string? query, IEnumerable<string> texts)
    {
        var tokens = Tokenize(query);
        if (tokens.Count == 0) return true;

        var normalized = texts
            .Select(Normalize)
            .Where(text => text.Length > 0)
            .ToList();

        return Matches(tokens, normalized);
    }

    /// <summary>Token-level matcher used after normalization has already happened.</summary>
    public static bool Matches(IReadOnlyList<string> tokens, IReadOnlyList<string> normalizedTexts)
    {
        if (tokens.Count == 0) return true;

        foreach (var token in tokens)
        {
            if (!normalizedTexts.Any(text => text.Contains(token, StringComparison.Ordinal)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns the entries visible for the query, preserving the on-screen order.
    /// An empty or whitespace-only query returns every entry.
    /// </summary>
    public static IReadOnlyList<SettingsSearchEntry> Filter(
        string? query,
        Func<string, string> localize,
        Func<SettingsSearchEntry, IEnumerable<string>>? extraTexts = null)
    {
        var tokens = Tokenize(query);
        if (tokens.Count == 0) return Entries;

        var matches = new List<SettingsSearchEntry>();
        foreach (var entry in Entries)
        {
            var texts = new List<string> { localize(entry.SectionKey) };
            foreach (var key in entry.TextKeys) texts.Add(localize(key));
            if (entry.OptionKeys != null)
            {
                foreach (var key in entry.OptionKeys) texts.Add(localize(key));
            }
            if (entry.Literals != null) texts.AddRange(entry.Literals);
            if (extraTexts != null) texts.AddRange(extraTexts(entry));

            var normalized = texts
                .Where(text => !string.IsNullOrWhiteSpace(text))
                .Select(Normalize)
                .Where(text => text.Length > 0)
                .ToList();

            if (Matches(tokens, normalized))
            {
                matches.Add(entry);
            }
        }

        return matches;
    }
}
