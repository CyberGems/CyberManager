using System.Diagnostics;
using System.Text;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;

namespace CyberManager.Common.Settings;

public enum WidgetLayout { Expanded, Compact, Minimal }

public enum WidgetMetric { Cpu, Ram, Disk, Gpu }

public enum AppTheme { CyberManager, Gray, Light }

public sealed class DriveLimit
{
    public bool Enabled { get; set; }
    public int Minimum { get; set; } = 10;
    public bool InGigabytes { get; set; }

    public bool IsLow(long free, long total) =>
        Enabled && total > 0 && free >= 0 &&
        (InGigabytes ? free < Minimum * 1073741824L : free * 100d / total < Minimum);
}

public sealed class AppSettings
{
    public bool CpuAlert { get; set; }
    public bool RamAlert { get; set; }
    public int CpuLimit { get; set; } = 90;
    public int RamLimit { get; set; } = 85;
    public HashSet<string> CollapsedSettingsSections { get; set; } = [];
    public Dictionary<string, DriveLimit>? DriveAlerts { get; set; }

    public const string DefaultSortColumn = "CpuPercent";
    public const int MaxRecentTasks = 20;
    public const int MaxRecentSearches = 10;

    /// <summary>
    /// The widget shortcut current releases ship as the default. The migration below and
    /// the property default read this constant instead of rebuilding a whole profile.
    /// </summary>
    public const string DefaultWidgetHotkey = "Alt+Shift+F1";

    private static readonly string[] SortableColumns =
    {
        "Name", "Status", "Pid", "UserName", "CpuPercent", "WorkingSetBytes", "ThreadCount", "Priority", "ExePath",
        "GpuPercent", "GpuEngineFormatted", "DiskBytesPerSecond", "DiskReadBytesPerSecond", "DiskWriteBytesPerSecond"
    };

