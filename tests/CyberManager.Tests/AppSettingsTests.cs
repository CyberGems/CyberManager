using CyberManager.Common.Settings;
using Xunit;

namespace CyberManager.Tests;

public class AppSettingsTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PinModesStayIndependent(bool full, bool compact)
    {
        var settings = new AppSettings { AlwaysOnTop = full, CompactAlwaysOnTop = compact, WidgetAlwaysOnTop = true };
        Assert.Equal(full, settings.ResolveAlwaysOnTop(false));
        Assert.Equal(compact, settings.ResolveAlwaysOnTop(true));
        settings.ToggleAlwaysOnTop(true);
        Assert.Equal(full, settings.AlwaysOnTop);
        Assert.Equal(!compact, settings.CompactAlwaysOnTop);
        settings.ToggleAlwaysOnTop(false);
        Assert.Equal(!full, settings.AlwaysOnTop);
        Assert.Equal(!compact, settings.CompactAlwaysOnTop);
        Assert.True(settings.WidgetAlwaysOnTop);
    }

    [Fact]
    public void AppSettings_DefaultShowIdleProcess_IsFalse()
    {
        var settings = new AppSettings();
        Assert.False(settings.ShowIdleProcess);
    }

    [Fact]
    public void AppSettings_DefaultGroupProcesses_IsTrue()
    {
        var settings = new AppSettings();
        Assert.True(settings.GroupProcesses);
    }

    [Fact]
    public void AppSettings_DefaultHideSystemProcesses_IsFalse()
    {
        var settings = new AppSettings();
        Assert.False(settings.HideSystemProcesses);
    }

    [Fact]
    public void AppSettings_DefaultHighlightNewProcesses_IsTrue()
    {
        var settings = new AppSettings();
        Assert.True(settings.HighlightNewProcesses);
    }

    [Fact]
    public void AppSettings_DefaultSorting_IsDescendingCpu()
    {
        var settings = new AppSettings();
        Assert.Equal(AppSettings.DefaultSortColumn, settings.SortColumn);
        Assert.False(settings.SortAscending);
    }

    [Fact]
    public void AppSettings_DefaultAutoCheckForUpdates_IsTrue()
    {
        var settings = new AppSettings();
        Assert.True(settings.AutoCheckForUpdates);
    }

    [Fact]
    public void AppSettings_DefaultSuiteRecommendations_AreEnabled()
    {
        var settings = new AppSettings();
        Assert.True(settings.ShowSuiteRecommendations);
    }

    [Fact]
    public void AppSettings_DefaultStartWithWindows_IsFalse()
    {
        var settings = new AppSettings();
        Assert.False(settings.StartWithWindows);
    }

    [Fact]
    public void AppSettings_DefaultGlobalHotkey_IsAltShiftM()
    {
        var settings = new AppSettings();
        Assert.Equal("Alt+Shift+M", settings.GlobalHotkey);
    }

    [Fact]
    public void AppSettings_DefaultTrayBehaviors_AreExplicit()
    {
        var settings = new AppSettings();
        Assert.False(settings.MinimizeToTrayOnMinimize);
        Assert.True(settings.MinimizeToTrayOnClose);
    }

    [Fact]
    public void AppSettings_DefaultCompactMode_IsFalse()
    {
        var settings = new AppSettings();
        Assert.False(settings.CompactMode);
        Assert.Equal(560, settings.CompactWindowWidth);
        Assert.Equal(360, settings.CompactWindowHeight);
    }

    [Fact]
    public void AppSettings_ConfirmationSuppression_IsScopedPerAction()
    {
        var settings = new AppSettings();

        Assert.False(settings.IsConfirmationSuppressed("process.kill"));

        settings.SetConfirmationSuppressed("process.kill", suppressed: true);

        Assert.True(settings.IsConfirmationSuppressed("process.kill"));
        Assert.False(settings.IsConfirmationSuppressed("process.suspend"));

        settings.SetConfirmationSuppressed("process.kill", suppressed: false);

        Assert.False(settings.IsConfirmationSuppressed("process.kill"));
    }

    [Fact]
    public void AppSettings_SearchHistory_DeduplicatesAndKeepsTenMostRecent()
    {
        var settings = new AppSettings();

        for (var index = 0; index < 12; index++)
        {
            settings.RecordSearch($" process-{index} ");
        }
        settings.RecordSearch("PROCESS-5");

        Assert.Equal(10, settings.RecentSearches.Count);
        Assert.Equal("PROCESS-5", settings.RecentSearches[0]);
        Assert.DoesNotContain("process-0", settings.RecentSearches);
        Assert.Equal(10, settings.RecentSearches.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void AppSettings_SearchHistory_IgnoresBlankQueries()
    {
        var settings = new AppSettings();

        settings.RecordSearch("  ");

        Assert.Empty(settings.RecentSearches);
    }

    [Fact]
    public void AppSettings_ResetToDefaults_RestoresAllUserPreferences()
    {
        var settings = new AppSettings
        {
            Language = CyberManager.Common.I18n.Lang.English,
            Theme = AppTheme.Light,
            AlwaysOnTop = true,
            CompactAlwaysOnTop = true,
            GroupProcesses = false,
            HideSystemProcesses = true,
            HeavyProcessesOnly = true,
            SortColumn = "Name",
            SortAscending = true,
            SearchText = "chrome",
            MinimizeToTrayOnMinimize = true,
            MinimizeToTrayOnClose = false,
            StartWithWindows = true,
            StartMinimized = true,
            AutoCheckForUpdates = false,
            ShowSuiteRecommendations = false,
            GlobalHotkey = "Ctrl+Shift+P",
            WidgetHotkey = "Ctrl+Shift+W",
            WidgetVisible = true,
            WidgetAlwaysOnTop = false,
            WidgetCompactMode = true,
            WidgetShowCpu = false,
            WidgetShowRam = false,
            WidgetShowDisk = false,
            WidgetShowGpu = true,
            WidgetBoundsSaved = true,
            WidgetLeft = 400,
            WidgetTop = 300,
            CompactMode = true,
            MainWindowBoundsSaved = true,
            CompactWindowBoundsSaved = true
        };
        settings.RecordSearch("chrome");
        settings.SetConfirmationSuppressed("process.kill", suppressed: true);

        settings.ResetToDefaults();

        Assert.Equal(new AppSettings().Language, settings.Language);
        Assert.Equal(AppTheme.CyberManager, settings.Theme);
        Assert.False(settings.AlwaysOnTop);
        Assert.False(settings.CompactAlwaysOnTop);
        Assert.True(settings.GroupProcesses);
        Assert.False(settings.HideSystemProcesses);
        Assert.False(settings.HeavyProcessesOnly);
        Assert.Equal(AppSettings.DefaultSortColumn, settings.SortColumn);
        Assert.False(settings.SortAscending);
        Assert.Empty(settings.SearchText);
        Assert.Empty(settings.RecentSearches);
        Assert.Empty(settings.SuppressedConfirmations);
        Assert.False(settings.MinimizeToTrayOnMinimize);
        Assert.True(settings.MinimizeToTrayOnClose);
        Assert.False(settings.StartWithWindows);
        Assert.False(settings.StartMinimized);
        Assert.True(settings.AutoCheckForUpdates);
        Assert.True(settings.ShowSuiteRecommendations);
        Assert.Equal("Alt+Shift+M", settings.GlobalHotkey);
        Assert.Equal("Alt+Shift+F1", settings.WidgetHotkey);
        Assert.False(settings.WidgetVisible);
        Assert.True(settings.WidgetAlwaysOnTop);
        Assert.False(settings.WidgetCompactMode);
        Assert.True(settings.WidgetShowCpu);
        Assert.True(settings.WidgetShowRam);
        Assert.True(settings.WidgetShowDisk);
        Assert.False(settings.WidgetShowGpu);
        Assert.False(settings.WidgetBoundsSaved);
        Assert.Equal(0, settings.WidgetLeft);
        Assert.Equal(0, settings.WidgetTop);
        Assert.False(settings.CompactMode);
        Assert.False(settings.MainWindowBoundsSaved);
        Assert.False(settings.CompactWindowBoundsSaved);
    }

    [Fact]
    public void AppSettings_LegacyWidgetHotkey_MigratesToTheNewDefault()
    {
        var settings = new AppSettings { WidgetHotkey = "Alt+Shift+W" };

        Assert.True(AppSettings.ApplyWidgetHotkeyMigration(settings));
        Assert.Equal("Alt+Shift+F1", settings.WidgetHotkey);
        Assert.False(AppSettings.ApplyWidgetHotkeyMigration(settings));
    }

    [Fact]
    public void AppSettings_CustomWidgetHotkey_IsNotMigrated()
    {
        var settings = new AppSettings { WidgetHotkey = "Ctrl+Shift+W" };

        Assert.False(AppSettings.ApplyWidgetHotkeyMigration(settings));
        Assert.Equal("Ctrl+Shift+W", settings.WidgetHotkey);
    }

    [Fact]
    public void AppSettings_WidgetDefaults_StartHiddenAndPinned()
    {
        var settings = new AppSettings();

        Assert.Equal("Alt+Shift+F1", settings.WidgetHotkey);
        Assert.False(settings.WidgetVisible);
        Assert.True(settings.WidgetAlwaysOnTop);
        Assert.False(settings.WidgetCompactMode);
        Assert.Empty(settings.WidgetCompactByMonitor);
        Assert.False(settings.WidgetBoundsSaved);
        Assert.True(settings.WidgetShowCpu);
        Assert.True(settings.WidgetShowRam);
        Assert.True(settings.WidgetShowDisk);
        Assert.False(settings.WidgetShowGpu);
    }

    [Fact]
    public void AppSettings_WidgetMeters_KeepAtLeastOneVisible()
    {
        var settings = new AppSettings();
        Assert.True(settings.SetWidgetMetricVisible(WidgetMetric.Ram, false));
        Assert.True(settings.SetWidgetMetricVisible(WidgetMetric.Disk, false));
        Assert.Equal(1, settings.VisibleWidgetMetricCount);
        Assert.False(settings.SetWidgetMetricVisible(WidgetMetric.Cpu, false));
        Assert.True(settings.WidgetShowCpu);
        Assert.False(settings.SetWidgetMetricVisible((WidgetMetric)99, false));

        Assert.True(settings.SetWidgetMetricVisible(WidgetMetric.Ram, true));
        Assert.Equal(2, settings.VisibleWidgetMetricCount);
        Assert.True(settings.SetWidgetMetricVisible(WidgetMetric.Cpu, false));
        Assert.False(settings.WidgetShowCpu);
        Assert.True(settings.SetWidgetMetricVisible(WidgetMetric.Gpu, true));
        Assert.Equal(2, settings.VisibleWidgetMetricCount);
        Assert.True(settings.WidgetShowGpu);
    }

    [Fact]
    public void WidgetCompactMode_UsesTheChoiceMadeOnThatDisplay()
    {
        var settings = new AppSettings();

        settings.SetWidgetCompactMode(@"\\.\DISPLAY2", compact: true);

        Assert.True(settings.ResolveWidgetCompactMode(@"\\.\DISPLAY2"));
        // A display the user never configured follows the last global choice.
        Assert.True(settings.ResolveWidgetCompactMode(@"\\.\DISPLAY1"));
        Assert.True(settings.WidgetCompactMode);
    }

    [Fact]
    public void WidgetCompactMode_KeepsEachDisplayIndependent()
    {
        var settings = new AppSettings();

        settings.SetWidgetCompactMode(@"\\.\DISPLAY1", compact: false);
        settings.SetWidgetCompactMode(@"\\.\DISPLAY2", compact: true);

        Assert.False(settings.ResolveWidgetCompactMode(@"\\.\DISPLAY1"));
        Assert.True(settings.ResolveWidgetCompactMode(@"\\.\DISPLAY2"));
    }

    [Fact]
    public void WidgetCompactMode_UnknownOrMissingDisplayFallsBackToTheGlobalValue()
    {
        var settings = new AppSettings { WidgetCompactMode = true };

        Assert.True(settings.ResolveWidgetCompactMode(null));
        Assert.True(settings.ResolveWidgetCompactMode(""));
        Assert.True(settings.ResolveWidgetCompactMode("   "));
        Assert.True(settings.ResolveWidgetCompactMode(@"\\.\DISPLAY9"));
    }

    [Fact]
    public void WidgetCompactMode_AnEmptyNameStillUpdatesTheGlobalValue()
    {
        var settings = new AppSettings();

        settings.SetWidgetCompactMode(monitorName: null, compact: true);

        Assert.True(settings.WidgetCompactMode);
        Assert.Empty(settings.WidgetCompactByMonitor);
    }

    [Fact]
    public void WidgetCompactMode_SurvivesAJsonRoundTrip()
    {
        // The map is persisted with the rest of the settings, so a plain serializer pass must
        // restore every per-display choice instead of dropping the dictionary.
        var settings = new AppSettings();
        settings.SetWidgetCompactMode(@"\\.\DISPLAY2", compact: true);

        var json = System.Text.Json.JsonSerializer.Serialize(settings);
        var restored = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json)!;

        Assert.True(restored.ResolveWidgetCompactMode(@"\\.\DISPLAY2"));
    }

    [Fact]
    public void WidgetCompactMode_ResetClearsThePerDisplayMap()
    {
        var settings = new AppSettings();
        settings.SetWidgetCompactMode(@"\\.\DISPLAY2", compact: true, screenSize: "2560x1440");

        settings.ResetToDefaults();

        Assert.Empty(settings.WidgetCompactByMonitor);
        Assert.Empty(settings.WidgetCompactByScreenSize);
        Assert.False(settings.WidgetCompactMode);
    }

    [Fact]
    public void WidgetCompactMode_TwoIdenticalScreensShareTheLayoutTheyWereGiven()
    {
        // The point of the size fallback: configuring one 1920x1080 screen teaches the second
        // one, which was never named explicitly. The global value is reset afterwards so the
        // size lookup, not the global fallback, is what the assertions prove.
        var settings = new AppSettings();

        settings.SetWidgetCompactMode(@"\\.\DISPLAY2", compact: true, screenSize: "1920x1080");
        settings.WidgetCompactMode = false;

        Assert.True(settings.ResolveWidgetCompactMode(@"\\.\DISPLAY3", "1920x1080"));
        Assert.False(settings.ResolveWidgetCompactMode(@"\\.\DISPLAY3", "2560x1440"));
    }

    [Fact]
    public void WidgetCompactMode_ADeviceNameAlwaysBeatsASharedSize()
    {
        // Two identical monitors can still differ: the specific choice must win over the size.
        var settings = new AppSettings();
        settings.SetWidgetCompactMode(@"\\.\DISPLAY2", compact: true, screenSize: "1920x1080");
        settings.SetWidgetCompactMode(@"\\.\DISPLAY1", compact: false, screenSize: "1920x1080");

        Assert.True(settings.ResolveWidgetCompactMode(@"\\.\DISPLAY2", "1920x1080"));
        Assert.False(settings.ResolveWidgetCompactMode(@"\\.\DISPLAY1", "1920x1080"));
    }

    [Fact]
    public void WidgetCompactMode_SizeOnlyIsUsedWhenNoNameIsKnown()
    {
        var settings = new AppSettings();
        settings.SetWidgetCompactMode(@"\\.\DISPLAY2", compact: true, screenSize: "1920x1080");
        settings.WidgetCompactMode = false;

        // A missing device name still resolves through the size, so a widget placed before its
        // HWND exists does not lose the layout.
        Assert.True(settings.ResolveWidgetCompactMode(null, "1920x1080"));
        Assert.False(settings.ResolveWidgetCompactMode(null, "1024x768"));
    }

    [Fact]
    public void WidgetCompactMode_SizeKeysSurviveAJsonRoundTrip()
    {
        var settings = new AppSettings();
        settings.SetWidgetCompactMode(@"\\.\DISPLAY2", compact: true, screenSize: "1920x1080");

        var json = System.Text.Json.JsonSerializer.Serialize(settings);
        var restored = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json)!;

        Assert.True(restored.ResolveWidgetCompactMode(@"\\.\DISPLAY3", "1920x1080"));
        Assert.Equal("1920x1080", Assert.Single(restored.WidgetCompactByScreenSize).Key);
    }

    [Fact]
    public void AppSettings_OnboardingDefaultsFalse_AndMigratesLegacyProfiles()
    {
        var fresh = new AppSettings();
        Assert.False(fresh.OnboardingCompleted);

        var legacyJson = """{"Theme":0,"Language":0}""";
        var migrated = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(legacyJson)!;
        Assert.True(AppSettings.ApplyOnboardingDefault(migrated, legacyJson));
        Assert.True(migrated.OnboardingCompleted);

        var explicitFalseJson = """{"Theme":0,"OnboardingCompleted":false}""";
        var explicitFalse = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(explicitFalseJson)!;
        Assert.False(AppSettings.ApplyOnboardingDefault(explicitFalse, explicitFalseJson));
        Assert.False(explicitFalse.OnboardingCompleted);

        var explicitTrueJson = """{"Theme":0,"OnboardingCompleted":true}""";
        var explicitTrue = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(explicitTrueJson)!;
        Assert.False(AppSettings.ApplyOnboardingDefault(explicitTrue, explicitTrueJson));
        Assert.True(explicitTrue.OnboardingCompleted);
    }
}
