using CyberManager.Common.I18n;
using Xunit;

namespace CyberManager.Tests;

// Shares Strings.Current with ProcessSummaryTextTests, so both classes run serialized.
[Collection("StringsSequential")]
public class StringsTests
{
    [Fact]
    public void T_ExistingKeySpanish_ReturnsSpanish()
    {
        Strings.Current = Lang.Es;
        var result = Strings.T("Kill");
        Assert.Equal("Finalizar tarea", result);
    }

    [Fact]
    public void T_ExistingKeyEnglish_ReturnsEnglish()
    {
        Strings.Current = Lang.En;
        var result = Strings.T("Kill");
        Assert.Equal("End Task", result);
    }

    [Fact]
    public void T_MissingKey_ReturnsKey()
    {
        var result = Strings.T("NonExistentKey");
        Assert.Equal("NonExistentKey", result);
    }

    [Fact]
    public void T_WithArgs_FormatsCorrectly()
    {
        Strings.Current = Lang.En;
        var result = Strings.T("ProcessesCount", 42);
        Assert.Equal("42 processes", result);
    }

    [Fact]
    public void T_WithArgs_Spanish_FormatsCorrectly()
    {
        Strings.Current = Lang.Es;
        var result = Strings.T("ProcessesCount", 42);
        Assert.Equal("42 procesos", result);
    }

    [Fact]
    public void T_TotalRamLabel_EnglishAndSpanish()
    {
        Strings.Current = Lang.En;
        Assert.Equal("Total RAM", Strings.T("TotalRamLabel"));

        Strings.Current = Lang.Es;
        Assert.Equal("RAM total", Strings.T("TotalRamLabel"));
    }

    [Fact]
    public void T_HistorySamples_EnglishAndSpanish()
    {
        Strings.Current = Lang.En;
        Assert.Equal("History: latest 60 samples", Strings.T("HistorySamples", 60));

        Strings.Current = Lang.Es;
        Assert.Equal("Historial: últimas 60 muestras", Strings.T("HistorySamples", 60));
    }

    [Fact]
    public void T_SearchPlaceholder_English()
    {
        Strings.Current = Lang.En;
        Assert.Equal("Search process, PID or path...", Strings.T("SearchPlaceholder"));
    }

    [Fact]
    public void T_SearchPlaceholder_Spanish()
    {
        Strings.Current = Lang.Es;
        Assert.Equal("Buscar proceso, PID o ruta...", Strings.T("SearchPlaceholder"));
    }