    /// <summary>
    /// Interface language. Persisted as its code by <see cref="LanguageJsonConverter"/>,
    /// which still reads the numeric enum values older profiles stored.
    /// </summary>
    [JsonConverter(typeof(LanguageJsonConverter))]
    public Lang Language { get; set; } = Languages.FromCulture(System.Globalization.CultureInfo.CurrentUICulture);
    public AppTheme Theme { get; set; } = AppTheme.CyberManager;
    /// <summary>
    /// Accent tint id (see <c>AccentTints</c>). Kept as a string so a profile
    /// written by a newer or older build still loads: an unknown id falls back
    /// to the signature cyan instead of failing the whole deserialization.
    /// </summary>
    public string AccentTint { get; set; } = "cyan";
    /// <summary>
    /// Accent intensity, 0 to 100. 100 paints the certified tint unchanged and
    /// lower values mute its saturation (see <c>AccentTints</c>). Stored under
    /// the suite-wide <c>colorIntensity</c> key; older profiles used
    /// <c>AccentIntensity</c> and are migrated on load.
    /// </summary>
    [JsonPropertyName("colorIntensity")]
    public int ColorIntensity { get; set; } = 100;
    public double RefreshIntervalMs { get; set; } = 800;
    public bool AlwaysOnTop { get; set; }
    public bool CompactAlwaysOnTop { get; set; }
    public bool GroupProcesses { get; set; } = true;
    public double RowFontSize { get; set; } = 13.0;
    public bool ShowSuspended { get; set; } = true;
    public bool HighlightNewProcesses { get; set; } = true;
    public bool HideSystemProcesses { get; set; }
    public bool HeavyProcessesOnly { get; set; }
    public ProcessCategoryFilter CategoryFilter { get; set; } = ProcessCategoryFilter.All;
    public StartupEntryFilter StartupFilter { get; set; } = StartupEntryFilter.All;
    /// <summary>
    /// SortMemberPath of the process grid column the user last sorted by. Persisted so the
    /// ordering survives restarts.
    /// </summary>
    public string SortColumn { get; set; } = DefaultSortColumn;
    /// <summary>
    /// True when the persisted sort is ascending. The default grid sort is descending CPU.
    /// </summary>
    public bool SortAscending { get; set; }
    public string SearchText { get; set; } = "";
    public List<string> RecentSearches { get; set; } = new();
    public List<string> RecentTasks { get; set; } = new();
    public HashSet<string> SuppressedConfirmations { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool MinimizeToTrayOnMinimize { get; set; }
    public bool MinimizeToTrayOnClose { get; set; } = true;
    [JsonIgnore]
    public bool MinimizeToTray
    {
        get => MinimizeToTrayOnClose;
        set => MinimizeToTrayOnClose = value;
    }
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; }
    public bool AutoCheckForUpdates { get; set; } = true;
    public string SkippedUpdateVersion { get; set; } = "";
    /// <summary>
    /// Shows the "More apps from CyberGems" row in the About window.
    /// </summary>
    public bool ShowSuiteRecommendations { get; set; } = true;
    public string GlobalHotkey { get; set; } = "Alt+Shift+M";
    public string WidgetHotkey { get; set; } = DefaultWidgetHotkey;
    public bool WidgetVisible { get; set; }
    public bool WidgetAlwaysOnTop { get; set; } = true;
    /// <summary>Shows the widget's compact layout: two usage rings instead of the sparklines.</summary>
    public bool WidgetCompactMode { get; set; }
    public WidgetLayout? WidgetLayoutMode { get; set; }
    public Dictionary<string, WidgetLayout> WidgetLayoutByMonitor { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, WidgetLayout> WidgetLayoutByScreenSize { get; set; } = new(StringComparer.Ordinal);
    /// <summary>Whether each meter row, ring or bar is shown in the floating widget.</summary>
    public bool WidgetShowCpu { get; set; } = true;
    public bool WidgetShowRam { get; set; } = true;
    public bool WidgetShowDisk { get; set; } = true;
    public bool WidgetShowGpu { get; set; }
    /// <summary>
    /// Layout the user picked on each display, keyed by the monitor device name. The widget is
    /// moved between screens often, and a small secondary display usually wants the compact
    /// rings while the main one keeps the sparklines.
    /// </summary>
    public Dictionary<string, bool> WidgetCompactByMonitor { get; set; } = new(StringComparer.Ordinal);
    /// <summary>
    /// Fallback for displays that were never configured, keyed by resolution (<c>1920x1080</c>).
    /// Two identical screens then share a layout instead of both starting from the global value.
    /// A device-name entry always wins, so the same pair can still be set to different layouts.
    /// </summary>
    public Dictionary<string, bool> WidgetCompactByScreenSize { get; set; } = new(StringComparer.Ordinal);
    public bool WidgetBoundsSaved { get; set; }
    public double WidgetLeft { get; set; }
    public double WidgetTop { get; set; }
    public bool ShowIdleProcess { get; set; }
    public bool CompactMode { get; set; }
    /// <summary>
    /// SortMemberPath values of the process grid columns hidden by the user. Kept as a
    /// comma-separated list so the column layout survives restarts.
    /// </summary>
    public string HiddenProcessColumns { get; set; } = "";
    /// <summary>
    /// SortMemberPath values of the compact process grid columns hidden by the user.
    /// Stored separately from the full grid so each layout keeps its own column choice.
    /// </summary>
    public string HiddenCompactColumns { get; set; } = "";
    public bool ShowGpuPercentColumn { get; set; }
    public bool ShowGpuEngineColumn { get; set; }
    public bool MainWindowBoundsSaved { get; set; }
    public string MainWindowMonitor { get; set; } = "";
    public double MainWindowLeft { get; set; }
    public double MainWindowTop { get; set; }
    public double MainWindowWidth { get; set; } = 1100;
    public double MainWindowHeight { get; set; } = 700;
    public bool MainWindowMaximized { get; set; }
    public bool CompactWindowBoundsSaved { get; set; }
    public string CompactWindowMonitor { get; set; } = "";
    public double CompactWindowLeft { get; set; }
    public double CompactWindowTop { get; set; }
    public double CompactWindowWidth { get; set; } = 560;
    public double CompactWindowHeight { get; set; } = 360;
    public bool OnboardingCompleted { get; set; }
    public bool HasSeenTrayPinTip { get; set; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>
    /// Test seams: when the suite points these at temporary folders, Load, Save and the
    /// quarantine stay off the real profile. The app never sets them, and they are
    /// internal so they cannot leak into the public settings surface.
    /// </summary>
    internal static string? SettingsDirectoryOverride { get; set; }
    internal static string? LegacySettingsDirectoryOverride { get; set; }

    /// <summary>
    /// True while the app runs on an overridden settings folder, which only the
    /// capture and desktop end-to-end harnesses do.
    /// <para>
    /// A throwaway profile must not repair, create or delete the machine's real
    /// autostart entry: it belongs to the user's installed copy, and a test that
    /// deleted it would silently stop the app from starting with Windows. The
    /// startup repair is skipped while this is true.
    /// </para>
    /// </summary>
    public static bool UsesIsolatedProfile => SettingsDirectoryOverride is not null;

    /// <summary>
    /// Debug-only capture seam (see SUITE-CAPTURES): a debug build launched with
    /// <c>CYBERMANAGER_SETTINGS_DIR</c> set reads and writes that folder instead of the
    /// user's profile, so a capture can seed language, theme and window size without
    /// touching the real settings.json. Release builds ignore the variable, which keeps
    /// the shipped binary's settings surface unchanged.
    /// </summary>
#if DEBUG
    public static void ApplyCaptureDirectoryFromEnvironment()
    {
        var captureDirectory = Environment.GetEnvironmentVariable("CYBERMANAGER_SETTINGS_DIR");
        if (string.IsNullOrWhiteSpace(captureDirectory)) return;
        SettingsDirectoryOverride = System.IO.Path.GetFullPath(captureDirectory);
        LegacySettingsDirectoryOverride = SettingsDirectoryOverride;
    }
#endif

    private static string SettingsDirectory => SettingsDirectoryOverride
        ?? System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CyberManager");
    private static string LegacySettingsDirectory => LegacySettingsDirectoryOverride
        ?? System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "CyberManager");
    private static string SettingsPath => System.IO.Path.Combine(SettingsDirectory, "settings.json");
    private static string LegacySettingsPath => System.IO.Path.Combine(LegacySettingsDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            var sourcePath = File.Exists(SettingsPath)
                ? SettingsPath
                : LegacySettingsPath;
            if (File.Exists(sourcePath))
            {
                var rawJson = File.ReadAllText(sourcePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(
                    rawJson,
                    JsonOptions) ?? new();
                ApplyOnboardingDefault(settings, rawJson);
                ApplyLegacyColorIntensity(rawJson, settings);
                settings.Normalize();
                // A profile still living in the legacy machine-wide location is migrated
                // by giving the per-user location its own copy right away: from then on
                // settings.json is the single source of truth, and losing the new file
                // later can no longer silently resurrect the pre-migration snapshot.
                if (ApplyWidgetHotkeyMigration(settings)
                    || string.Equals(sourcePath, LegacySettingsPath, StringComparison.OrdinalIgnoreCase))
                {
                    settings.Save();
                }
                return settings;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to load settings: {ex}");
            QuarantineUnreadableProfile();
        }

        return new AppSettings();
    }

    /// <summary>
    /// A profile the runtime cannot parse would be overwritten by the next save with no
    /// trace left. Move it aside first, best effort, so the bytes can still be inspected
    /// or recovered by hand.
    /// </summary>
    private static void QuarantineUnreadableProfile()
    {
        try
        {
            var sourcePath = File.Exists(SettingsPath) ? SettingsPath : LegacySettingsPath;
            if (!File.Exists(sourcePath))
            {
                return;
            }

            var directory = System.IO.Path.GetDirectoryName(sourcePath)!;
            var quarantinePath = System.IO.Path.Combine(
                directory,
                $"settings.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.Move(sourcePath, quarantinePath);
            Debug.WriteLine($"Quarantined the unreadable settings profile as {quarantinePath}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to quarantine the settings profile: {ex}");
        }
    }

    /// <summary>Widget shortcut that older releases shipped as the default.</summary>
    internal const string LegacyWidgetHotkey = "Alt+Shift+W";

    /// <summary>
    /// Moves stored settings off the legacy widget shortcut once, so the new default takes
    /// effect on existing installs instead of keeping a key now used by CyberWall.
    /// </summary>
    public static bool ApplyWidgetHotkeyMigration(AppSettings settings)
    {
        if (!string.Equals(settings.WidgetHotkey, LegacyWidgetHotkey, StringComparison.OrdinalIgnoreCase))
            return false;

        settings.WidgetHotkey = DefaultWidgetHotkey;
        return true;
    }

    public void Save()
    {
        TrySave();
    }

    // The save timer, the exit path and the widget can all persist at once, and two
    // writers interleaving Normalize with serialization or fighting over the same
    // File.Replace can lose the profile. One gate serializes every write; it is static
    // so it also covers separate instances in the same process.
    private static readonly SemaphoreSlim SaveGate = new(1, 1);

    public bool TrySave()
    {
        var temporaryPath = "";
        try
        {
            SaveGate.Wait();
            try
            {
                Normalize();
                var directory = System.IO.Path.GetDirectoryName(SettingsPath)!;
                Directory.CreateDirectory(directory);
                temporaryPath = CreateTemporaryPath(directory);
                File.WriteAllText(temporaryPath, JsonSerializer.Serialize(this, JsonOptions), Encoding.UTF8);
                ReplaceAtomically(temporaryPath);
                return true;
            }
            finally
            {
                SaveGate.Release();
                if (!string.IsNullOrEmpty(temporaryPath))
                {
                    try { File.Delete(temporaryPath); } catch (IOException) { }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to save settings: {ex}");
            return false;
        }
    }

    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        var temporaryPath = "";
        try
        {
            await SaveGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        try
        {
            Normalize();
            var directory = System.IO.Path.GetDirectoryName(SettingsPath)!;
            Directory.CreateDirectory(directory);
            temporaryPath = CreateTemporaryPath(directory);
            await File.WriteAllTextAsync(
                temporaryPath,
                JsonSerializer.Serialize(this, JsonOptions),
                Encoding.UTF8,
                cancellationToken).ConfigureAwait(false);
            ReplaceAtomically(temporaryPath);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to save settings asynchronously: {ex}");
            return false;
        }
        finally
        {
            SaveGate.Release();
            if (!string.IsNullOrEmpty(temporaryPath))
            {
                try { File.Delete(temporaryPath); } catch (IOException) { }
            }
        }
    }

    public static bool ApplyOnboardingDefault(AppSettings settings, string rawJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return false;

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (string.Equals(prop.Name, nameof(OnboardingCompleted), StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Existing profiles from before onboarding shipped already know the app;
            // only fresh installations should start with OnboardingCompleted = false.
            settings.OnboardingCompleted = true;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Older profiles stored the slider under <c>AccentIntensity</c>. The new key
    /// wins when both exist; otherwise the legacy value carries over and is
    /// normalized before use.
    /// </summary>
    private static void ApplyLegacyColorIntensity(string rawJson, AppSettings settings)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return;
            if (doc.RootElement.TryGetProperty("colorIntensity", out _)) return;
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (!string.Equals(prop.Name, "AccentIntensity", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (prop.Value.TryGetInt32(out var value)) settings.ColorIntensity = value;
                return;
            }
        }
        catch (JsonException)
        {
            // Deserialization already produced a default profile; nothing to migrate.
        }
    }

    private void Normalize()
    {
        CollapsedSettingsSections ??= [];
        RefreshIntervalMs = Math.Clamp(RefreshIntervalMs, 500, 2000);
        RowFontSize = Math.Clamp(RowFontSize, 11, 17);
        MainWindowWidth = NormalizeDimension(MainWindowWidth, 900, 1100);
        MainWindowHeight = NormalizeDimension(MainWindowHeight, 520, 700);
        CompactWindowWidth = NormalizeDimension(CompactWindowWidth, 500, 560);
        CompactWindowHeight = NormalizeDimension(CompactWindowHeight, 220, 360);
        MainWindowLeft = NormalizeCoordinate(MainWindowLeft);
        MainWindowTop = NormalizeCoordinate(MainWindowTop);
        CompactWindowLeft = NormalizeCoordinate(CompactWindowLeft);
        CompactWindowTop = NormalizeCoordinate(CompactWindowTop);
        WidgetLeft = NormalizeCoordinate(WidgetLeft);
        WidgetTop = NormalizeCoordinate(WidgetTop);
        if (!Enum.IsDefined(Theme)) Theme = AppTheme.CyberManager;
        ColorIntensity = Math.Clamp((int)Math.Round(ColorIntensity / 5.0) * 5, 0, 100);
        if (!Enum.IsDefined(CategoryFilter)) CategoryFilter = ProcessCategoryFilter.All;
        if (WidgetLayoutMode is { } layout && !Enum.IsDefined(layout)) WidgetLayoutMode = null;
        WidgetLayoutByMonitor ??= new(StringComparer.Ordinal);
        WidgetLayoutByScreenSize ??= new(StringComparer.Ordinal);
        foreach (var map in new[] { WidgetLayoutByMonitor, WidgetLayoutByScreenSize })
            foreach (var key in map.Where(pair => !Enum.IsDefined(pair.Value)).Select(pair => pair.Key).ToArray()) map.Remove(key);
        WidgetCompactByMonitor ??= new(StringComparer.Ordinal);
        WidgetCompactByScreenSize ??= new(StringComparer.Ordinal);
        EnsureVisibleWidgetMetric();
        SearchText ??= "";
        if (!Enum.IsDefined(StartupFilter)) StartupFilter = StartupEntryFilter.All;
        SortColumn = NormalizeSortColumn(SortColumn);
        if (!ShowGpuPercentColumn && !ShowGpuEngineColumn && (SortColumn is "GpuPercent" or "GpuEngineFormatted"))
        {
            SortColumn = DefaultSortColumn;
            SortAscending = false;
        }
        RecentSearches = NormalizeSearchHistory(RecentSearches);
        RecentTasks = NormalizeTaskHistory(RecentTasks);
        SuppressedConfirmations ??= new(StringComparer.OrdinalIgnoreCase);
        GlobalHotkey = GlobalHotkey?.Trim() ?? "";
        WidgetHotkey = WidgetHotkey?.Trim() ?? "";
    }

    public void ResetToDefaults()
    {
        // OnboardingCompleted is deliberately absent: a user restoring factory settings
        // has already seen onboarding, and the welcome guide can replay it from Settings.
        var defaults = new AppSettings();

        CpuAlert = RamAlert = false;
        CpuLimit = defaults.CpuLimit;
        RamLimit = defaults.RamLimit;
        CollapsedSettingsSections = [];
        DriveAlerts = null;
        Language = defaults.Language;
        Theme = defaults.Theme;
        AccentTint = defaults.AccentTint;
        ColorIntensity = defaults.ColorIntensity;
        RefreshIntervalMs = defaults.RefreshIntervalMs;
        AlwaysOnTop = defaults.AlwaysOnTop;
        CompactAlwaysOnTop = defaults.CompactAlwaysOnTop;
        GroupProcesses = defaults.GroupProcesses;
        RowFontSize = defaults.RowFontSize;
        ShowSuspended = defaults.ShowSuspended;
        HighlightNewProcesses = defaults.HighlightNewProcesses;
        HideSystemProcesses = defaults.HideSystemProcesses;
        HeavyProcessesOnly = defaults.HeavyProcessesOnly;
        CategoryFilter = defaults.CategoryFilter;
        StartupFilter = defaults.StartupFilter;
        SortColumn = defaults.SortColumn;
        SortAscending = defaults.SortAscending;
        SearchText = defaults.SearchText;
        RecentSearches = new();
        RecentTasks = new();
        SuppressedConfirmations = new(StringComparer.OrdinalIgnoreCase);
        MinimizeToTrayOnMinimize = defaults.MinimizeToTrayOnMinimize;
        MinimizeToTrayOnClose = defaults.MinimizeToTrayOnClose;
        StartWithWindows = defaults.StartWithWindows;
        StartMinimized = defaults.StartMinimized;
        AutoCheckForUpdates = defaults.AutoCheckForUpdates;
        SkippedUpdateVersion = defaults.SkippedUpdateVersion;
        ShowSuiteRecommendations = defaults.ShowSuiteRecommendations;
        GlobalHotkey = defaults.GlobalHotkey;
        ShowIdleProcess = defaults.ShowIdleProcess;
        CompactMode = defaults.CompactMode;
        HiddenProcessColumns = defaults.HiddenProcessColumns;
        HiddenCompactColumns = defaults.HiddenCompactColumns;
        ShowGpuPercentColumn = defaults.ShowGpuPercentColumn;
        ShowGpuEngineColumn = defaults.ShowGpuEngineColumn;
        MainWindowBoundsSaved = defaults.MainWindowBoundsSaved;
        MainWindowMonitor = defaults.MainWindowMonitor;
        MainWindowLeft = defaults.MainWindowLeft;
        MainWindowTop = defaults.MainWindowTop;
        MainWindowWidth = defaults.MainWindowWidth;
        MainWindowHeight = defaults.MainWindowHeight;
        MainWindowMaximized = defaults.MainWindowMaximized;
        CompactWindowBoundsSaved = defaults.CompactWindowBoundsSaved;
        CompactWindowMonitor = defaults.CompactWindowMonitor;
        CompactWindowLeft = defaults.CompactWindowLeft;
        CompactWindowTop = defaults.CompactWindowTop;
        CompactWindowWidth = defaults.CompactWindowWidth;
        CompactWindowHeight = defaults.CompactWindowHeight;
        WidgetHotkey = defaults.WidgetHotkey;
        WidgetVisible = defaults.WidgetVisible;
        WidgetAlwaysOnTop = defaults.WidgetAlwaysOnTop;
        WidgetCompactMode = defaults.WidgetCompactMode;
        WidgetLayoutMode = null;
        WidgetLayoutByMonitor = new(StringComparer.Ordinal);
        WidgetLayoutByScreenSize = new(StringComparer.Ordinal);
        WidgetCompactByMonitor = new(StringComparer.Ordinal);
        WidgetCompactByScreenSize = new(StringComparer.Ordinal);
        WidgetShowCpu = defaults.WidgetShowCpu;
        WidgetShowRam = defaults.WidgetShowRam;
        WidgetShowDisk = defaults.WidgetShowDisk;
        WidgetShowGpu = defaults.WidgetShowGpu;
        WidgetBoundsSaved = defaults.WidgetBoundsSaved;
        WidgetLeft = defaults.WidgetLeft;
        WidgetTop = defaults.WidgetTop;
        HasSeenTrayPinTip = defaults.HasSeenTrayPinTip;
    }

    public bool ResolveAlwaysOnTop(bool compact) => compact ? CompactAlwaysOnTop : AlwaysOnTop;

    public void ToggleAlwaysOnTop(bool compact)
    {
        if (compact) CompactAlwaysOnTop = !CompactAlwaysOnTop;
        else AlwaysOnTop = !AlwaysOnTop;
    }

    public bool IsConfirmationSuppressed(string key) =>
        !string.IsNullOrWhiteSpace(key) && SuppressedConfirmations.Contains(key);

    /// <summary>
    /// Layout the widget should use on a display. The device-name entry wins, because it is the
    /// most specific. A display that was never configured falls back to the layout picked on any
    /// screen with the same resolution, so two identical monitors do not need configuring twice.
    /// A missing name or size falls back to the global choice, which keeps the widget usable
    /// when the monitor information is unavailable.
    /// </summary>
    public WidgetLayout ResolveWidgetLayout(string? monitorName, string? screenSize = null)
    {
        if (!string.IsNullOrWhiteSpace(monitorName) && WidgetLayoutByMonitor.TryGetValue(monitorName, out var named) && Enum.IsDefined(named)) return named;
        if (!string.IsNullOrWhiteSpace(monitorName) && WidgetCompactByMonitor.TryGetValue(monitorName, out var oldNamed)) return oldNamed ? WidgetLayout.Compact : WidgetLayout.Expanded;
        if (!string.IsNullOrWhiteSpace(screenSize) && WidgetLayoutByScreenSize.TryGetValue(screenSize, out var sized) && Enum.IsDefined(sized)) return sized;
        if (!string.IsNullOrWhiteSpace(screenSize) && WidgetCompactByScreenSize.TryGetValue(screenSize, out var oldSized)) return oldSized ? WidgetLayout.Compact : WidgetLayout.Expanded;
        return WidgetLayoutMode is { } layout && Enum.IsDefined(layout) ? layout : WidgetCompactMode ? WidgetLayout.Compact : WidgetLayout.Expanded;
    }

    public void SetWidgetLayout(string? monitorName, WidgetLayout layout, string? screenSize = null)
    {
        if (!Enum.IsDefined(layout)) layout = WidgetLayout.Expanded;
        WidgetLayoutMode = layout;
        if (!string.IsNullOrWhiteSpace(monitorName)) WidgetLayoutByMonitor[monitorName] = layout;
        if (!string.IsNullOrWhiteSpace(screenSize)) WidgetLayoutByScreenSize[screenSize] = layout;
        SetWidgetCompactMode(monitorName, layout != WidgetLayout.Expanded, screenSize);
    }

    public bool IsWidgetMetricVisible(WidgetMetric metric) => metric switch
    {
        WidgetMetric.Cpu => WidgetShowCpu,
        WidgetMetric.Ram => WidgetShowRam,
        WidgetMetric.Disk => WidgetShowDisk,
        WidgetMetric.Gpu => WidgetShowGpu,
        _ => false
    };

    public int VisibleWidgetMetricCount =>
        (WidgetShowCpu ? 1 : 0) + (WidgetShowRam ? 1 : 0) + (WidgetShowDisk ? 1 : 0) + (WidgetShowGpu ? 1 : 0);

    /// <summary>
    /// Toggles one widget meter. Turning off the last visible meter is refused so the widget
    /// never opens an empty card; returns false when the request was rejected.
    /// </summary>
    public bool SetWidgetMetricVisible(WidgetMetric metric, bool visible)
    {
        if (!Enum.IsDefined(metric)) return false;
        if (!visible && IsWidgetMetricVisible(metric) && VisibleWidgetMetricCount <= 1) return false;

        switch (metric)
        {
            case WidgetMetric.Cpu: WidgetShowCpu = visible; break;
            case WidgetMetric.Ram: WidgetShowRam = visible; break;
            case WidgetMetric.Disk: WidgetShowDisk = visible; break;
            case WidgetMetric.Gpu: WidgetShowGpu = visible; break;
        }
        return true;
    }

    /// <summary>Repairs a profile that disabled every widget meter.</summary>
    public void EnsureVisibleWidgetMetric()
    {
        if (VisibleWidgetMetricCount == 0) WidgetShowCpu = true;
    }

    public bool ResolveWidgetCompactMode(string? monitorName, string? screenSize = null)
    {
        if (!string.IsNullOrWhiteSpace(monitorName)
            && WidgetCompactByMonitor.TryGetValue(monitorName, out var byName))
        {
            return byName;
        }

        if (!string.IsNullOrWhiteSpace(screenSize)
            && WidgetCompactByScreenSize.TryGetValue(screenSize, out var bySize))
        {
            return bySize;
        }

        return WidgetCompactMode;
    }

    /// <summary>
    /// Records the layout chosen on a display, keyed by its device name and also by its
    /// resolution so a screen of the same size inherits it. The global value is updated too,
    /// so a widget on an unknown display starts from the most recent choice.
    /// </summary>
    public void SetWidgetCompactMode(string? monitorName, bool compact, string? screenSize = null)
    {
        WidgetCompactMode = compact;
        if (!string.IsNullOrWhiteSpace(monitorName))
        {
            WidgetCompactByMonitor[monitorName] = compact;
        }

        if (!string.IsNullOrWhiteSpace(screenSize))
        {
            WidgetCompactByScreenSize[screenSize] = compact;
        }
    }

    public void SetConfirmationSuppressed(string key, bool suppressed)
    {
        if (string.IsNullOrWhiteSpace(key)) return;

        if (suppressed)
        {
            SuppressedConfirmations.Add(key);
        }
        else
        {
            SuppressedConfirmations.Remove(key);
        }
    }

    public void RecordSearch(string query)
    {
        var normalized = query?.Trim();
        if (string.IsNullOrWhiteSpace(normalized)) return;

        RecentSearches ??= new();
        RecentSearches.RemoveAll(existing =>
            string.Equals(existing?.Trim(), normalized, StringComparison.OrdinalIgnoreCase));
        RecentSearches.Insert(0, normalized);

        if (RecentSearches.Count > MaxRecentSearches)
        {
            RecentSearches.RemoveRange(MaxRecentSearches, RecentSearches.Count - MaxRecentSearches);
        }
    }

    public void ClearSearchHistory()
    {
        RecentSearches ??= new();
        RecentSearches.Clear();
    }

    public void RecordTask(string command)
    {
        RecentTasks = NormalizeTaskHistory(new[] { command }.Concat(RecentTasks ?? new()));
    }

    public void RemoveTask(string command) => RecentTasks.RemoveAll(existing =>
        string.Equals(existing, command, StringComparison.Ordinal));

    public void ClearTaskHistory() => RecentTasks.Clear();

    private static List<string> NormalizeTaskHistory(IEnumerable<string>? commands) =>
        (commands ?? Enumerable.Empty<string>())
            .Where(command => !string.IsNullOrWhiteSpace(command) && command.Length <= 32767 &&
                command.IndexOfAny(['\0', '\r', '\n']) < 0)
            .Select(command => command.Trim())
            .Distinct(StringComparer.Ordinal)
            .Take(MaxRecentTasks)
            .ToList();

    private static string NormalizeSortColumn(string? column) =>
        !string.IsNullOrWhiteSpace(column) &&
        Array.Exists(SortableColumns, candidate => string.Equals(candidate, column, StringComparison.Ordinal))
            ? column
            : DefaultSortColumn;

    private static double NormalizeDimension(double value, double minimum, double fallback) =>
        double.IsFinite(value) ? Math.Max(value, minimum) : fallback;

    private static double NormalizeCoordinate(double value) =>
        double.IsFinite(value) ? value : 0;

    private static List<string> NormalizeSearchHistory(IEnumerable<string>? searches)
    {
        var normalized = new List<string>();
        foreach (var search in searches ?? Enumerable.Empty<string>())
        {
            var trimmed = search?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed) ||
                normalized.Any(existing => string.Equals(existing, trimmed, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            normalized.Add(trimmed);
            if (normalized.Count == MaxRecentSearches) break;
        }

        return normalized;
    }

    private static string CreateTemporaryPath(string directory) =>
        System.IO.Path.Combine(directory, $"settings.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp");

    private static void ReplaceAtomically(string temporaryPath)
    {
        if (File.Exists(SettingsPath))
        {
            File.Replace(temporaryPath, SettingsPath, null);
        }
        else
        {
            File.Move(temporaryPath, SettingsPath);
        }
    }
}
