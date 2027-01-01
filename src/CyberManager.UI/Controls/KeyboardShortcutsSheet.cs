using System.Globalization;
using System.Text;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;

namespace CyberManager.UI.Controls;

internal sealed record KeyboardShortcutEntry(
    string Id,
    string Label,
    IReadOnlyList<string> Chords,
    string? EmptyLabel = null);

internal sealed record KeyboardShortcutGroup(
    string Id,
    string Label,
    IReadOnlyList<KeyboardShortcutEntry> Entries);

/// <summary>
/// Single source for the in-app keyboard shortcuts sheet. Fixed combinations reference
/// <see cref="KeyboardShortcuts"/>; the global hotkeys come from the live settings, so the
/// sheet never advertises a chord the app no longer listens to.
/// </summary>
internal static class KeyboardShortcutsSheet
{
    internal static IReadOnlyList<KeyboardShortcutGroup> Build(AppSettings settings)
    {
        var globalEntries = new List<KeyboardShortcutEntry>
        {
            HotkeyEntry("toggle-window", Strings.T("ShortcutsShowHide"), settings.GlobalHotkey),
            HotkeyEntry("toggle-widget", Strings.T("ShortcutsShowHideWidget"), settings.WidgetHotkey)
        };
        if (settings.GlobalHotkey.Trim().Length == 0)
        {
            globalEntries[0] = new KeyboardShortcutEntry(
                globalEntries[0].Id, globalEntries[0].Label, Array.Empty<string>(), Strings.T("ShortcutsNoHotkey"));
        }
        if (settings.WidgetHotkey.Trim().Length == 0)
        {
            globalEntries[1] = new KeyboardShortcutEntry(
                globalEntries[1].Id, globalEntries[1].Label, Array.Empty<string>(), Strings.T("ShortcutsNoHotkey"));
        }

        return new[]
        {
            new KeyboardShortcutGroup("general", Strings.T("ShortcutsGroupGeneral"), new[]
            {
                Entry("about", Strings.T("About"), KeyboardShortcuts.About),
                Entry("search", Strings.T("ShortcutsFocusSearch"), KeyboardShortcuts.Search, KeyboardShortcuts.SearchAlternate, "?", "/"),
                Entry("more", Strings.T("MoreOptions"), KeyboardShortcuts.More),
                Entry("compact", Strings.T("CompactMode"), KeyboardShortcuts.ToggleCompact),
                Entry("pin", Strings.T("ShortcutsPinWindow"), KeyboardShortcuts.TogglePin),
                Entry("updates", Strings.T("CheckForUpdates"), KeyboardShortcuts.Update),
                Entry("close", Strings.T("ExitCyberManager"), KeyboardShortcuts.Close),
                Entry("minimize", Strings.T("ShortcutsWindowDown"), KeyboardShortcuts.Minimize),
                Entry("maximize", Strings.T("ShortcutsWindowUp"), KeyboardShortcuts.Maximize)
            }),
            new KeyboardShortcutGroup("navigation", Strings.T("ShortcutsGroupNavigation"), new[]
            {
                Entry("processes", Strings.T("NavProcessesTip"), KeyboardShortcuts.Processes),
                Entry("performance", Strings.T("NavPerformanceTip"), KeyboardShortcuts.Performance),
                Entry("settings", Strings.T("Settings"), KeyboardShortcuts.SettingsTooltip, KeyboardShortcuts.SettingsComma, KeyboardShortcuts.SettingsPeriod),
                Entry("disks", Strings.T("OpenDiskPerformance"), KeyboardShortcuts.Disks),
                Entry("startup", Strings.T("NavStartupTip"), KeyboardShortcuts.Startup),
                Entry("refresh", Strings.T("RefreshProcesses"), KeyboardShortcuts.Refresh),
                Entry("group", Strings.T("GroupByApp"), KeyboardShortcuts.GroupByApp),
                Entry("hide-system", Strings.T("HideSystemProcesses"), KeyboardShortcuts.HideSystemProcesses),
                Entry("new-task", Strings.T("RunNewTask"), KeyboardShortcuts.RunNewTask)
            }),
            new KeyboardShortcutGroup("global", Strings.T("ShortcutsGroupGlobal"), globalEntries.ToArray()),
            new KeyboardShortcutGroup("processes", Strings.T("ShortcutsGroupProcesses"), new[]
            {
                Entry("move", Strings.T("ShortcutsMoveSelection"), "↑", "↓"),
                Entry("extend", Strings.T("ShortcutsExtendSelection"), "Shift+↑", "Shift+↓"),
                Entry("toggle-group", Strings.T("ShortcutsToggleGroup"), "Enter", "Space"),
                Entry("expand-group", Strings.T("ShortcutsExpandGroup"), "→"),
                Entry("collapse-group", Strings.T("ShortcutsCollapseGroup"), "←"),
                Entry("type-search", Strings.T("ShortcutsTypeToSearch"), "A–Z", "0–9"),
                Entry("end-task", Strings.T("Kill"), "Delete"),
                Entry("end-tree", Strings.T("KillTree"), "Shift+Delete"),
                Entry("freeze", Strings.T("ShortcutsFreezeDetection"), KeyboardShortcuts.PauseDetection),
                Entry("restart", Strings.T("Restart"), KeyboardShortcuts.RestartProcess),
                Entry("copy-path", Strings.T("CopyPath"), KeyboardShortcuts.CopyPath),
                Entry("copy-info", Strings.T("CopyProcessInfo"), KeyboardShortcuts.CopyProcessInfo),
                Entry("context-menu", Strings.T("ShortcutsContextMenu"), "Shift+F10", "Apps"),
                Entry("header-navigate", Strings.T("ShortcutsHeaderNavigate"), "←", "→"),
                Entry("disk-header-menu", Strings.T("DiskHeaderMenuShortcut"), KeyboardShortcuts.DiskHeaderMenu)
            }),
            new KeyboardShortcutGroup("dialogs", Strings.T("ShortcutsGroupDialogs"), new[]
            {
                Entry("close-layer", Strings.T("ShortcutsCloseLayer"), "Esc"),
                Entry("focus", Strings.T("ShortcutsMoveFocus"), "Tab", "Shift+Tab"),
                Entry("confirm", Strings.T("ShortcutsDefaultAction"), "Enter"),
                Entry("menu-move", Strings.T("ShortcutsMenuNavigate"), "↑", "↓", "←", "→"),
                Entry("menu-activate", Strings.T("ShortcutsMenuActivate"), "Enter", "Space")
            })
        };
    }