    [Fact]
    public void T_AllKeys_HaveBothLanguages()
    {
        var keys = new[]
        {
            "AppTitle", "AppSubtitle", "SearchPlaceholder", "Process", "Pid", "Cpu", "Memory",
            "Threads", "Path", "Status", "Running", "Suspended", "Kill", "KillTree",
            "Suspend", "Resume", "Restart", "RestartConfirm", "RestartUnavailable", "RestartPackagedUnsupported", "RestartFailed", "RestartHintSuspended", "RestartHintNoPath", "RestartHintPackaged", "RestartShortcutHint", "CopyPath", "CopyProcessInfo", "ProcessInfoCopied", "OpenFolder", "SearchOnline", "Priority",
            "NoProcesses", "NoSearchMatches", "NoProcessesFiltered", "Refresh", "AlwaysOnTop", "KillConfirm", "KillTreeConfirm",
            "PauseDetection", "ResumeDetection", "DetectionPaused",
            "Settings", "About", "ThemeCyberManager", "ThemeGray", "ThemeLight", "ThemeInstantNote",
            "TextMenuUndo", "TextMenuRedo", "TextMenuCut", "TextMenuCopy", "TextMenuPaste",
            "TextMenuSelectAll", "TextMenuDelete", "LanguageDesc", "ThemeDesc",
            "WidgetPinned", "WidgetUnpinned", "NavStartup", "NavStartupTip",
            "StartupTitle", "StartupSubtitle", "StartupName", "StartupPublisher", "StartupSource",
            "StartupEnabled", "StartupDisabled", "StartupCount", "StartupEmpty",
            "StartupActionEnable", "StartupActionDisable", "StartupActionChange",
            "StartupEnableConfirm", "StartupDisableConfirm", "StartupToggleDoneEnabled",
            "StartupToggleDoneDisabled", "StartupToggleFailed", "StartupBackupNotice", "StartupSelectRow",
            "StartupActionUndo", "StartupUndoTooltip", "StartupUndoConfirm", "StartupUndoDoneEnabled",
            "StartupUndoDoneDisabled", "StartupUndoNothing", "StartupUndoFailed",
            "StartupSourceRegistryUser", "StartupSourceRegistryMachine",
            "StartupSourceRegistryMachine32", "StartupSourceFolderUser", "StartupSourceFolderCommon",
            "Ok", "Cancel", "DoNotShowAgain", "Close", "Updated", "Ready", "CheckUpdatesAction", "CheckUpdates",
            "UpdatesAndMaintenance", "ElevationRequired", "ConfirmAction",
            "GroupByApp", "Ungroup", "KillGroupConfirm", "SuspendGroupConfirm", "ResumeGroupConfirm",
            "KillSelectionConfirm", "KillSelectionDone", "SelectionCount", "SelectionCountShort",
            "EndSelected", "EndSelectedTooltip", "EndTaskTooltip", "ClearSelection",
            "SingleProcessOnly",
            "MainProcess", "WorkerProcess", "PriorityIdle", "PriorityBelowNormal", "TextSize",
            "CompactModeTitle", "CompactModeDesc", "CompactMode", "MoreDetails", "CompactModeHeader", "CompactContextHint",
            "SettingsTitle", "SettingsSubtitle", "ShowIdleProcessTitle", "ShowIdleProcessDesc",
            "GroupByAppTitle", "GroupByAppDesc", "HighlightSuspendedTitle", "HighlightSuspendedDesc",
            "HideSystemProcesses", "HideSystemProcessesTitle", "HideSystemProcessesDesc",
            "RefreshIntervalTitle", "RefreshIntervalDesc", "RefreshFast", "RefreshNormal", "RefreshSlow",
            "StartWithWindowsTitle", "MinimizeToTrayTitle", "AlwaysOnTopTitle",
            "GlobalHotkeyTitle", "ResetDefaults", "SettingsSaved",
            "Update", "UpdateTagUnrecognized", "UpdateAvailable", "UpToDate",
            "FloatingWidget", "CloseWidget", "WidgetHotkeyTitle", "WidgetHotkeyDesc", "ShowMainWindow",
            "MoreOptions", "DocumentationWiki", "AboutCyberManager", "Description",
            "Unknown", "CpuModel", "TotalRam", "TotalRamLabel", "HistorySamples",
            "Disks", "DiskActivity", "OpenDiskPerformance", "AllDisksCombined", "DiskNumber", "DiskSelection",
            "DiskActiveTime", "DiskTransferRate", "DiskReadSpeed", "DiskWriteSpeed", "DiskResponseTime",
            "DiskQueueLength", "DiskTotalRead", "DiskTotalWritten", "DiskTransfers", "DiskCount", "DiskHistoryHint",
            "DiskCombinedHint", "DiskSelectedHint", "DiskWarmingUp", "DiskUnavailable", "DiskLedRates",
            "DiskReading", "DiskWriting", "DiskReadingWriting", "DiskIdle",
            "OnboardingTitle", "OnboardingStep1", "OnboardingStep2", "OnboardingStep3",
            "OnboardingWelcomeHeading", "OnboardingWelcomeSubtitle", "OnboardingLanguageLabel", "OnboardingThemeLabel",
            "OnboardingBehaviorHeading", "OnboardingBehaviorSubtitle", "OnboardingRefreshRateLabel",
            "OnboardingStartWithWindowsDesc", "OnboardingTrayOnCloseDesc", "OnboardingGroupProcessesDesc",
            "OnboardingReadyHeading", "OnboardingReadySubtitle", "OnboardingTipHotkeyTitle", "OnboardingTipHotkeyDesc",
            "OnboardingTipCompactTitle", "OnboardingTipCompactDesc", "OnboardingTipTrayTitle", "OnboardingTipTrayDesc",
            "OnboardingSkip", "OnboardingBack", "OnboardingNext", "OnboardingFinish",
            "SettingsWelcomeGuideTitle", "SettingsWelcomeGuideDesc", "SettingsWelcomeGuideBtn"
        };
        foreach (var key in keys)
        {
            Strings.Current = Lang.En;
            var en = Strings.T(key);
            Strings.Current = Lang.Es;
            var es = Strings.T(key);
            Assert.False(string.IsNullOrEmpty(en), $"EN value for {key} is empty");
            Assert.False(string.IsNullOrEmpty(es), $"ES value for {key} is empty");
        }
    }
}
