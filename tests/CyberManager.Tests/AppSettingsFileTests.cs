using CyberManager.Common.Models;
using CyberManager.Common.Settings;
using Xunit;

namespace CyberManager.Tests;

// The settings path overrides are process-wide statics, so these tests join a
// collection that runs outside the parallel set, the same way StringsSequential
// does for the language statics.
[CollectionDefinition("SettingsFiles", DisableParallelization = true)]
public sealed class SettingsFilesSequential;

[Collection("SettingsFiles")]
public class AppSettingsFileTests : IDisposable
{
    private readonly string _root;
    private readonly string _legacyRoot;

    public AppSettingsFileTests()
    {
        _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cm-settings", Guid.NewGuid().ToString("N"));
        _legacyRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cm-settings-legacy", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        Directory.CreateDirectory(_legacyRoot);
        AppSettings.SettingsDirectoryOverride = _root;
        AppSettings.LegacySettingsDirectoryOverride = _legacyRoot;
    }

    public void Dispose()
    {
        AppSettings.SettingsDirectoryOverride = null;
        AppSettings.LegacySettingsDirectoryOverride = null;
        try { Directory.Delete(_root, true); } catch (IOException) { }
        try { Directory.Delete(_legacyRoot, true); } catch (IOException) { }
        GC.SuppressFinalize(this);
    }

    private string SettingsFile => System.IO.Path.Combine(_root, "settings.json");
    private string LegacyFile => System.IO.Path.Combine(_legacyRoot, "settings.json");