    internal static IReadOnlyList<KeyboardShortcutGroup> Filter(
        IReadOnlyList<KeyboardShortcutGroup> groups,
        string? query)
    {
        var needle = Normalize(query);
        if (needle.Length == 0) return groups;

        var filtered = new List<KeyboardShortcutGroup>();
        foreach (var group in groups)
        {
            if (Normalize(group.Label).Contains(needle, StringComparison.Ordinal))
            {
                filtered.Add(group);
                continue;
            }

            var entries = group.Entries.Where(entry =>
                Normalize(entry.Label).Contains(needle, StringComparison.Ordinal)
                || Normalize(entry.EmptyLabel ?? string.Empty).Contains(needle, StringComparison.Ordinal)
                || entry.Chords.Any(chord => Normalize(chord).Contains(needle, StringComparison.Ordinal))).ToArray();
            if (entries.Length > 0)
            {
                filtered.Add(group with { Entries = entries });
            }
        }

        return filtered;
    }

    internal static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var rune in decomposed.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark) continue;
            builder.Append(rune.ToString().ToLowerInvariant());
        }
        return builder.ToString();
    }

    private static KeyboardShortcutEntry Entry(string id, string label, params string[] chords) =>
        new(id, label, chords);

    private static KeyboardShortcutEntry HotkeyEntry(string id, string label, string hotkey)
    {
        var trimmed = hotkey?.Trim() ?? string.Empty;
        return trimmed.Length == 0
            ? new KeyboardShortcutEntry(id, label, Array.Empty<string>(), Strings.T("ShortcutsNoHotkey"))
            : new KeyboardShortcutEntry(id, label, new[] { trimmed });
    }
}
