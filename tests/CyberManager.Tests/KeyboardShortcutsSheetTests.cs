using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

public class KeyboardShortcutsSheetTests
{
    private static readonly string[] ExpectedGroupIds = { "general", "navigation", "global", "processes", "dialogs" };

    [Fact]
    public void Build_IncludesAllGroupsWithLocalizedLabels()
    {
        using var scope = Strings.UseLanguage(Lang.English);
        var groups = KeyboardShortcutsSheet.Build(new AppSettings());

        Assert.Equal(ExpectedGroupIds, groups.Select(group => group.Id));
        Assert.All(groups, group =>
        {
            Assert.False(string.IsNullOrWhiteSpace(group.Label));
            Assert.NotEmpty(group.Entries);
            Assert.All(group.Entries, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Label)));
        });
    }

    [Fact]
    public void Build_UsesKeyboardShortcutConstantsForFixedChords()
    {
        using var scope = Strings.UseLanguage(Lang.English);
        var groups = KeyboardShortcutsSheet.Build(new AppSettings());
        var byId = groups.SelectMany(group => group.Entries).ToDictionary(entry => entry.Id);

        Assert.Contains(KeyboardShortcuts.About, byId["about"].Chords);
        Assert.Contains(KeyboardShortcuts.More, byId["more"].Chords);
        Assert.Contains(KeyboardShortcuts.Processes, byId["processes"].Chords);
        Assert.Contains(KeyboardShortcuts.RestartProcess, byId["restart"].Chords);
        Assert.Contains(KeyboardShortcuts.CopyProcessInfo, byId["copy-info"].Chords);
        Assert.Contains(KeyboardShortcuts.GroupByApp, byId["group"].Chords);
        Assert.Contains(KeyboardShortcuts.HideSystemProcesses, byId["hide-system"].Chords);
        Assert.Contains("Shift+F10", byId["context-menu"].Chords);
        var headerNavigation = byId["header-navigate"].Chords;
        Assert.Equal(2, headerNavigation.Count);
        Assert.Equal("←", headerNavigation[0]);
        Assert.Equal("→", headerNavigation[1]);
        Assert.Contains(KeyboardShortcuts.DiskHeaderMenu, byId["disk-header-menu"].Chords);
        Assert.Contains("Delete", byId["end-task"].Chords);
    }

    [Fact]
    public void Build_ResolvesGlobalHotkeysFromSettings()
    {
        using var scope = Strings.UseLanguage(Lang.English);
        var settings = new AppSettings { GlobalHotkey = "Ctrl+Alt+M", WidgetHotkey = "Ctrl+Alt+W" };
        var entries = KeyboardShortcutsSheet.Build(settings)
            .Single(group => group.Id == "global").Entries;

        Assert.Contains("Ctrl+Alt+M", entries[0].Chords);
        Assert.Contains("Ctrl+Alt+W", entries[1].Chords);

        settings.GlobalHotkey = "";
        settings.WidgetHotkey = "  ";
        var cleared = KeyboardShortcutsSheet.Build(settings)
            .Single(group => group.Id == "global").Entries;
        Assert.Empty(cleared[0].Chords);
        Assert.Equal(Strings.T("ShortcutsNoHotkey"), cleared[0].EmptyLabel);
        Assert.Empty(cleared[1].Chords);
        Assert.Equal(Strings.T("ShortcutsNoHotkey"), cleared[1].EmptyLabel);
    }

    [Fact]
    public void Filter_MatchesAccentsLabelsAndChords()
    {
        using var scope = Strings.UseLanguage(Lang.Spanish);
        var groups = KeyboardShortcutsSheet.Build(new AppSettings());

        var accentless = KeyboardShortcutsSheet.Filter(groups, "busqueda");
        Assert.Contains(accentless, group => group.Entries.Any(entry => entry.Id == "search"));

        var byGroup = KeyboardShortcutsSheet.Filter(groups, "navegacion");
        Assert.Single(byGroup);
        Assert.Equal("navigation", byGroup[0].Id);

        var byChord = KeyboardShortcutsSheet.Filter(groups, "ctrl+1");
        Assert.Contains(byChord.SelectMany(group => group.Entries), entry => entry.Id == "processes");
    }

    [Fact]
    public void Filter_ReturnsEmptyForUnknownQuery()
    {
        using var scope = Strings.UseLanguage(Lang.English);
        var groups = KeyboardShortcutsSheet.Build(new AppSettings());
        Assert.Empty(KeyboardShortcutsSheet.Filter(groups, "not-a-real-shortcut"));
    }
}