    [Theory]
    [InlineData(StartupEntryFilter.All)]
    [InlineData(StartupEntryFilter.Enabled)]
    [InlineData(StartupEntryFilter.Disabled)]
    [InlineData(StartupEntryFilter.Missing)]
    public void StartupFilterSurvivesReloadAndResetsToAll(StartupEntryFilter filter)
    {
        Assert.True(new AppSettings { StartupFilter = filter, RowFontSize = 16 }.TrySave());
        var loaded = AppSettings.Load();
        Assert.Equal(filter, loaded.StartupFilter);
        Assert.Equal(16, loaded.RowFontSize);
        loaded.ResetToDefaults();
        Assert.Equal(StartupEntryFilter.All, loaded.StartupFilter);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"StartupFilter\":99,\"RowFontSize\":16}")]
    [InlineData("{\"StartupFilter\":-1,\"RowFontSize\":16}")]
    public void MissingOrUnknownStartupFilterLoadsAsAll(string json)
    {
        File.WriteAllText(SettingsFile, json);
        var loaded = AppSettings.Load();
        Assert.Equal(StartupEntryFilter.All, loaded.StartupFilter);
        if (json != "{}") Assert.Equal(16, loaded.RowFontSize);
    }

    [Theory]
    [InlineData("""{"Theme":99,"CategoryFilter":99}""")]
    [InlineData("""{"Theme":-1,"CategoryFilter":-1}""")]
    public void UnknownThemeAndCategoryFilterLoadAsDefaults(string json)
    {
        File.WriteAllText(SettingsFile, json);
        var loaded = AppSettings.Load();
        Assert.Equal(AppTheme.CyberManager, loaded.Theme);
        Assert.Equal(ProcessCategoryFilter.All, loaded.CategoryFilter);
    }

    [Fact]
    public void TrySave_FailureAfterWritingTheTemporaryFileLeavesNoOrphan()
    {
        Directory.CreateDirectory(SettingsFile);
        Assert.False(new AppSettings().TrySave());
        Assert.Empty(Directory.GetFiles(_root, "settings.*.tmp"));
    }

    [Fact]
    public void CompactColumnVisibilityPersistsSeparatelyAndResetsToEmpty()
    {
        new AppSettings
        {
            HiddenProcessColumns = "Pid,UserName",
            HiddenCompactColumns = "CpuPercent,DiskBytesPerSecond"
        }.Save();
        var loaded = AppSettings.Load();
        Assert.Equal("Pid,UserName", loaded.HiddenProcessColumns);
        Assert.Equal("CpuPercent,DiskBytesPerSecond", loaded.HiddenCompactColumns);
        loaded.ResetToDefaults();
        Assert.Equal("", loaded.HiddenProcessColumns);
        Assert.Equal("", loaded.HiddenCompactColumns);
    }

    [Fact]
    public void LegacyColumnPreferencesKeepGpuColumnsHiddenWithoutResettingOtherColumns()
    {
        File.WriteAllText(SettingsFile, """{"HiddenProcessColumns":"Pid,UserName","SortColumn":"WorkingSetBytes","SortAscending":true}""");
        var settings = AppSettings.Load();
        Assert.False(settings.ShowGpuPercentColumn);
        Assert.False(settings.ShowGpuEngineColumn);
        Assert.Equal("Pid,UserName", settings.HiddenProcessColumns);
        Assert.Equal("WorkingSetBytes", settings.SortColumn);
        Assert.True(settings.SortAscending);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void GpuColumnVisibilityPersistsIndependently(bool percent, bool engine)
    {
        new AppSettings { ShowGpuPercentColumn = percent, ShowGpuEngineColumn = engine,
            HiddenProcessColumns = "Pid,UserName" }.Save();
        var loaded = AppSettings.Load();
        Assert.Equal(percent, loaded.ShowGpuPercentColumn);
        Assert.Equal(engine, loaded.ShowGpuEngineColumn);
        Assert.Equal("Pid,UserName", loaded.HiddenProcessColumns);
        loaded.ResetToDefaults();
        Assert.False(loaded.ShowGpuPercentColumn);
        Assert.False(loaded.ShowGpuEngineColumn);
    }

    [Theory]
    [InlineData("GpuPercent")]
    [InlineData("GpuEngineFormatted")]
    public void GpuSortingPersistsWhileColumnsAreEnabledAndResetsWhenAllAreHidden(string column)
    {
        var settings = new AppSettings { SortColumn = column, SortAscending = true, ShowGpuEngineColumn = true };
        settings.Save();
        var loaded = AppSettings.Load();
        Assert.Equal(column, loaded.SortColumn);
        Assert.True(loaded.SortAscending);
        loaded.ShowGpuEngineColumn = false;
        loaded.Save();
        var hidden = AppSettings.Load();
        Assert.Equal(AppSettings.DefaultSortColumn, hidden.SortColumn);
        Assert.False(hidden.SortAscending);
    }

    [Fact]
    public void WidgetMeterVisibilityPersistsAndAProfileWithNoMetersIsRepaired()
    {
        var settings = new AppSettings { WidgetShowCpu = false, WidgetShowRam = false, WidgetShowDisk = true, WidgetShowGpu = true };
        settings.Save();
        var loaded = AppSettings.Load();
        Assert.False(loaded.WidgetShowCpu);
        Assert.False(loaded.WidgetShowRam);
        Assert.True(loaded.WidgetShowDisk);
        Assert.True(loaded.WidgetShowGpu);

        File.WriteAllText(SettingsFile, """{"WidgetShowCpu":false,"WidgetShowRam":false,"WidgetShowDisk":false,"WidgetShowGpu":false}""");
        var repaired = AppSettings.Load();
        Assert.True(repaired.WidgetShowCpu);
        Assert.Equal(1, repaired.VisibleWidgetMetricCount);

        repaired.ResetToDefaults();
        Assert.True(repaired.WidgetShowCpu);
        Assert.True(repaired.WidgetShowRam);
        Assert.True(repaired.WidgetShowDisk);
        Assert.False(repaired.WidgetShowGpu);
    }

    [Fact]
    public void PinModesPersistSeparately()
    {
        var settings = new AppSettings { AlwaysOnTop = false, CompactAlwaysOnTop = true };
        settings.Save();
        var loaded = AppSettings.Load();
        Assert.False(loaded.ResolveAlwaysOnTop(false));
        Assert.True(loaded.ResolveAlwaysOnTop(true));
        loaded.ToggleAlwaysOnTop(true);
        loaded.Save();
        var reloaded = AppSettings.Load();
        Assert.False(reloaded.AlwaysOnTop);
        Assert.False(reloaded.CompactAlwaysOnTop);
    }

    [Fact]
    public void Load_CorruptProfile_QuarantinesItInsteadOfLettingTheNextSaveOverwriteIt()
    {
        const string garbage = "{ this is not json";
        File.WriteAllText(SettingsFile, garbage);

        var settings = AppSettings.Load();

        Assert.Equal(AppTheme.CyberManager, settings.Theme);
        Assert.False(File.Exists(SettingsFile), "the unreadable profile must not stay at the live path");
        var quarantined = Directory.GetFiles(_root, "settings.corrupt-*.json");
        Assert.Single(quarantined);
        Assert.Equal(garbage, File.ReadAllText(quarantined[0]));
    }

    [Fact]
    public void Load_CorruptLegacyProfile_QuarantinesTheLegacyFile()
    {
        File.WriteAllText(LegacyFile, "[]");

        var settings = AppSettings.Load();

        Assert.Equal(AppTheme.CyberManager, settings.Theme);
        Assert.False(File.Exists(LegacyFile));
        Assert.Single(Directory.GetFiles(_legacyRoot, "settings.corrupt-*.json"));
    }

    [Fact]
    public void Load_LegacyProfile_IsCopiedToThePerUserLocationAndStaysReadableWithoutIt()
    {
        // AccentTint is a string property on purpose: the enums serialize as numbers,
        // and a hand-written profile with a string enum would not parse.
        File.WriteAllText(LegacyFile, """{"AccentTint":"rose"}""");

        var settings = AppSettings.Load();

        Assert.Equal("rose", settings.AccentTint);
        Assert.True(File.Exists(SettingsFile), "the migrated copy must exist from the first load");
        // The legacy snapshot is kept, but the per-user file is now the source of truth:
        // removing the legacy one must not change what the next load sees.
        Assert.True(File.Exists(LegacyFile));
        File.Delete(LegacyFile);

        var reloaded = AppSettings.Load();
        Assert.Equal("rose", reloaded.AccentTint);
    }

    [Theory]
    [InlineData("{}", 100)]
    [InlineData("""{"colorIntensity":62}""", 60)]
    [InlineData("""{"colorIntensity":140}""", 100)]
    [InlineData("""{"colorIntensity":-10}""", 0)]
    [InlineData("""{"AccentIntensity":62}""", 60)]
    [InlineData("""{"colorIntensity":40,"AccentIntensity":80}""", 40)]
    public void ColorIntensityLoadsWithFivePointRoundingClampingAndLegacyMigration(string json, int expected)
    {
        File.WriteAllText(SettingsFile, json);
        Assert.Equal(expected, AppSettings.Load().ColorIntensity);
    }

    [Fact]
    public void ColorIntensityPersistsUnderTheSuiteKey()
    {
        var settings = new AppSettings { ColorIntensity = 40 };
        settings.Save();

        var json = File.ReadAllText(SettingsFile);
        Assert.Contains("\"colorIntensity\": 40", json);
        Assert.DoesNotContain("\"AccentIntensity\"", json);
    }

    [Fact]
    public void ResetToDefaults_RestoresThePreferencesThatWereMissingFromTheReset()
    {
        var settings = new AppSettings
        {
            AccentTint = "rose",
            ColorIntensity = 40,
            HighlightNewProcesses = false,
            CategoryFilter = ProcessCategoryFilter.Background,
            HiddenProcessColumns = "Pid,UserName",
            HiddenCompactColumns = "CpuPercent,DiskBytesPerSecond",
            HasSeenTrayPinTip = true
        };

        settings.ResetToDefaults();

        Assert.Equal("cyan", settings.AccentTint);
        Assert.Equal(100, settings.ColorIntensity);
        Assert.True(settings.HighlightNewProcesses);
        Assert.Equal(ProcessCategoryFilter.All, settings.CategoryFilter);
        Assert.Equal("", settings.HiddenProcessColumns);
        Assert.Equal("", settings.HiddenCompactColumns);
        Assert.False(settings.HasSeenTrayPinTip);
    }

    /// <summary>
    /// A throwaway profile must never repair the real autostart entry. The desktop
    /// E2E and the capture harness both depend on this flag, so a change that drops
    /// it would silently disable the user's startup entry on their own machine.
    /// </summary>
    [Fact]
    public void IsolatedProfileIsReportedOnlyWhileADirectoryIsOverridden()
    {
        // The fixture already points the profile at a temp folder.
        Assert.True(AppSettings.UsesIsolatedProfile);

        AppSettings.SettingsDirectoryOverride = null;
        try
        {
            Assert.False(AppSettings.UsesIsolatedProfile);
        }
        finally
        {
            AppSettings.SettingsDirectoryOverride = _root;
        }
    }

    [Theory]
    [InlineData("DiskBytesPerSecond")]
    [InlineData("DiskReadBytesPerSecond")]
    [InlineData("DiskWriteBytesPerSecond")]
    public void DiskSortColumn_PersistsAcrossLoads(string sortColumn)
    {
        var settings = new AppSettings { SortColumn = sortColumn, SortAscending = true };
        settings.Save();
        var loaded = AppSettings.Load();
        Assert.Equal(sortColumn, loaded.SortColumn);
        Assert.True(loaded.SortAscending);
    }

    [Fact]
    public void ConcurrentSaves_SerializeInsteadOfFightingOverTheSameFile()
    {
        var settings = new AppSettings { RowFontSize = 15 };

        var saves = Enumerable.Range(0, 2)
            .Select(_ => Task.Run(() => settings.TrySave()))
            .Concat(Enumerable.Range(0, 2).Select(_ => Task.Run(async () => await settings.SaveAsync())))
            .ToArray();

        Assert.All(saves, save => Assert.True(save.GetAwaiter().GetResult()));
        Assert.True(File.Exists(SettingsFile));

        var raw = File.ReadAllText(SettingsFile);
        var reloaded = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(raw);
        Assert.NotNull(reloaded);
        Assert.Equal(15, reloaded!.RowFontSize);
    }
}
