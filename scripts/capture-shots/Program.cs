using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.Core.Services;
using CyberManager.UI;
using CyberManager.UI.Controls;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using CyberManager.UI.Views;

using WApp = System.Windows.Application;
using WBrush = System.Windows.Media.Brush;
using WColor = System.Windows.Media.Color;
using WMenuItem = System.Windows.Controls.MenuItem;
using WMediaPath = System.Windows.Shapes.Path;
using WPath = System.IO.Path;

namespace CyberManagerCapture;

internal static class Program
{
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly string[] ValidLangs = ["en", "es"];

    [STAThread]
    private static int Main(string[] args)
    {
        var (langs, outDir) = ParseArgs(args);
        if (langs.Count == 0 || string.IsNullOrWhiteSpace(outDir))
        {
            Console.Error.WriteLine("Usage: cybermanager-capture --langs en,es --out <directory>");
            return 1;
        }

        Directory.CreateDirectory(outDir);
        var tempProfile = WPath.Combine(WPath.GetTempPath(), $"cybermanager-capture-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempProfile);

        try
        {
            Environment.SetEnvironmentVariable("CYBERMANAGER_SETTINGS_DIR", tempProfile);
            AppSettings.ApplyCaptureDirectoryFromEnvironment();

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadAppResources(app);

            var dummySingleInstance = new SingleInstance($"CyberManager_Capture_{Guid.NewGuid():N}");
            SetStaticProperty(typeof(CyberManager.UI.App), nameof(CyberManager.UI.App.SingleInstance), dummySingleInstance);

            foreach (var langCode in langs)
            {
                CaptureLanguage(langCode, outDir);
            }

            dummySingleInstance.Dispose();
            return 0;
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempProfile))
                {
                    Directory.Delete(tempProfile, recursive: true);
                }
            }
            catch (IOException)
            {
                // Best-effort cleanup of throwaway capture folder.
            }
            catch (UnauthorizedAccessException)
            {
                // Best-effort cleanup of throwaway capture folder.
            }
        }
    }

    private static (List<string> Langs, string OutDir) ParseArgs(string[] args)
    {
        var langs = new List<string>();
        var outDir = string.Empty;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--langs" && i + 1 < args.Length)
            {
                foreach (var part in args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var code = part.ToLowerInvariant();
                    if (ValidLangs.Contains(code, StringComparer.Ordinal))
                    {
                        langs.Add(code);
                    }
                }
            }
            else if (args[i] == "--out" && i + 1 < args.Length)
            {
                outDir = args[++i];
            }
        }

        if (langs.Count == 0)
        {
            langs.AddRange(ValidLangs);
        }

        return (langs, outDir);
    }

    private static void CaptureLanguage(string langCode, string outDir)
    {
        var isSpanish = string.Equals(langCode, "es", StringComparison.Ordinal);
        var targetLang = isSpanish ? Lang.Spanish : Lang.English;
        var culture = CultureInfo.GetCultureInfo(isSpanish ? "es-ES" : "en-US");

        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;

        var settings = CreateSettings(targetLang);
        SetStaticProperty(typeof(CyberManager.UI.App), nameof(CyberManager.UI.App.Settings), settings);
        Strings.Current = targetLang;
        ThemeManager.Apply(AppTheme.CyberManager, "cyan");

        AssertLanguage(targetLang, "init");

        var metrics = BuildMetricsSnapshot();
        var (cpuTotalHist, cpuKernelHist, cpuUserHist, ramPctHist, ramUsedGbHist, commitGbHist) = BuildSystemHistories(metrics);
        SeedSystemMetricsCollector(metrics, cpuTotalHist, cpuKernelHist, cpuUserHist, ramPctHist, ramUsedGbHist, commitGbHist);

        var diskSnapshot = BuildDiskSnapshot();
        var processes = BuildProcesses();
        var startupApps = BuildStartupApps(isSpanish);
        var services = BuildServices(isSpanish);

        SeedSyntheticProcessIcons(processes, startupApps);

        var win = new MainWindow
        {
            Left = -4000,
            Top = 40,
            Width = 1280,
            Height = 740,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowActivated = false
        };

        // Block live collection before Show() triggers OnLoaded/Activate().
        FreezeMainWindowPreShow(win, startupApps, services);

        win.Show();
        PumpUi(220);

        FreezeMainWindowTimers(win);
        ApplySeededProcessesAndMetrics(win, processes, metrics, cpuTotalHist, cpuKernelHist, ramPctHist, diskSnapshot);
        AssertLanguage(targetLang, "after MainWindow init");

        // 1. main (Default Dark)
        ThemeManager.Apply(AppTheme.CyberManager, "cyan");
        CallPrivateMethod(win, "ApplyTheme");
        ReapplyMainMetrics(win, metrics, cpuTotalHist, cpuKernelHist, ramPctHist, diskSnapshot);
        PumpUi(140);
        SaveWindowPng(win, WPath.Combine(outDir, $"main-{langCode}.png"));
        Console.WriteLine($"Saved main-{langCode}.png");

        // 2. main-light (Light)
        settings.Theme = AppTheme.Light;
        CallPrivateMethod(win, "ApplyTheme");
        ReapplyMainMetrics(win, metrics, cpuTotalHist, cpuKernelHist, ramPctHist, diskSnapshot);
        PumpUi(140);
        SaveWindowPng(win, WPath.Combine(outDir, $"main-light-{langCode}.png"));
        Console.WriteLine($"Saved main-light-{langCode}.png");

        // 3. main-gray (Gray)
        settings.Theme = AppTheme.Gray;
        CallPrivateMethod(win, "ApplyTheme");
        ReapplyMainMetrics(win, metrics, cpuTotalHist, cpuKernelHist, ramPctHist, diskSnapshot);
        PumpUi(140);
        SaveWindowPng(win, WPath.Combine(outDir, $"main-gray-{langCode}.png"));
        Console.WriteLine($"Saved main-gray-{langCode}.png");

        // Restore Default Dark for remaining views.
        settings.Theme = AppTheme.CyberManager;
        CallPrivateMethod(win, "ApplyTheme");
        ReapplyMainMetrics(win, metrics, cpuTotalHist, cpuKernelHist, ramPctHist, diskSnapshot);
        PumpUi(80);

        // 4. performance (Summary + GPU)
        win.SelectTab(MainTab.Performance, "Summary");
        PumpUi(100);
        var perfView = (PerformanceView)GetFieldValue(win, "PerformanceTabContent");
        perfView.UpdateMetrics();
        perfView.UpdateDiskMetrics(diskSnapshot);
        perfView.UpdateGpuMetrics(BuildGpuSnapshot());
        PumpUi(180);
        AssertLanguage(targetLang, "performance");
        SaveWindowPng(win, WPath.Combine(outDir, $"performance-{langCode}.png"));
        Console.WriteLine($"Saved performance-{langCode}.png");

        // 5. disks (Performance -> Disks)
        perfView.SelectSubTab("Disks");
        perfView.UpdateDiskMetrics(diskSnapshot);
        System.Windows.Input.Keyboard.ClearFocus();
        PumpUi(160);
        AssertLanguage(targetLang, "disks");
        SaveWindowPng(win, WPath.Combine(outDir, $"disks-{langCode}.png"));
        Console.WriteLine($"Saved disks-{langCode}.png");

        // 6. startup
        win.SelectTab(MainTab.Startup);
        PumpUi(220);
        var startupView = (StartupView)GetFieldValue(win, "StartupTabContent");
        CallPrivateMethod(startupView, "ApplyEntries", startupApps);
        var startupStatus = (TextBlock)GetFieldValue(startupView, "StatusText");
        startupStatus.Text = string.Empty;
        var startupGrid = (DataGrid)GetFieldValue(startupView, "StartupGrid");
        if (startupGrid.Items.Count > 0)
        {
            startupGrid.SelectedIndex = 0;
        }
        System.Windows.Input.Keyboard.ClearFocus();
        PumpUi(120);
        AssertLanguage(targetLang, "startup");
        SaveWindowPng(win, WPath.Combine(outDir, $"startup-{langCode}.png"));
        Console.WriteLine($"Saved startup-{langCode}.png");

        // 7. services
        win.SelectTab(MainTab.Services);
        var servicesView = (ServicesView)GetFieldValue(win, "ServicesTabContent");
        SetFieldValue(servicesView, "_source", services);
        var svcGen = (int)GetFieldValue(servicesView, "_sampleGeneration") + 1;
        SetFieldValue(servicesView, "_sampleGeneration", svcGen);
        PopulateServicesDirectly(servicesView, services);
        var servicesGrid = (DataGrid)GetFieldValue(servicesView, "ServicesGrid");

        if (servicesGrid.Items.Count > 0)
        {
            servicesGrid.SelectedIndex = 0;
            PumpUi(80);
            PopulateSelectedServiceDetails(servicesView, services);
            PumpUi(80);
        }
        System.Windows.Input.Keyboard.ClearFocus();
        AssertLanguage(targetLang, "services");
        SaveWindowPng(win, WPath.Combine(outDir, $"services-{langCode}.png"));
        Console.WriteLine($"Saved services-{langCode}.png ({servicesGrid.Items.Count} rows)");

        // 8. settings (taller than the working views so the whole Appearance card,
        // including the accent intensity row, and the brand footer fit on screen).
        win.SelectTab(MainTab.Settings);
        win.Height = 830;
        PumpUi(180);
        var settingsView = (SettingsView)GetFieldValue(win, "SettingsTabContent");
        var settingsSlider = (Slider?)settingsView.FindName("AccentIntensitySlider")
            ?? throw new InvalidOperationException("Capture assertion failed: the accent intensity slider is missing.");
        var settingsSwatches = (StackPanel?)settingsView.FindName("TintSwatchHost")
            ?? throw new InvalidOperationException("Capture assertion failed: the tint swatch row is missing.");
        var settingsFooter = (Button?)settingsView.FindName("FooterAboutButton")
            ?? throw new InvalidOperationException("Capture assertion failed: the Settings brand footer is missing.");
        var settingsTitle = (TextBlock?)settingsView.FindName("IntensityTitleLbl")
            ?? throw new InvalidOperationException("Capture assertion failed: the accent intensity title is missing.");
        if (settingsTitle.Text != Strings.T("AccentIntensityLabel"))
            throw new InvalidOperationException($"Capture assertion failed: settings intensity title is '{settingsTitle.Text}'.");
        if (settingsSwatches.Children.Count != AccentTints.All.Length)
            throw new InvalidOperationException("Capture assertion failed: Settings must show all ten accent swatches.");
        var selectedSwatch = settingsSwatches.Children.OfType<TintSwatchControl>().SingleOrDefault(s => s.IsChecked == true)
            ?? throw new InvalidOperationException("Capture assertion failed: no selected accent swatch was found.");
        var checkVisible = (bool)(typeof(TintSwatchControl).GetProperty("IsCheckVisible", AnyInstance)?.GetValue(selectedSwatch) ?? false);
        if (!checkVisible)
            throw new InvalidOperationException("Capture assertion failed: the selected swatch must show its centered check.");
        Rect Bounds(FrameworkElement element) =>
            element.TransformToAncestor(win).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        var footerBounds = Bounds(settingsFooter);
        var sliderBounds = Bounds(settingsSlider);
        var hostBounds = Bounds(settingsSwatches);
        if (sliderBounds.Bottom > footerBounds.Top - 4)
            throw new InvalidOperationException(
                $"Capture assertion failed: the accent intensity slider ({sliderBounds.Bottom:F0}) is clipped by the footer ({footerBounds.Top:F0}).");
        if (hostBounds.Top < 0 || sliderBounds.Top < 0)
            throw new InvalidOperationException("Capture assertion failed: the accent controls are outside the window.");
        if (footerBounds.Width < settingsView.ActualWidth - 1)
            throw new InvalidOperationException(
                $"Capture assertion failed: the brand footer ({footerBounds.Width:F0}) does not span Settings ({settingsView.ActualWidth:F0}).");
        AssertLanguage(targetLang, "settings");
        SaveWindowPng(win, WPath.Combine(outDir, $"settings-{langCode}.png"));
        Console.WriteLine($"Saved settings-{langCode}.png");

        // 9. compact
        CallPrivateMethod(win, "ApplyViewMode", true, false);
        win.Width = 820;
        win.Height = 540;
        ReapplyMainMetrics(win, metrics, cpuTotalHist, cpuKernelHist, ramPctHist, diskSnapshot);
        CallPrivateMethod(win, "ApplySortingAndFilter");
        var compactView = (CompactProcessView)GetFieldValue(win, "CompactView");
        compactView.SetLoading(false);
        PumpUi(180);
        // Showing the window started the real disk probe, which reports an idle machine and
        // dims the footer lamp. Stop it, let the last reading land, then light the lamp the way
        // the seeded rates describe.
        CallPrivateMethod(win, "StopDiskActivitySampling");
        PumpUi(60);
        compactView.SetDiskActivity(new DiskActivityReading(true, true, true));
        AssertLanguage(targetLang, "compact");
        SaveWindowPng(win, WPath.Combine(outDir, $"compact-{langCode}.png"));
        Console.WriteLine($"Saved compact-{langCode}.png");

        // 10. alerts (3 real ShowResourceAlerts cards: Default, Gray, Light)
        CaptureResourceAlerts(win, isSpanish, WPath.Combine(outDir, $"alerts-{langCode}.png"));
        Console.WriteLine($"Saved alerts-{langCode}.png");

        SetFieldValue(win, "_isExplicitExit", true);
        win.Close();
        PumpUi(60);

        // 11. shortcuts (transparent Pbgra32)
        ThemeManager.Apply(AppTheme.CyberManager, "cyan");
        AssertLanguage(targetLang, "shortcuts");
        CaptureShortcuts(settings, WPath.Combine(outDir, $"shortcuts-{langCode}.png"));
        Console.WriteLine($"Saved shortcuts-{langCode}.png");

        // 11b. onboarding (wiki illustration, transparent Pbgra32)
        AssertLanguage(targetLang, "onboarding");
        CaptureOnboarding(targetLang, WPath.Combine(outDir, $"onboarding-{langCode}.png"));
        Console.WriteLine($"Saved onboarding-{langCode}.png");

        // 12. widget (9-card showcase: Expanded/Compact/Minimal x Default/Gray/Light)
        CaptureWidgetShowcase(settings, metrics, cpuTotalHist, cpuKernelHist, ramPctHist, diskSnapshot,
            WPath.Combine(outDir, $"widget-{langCode}.png"));
        Console.WriteLine($"Saved widget-{langCode}.png");

        // 13. tray (left main card without Dev badge + right Help submenu)
        ThemeManager.Apply(AppTheme.CyberManager, "cyan");
        AssertLanguage(targetLang, "tray");
        CaptureTrayMenu(WPath.Combine(outDir, $"tray-{langCode}.png"));
        Console.WriteLine($"Saved tray-{langCode}.png");
    }

    private static AppSettings CreateSettings(Lang lang) => new()
    {
        Language = lang,
        Theme = AppTheme.CyberManager,
        AccentTint = "cyan",
        RefreshIntervalMs = 800,
        GroupProcesses = true,
        RowFontSize = 13,
        OnboardingCompleted = true,
        HasSeenTrayPinTip = true,
        AutoCheckForUpdates = false,
        ShowSuiteRecommendations = true,
        MainWindowWidth = 1280,
        MainWindowHeight = 740,
        MainWindowBoundsSaved = false,
        CompactWindowWidth = 820,
        CompactWindowHeight = 540,
        CompactWindowBoundsSaved = false,
        CompactMode = false,
        WidgetVisible = false,
        WidgetAlwaysOnTop = true,
        StartMinimized = false,
        MinimizeToTrayOnClose = false,
        MinimizeToTrayOnMinimize = false,
        ShowGpuPercentColumn = false,
        ShowGpuEngineColumn = false,
        CategoryFilter = ProcessCategoryFilter.All,
        StartupFilter = StartupEntryFilter.All,
        SortColumn = "CpuPercent",
        SortAscending = false
    };

    private static void AssertLanguage(Lang expected, string stage)
    {
        if (Strings.Current != expected)
        {
            throw new InvalidOperationException($"Language drift at {stage}: expected {expected}, got {Strings.Current}.");
        }
    }

    private static void FreezeMainWindowPreShow(
        MainWindow win,
        IReadOnlyList<StartupAppInfo> startupApps,
        SeededWindowsServiceSource services)
    {
        SetFieldValue(win, "_refreshInFlight", 1);
        SetFieldValue(win, "_diskRefreshInFlight", 1);
        SetFieldValue(win, "_gpuInFlight", 1);

        var startupView = (StartupView)GetFieldValue(win, "StartupTabContent");
        SetFieldValue(startupView, "_collectStartupApps", (Func<IReadOnlyList<StartupAppInfo>>)(() => startupApps));
        SetFieldValue(startupView, "_getLastRemoval", (Func<StartupRemovalUndo?>)(() => null));

        var servicesView = (ServicesView)GetFieldValue(win, "ServicesTabContent");
        CallPrivateMethod(servicesView, "ConfigureMeasurement", false);
        SetFieldValue(servicesView, "_source", services);
        var svcTimer = (DispatcherTimer)GetFieldValue(servicesView, "_timer");
        svcTimer.Stop();
    }

    private static void FreezeMainWindowTimers(MainWindow win)
    {
        string[] timerFields =
        [
            "_timer", "_diskTimer", "_diskActivityTimer", "_gpuTimer", "_alertTimer",
            "_settingsSaveTimer", "_searchDebounceTimer", "_searchHistoryTimer"
        ];
        foreach (var field in timerFields)
        {
            if (TryGetFieldValue(win, field) is DispatcherTimer timer)
            {
                timer.Stop();
            }
        }

        if (TryGetFieldValue(win, "_trayPinTipTimer") is DispatcherTimer pinTimer)
        {
            pinTimer.Stop();
        }

        var servicesView = (ServicesView)GetFieldValue(win, "ServicesTabContent");
        if (TryGetFieldValue(servicesView, "_timer") is DispatcherTimer svcTimer)
        {
            svcTimer.Stop();
        }

        SetFieldValue(win, "_refreshInFlight", 1);
        SetFieldValue(win, "_diskRefreshInFlight", 1);
        SetFieldValue(win, "_gpuInFlight", 1);
    }

    private static void ApplySeededProcessesAndMetrics(
        MainWindow win,
        List<ProcessInfo> processes,
        SystemMetricsSnapshot metrics,
        float[] cpuTotalHist,
        float[] cpuKernelHist,
        float[] ramPctHist,
        DiskTelemetrySnapshot diskSnapshot)
    {
        SetFieldValue(win, "_hasLoadedOnce", true);
        SetFieldValue(win, "_lastLoadError", null);
        SetFieldValue(win, "_all", processes);
        SetFieldValue(win, "_lastCpuPercent", metrics.CpuTotalPercent);
        SetFieldValue(win, "_lastRamPercent", metrics.MemoryLoadPercent);
        SetFieldValue(win, "_lastUsedRamGb", metrics.UsedRamGb);
        SetFieldValue(win, "_lastTotalRamGb", metrics.TotalRamGb);
        SetFieldValue(win, "_lastCpuModel", metrics.CpuModelName);

        CallPrivateMethod(win, "SetListLoading", false);
        CallPrivateMethod(win, "UpdateCategoryChips");
        CallPrivateMethod(win, "ApplySortingAndFilter");
        ReapplyMainMetrics(win, metrics, cpuTotalHist, cpuKernelHist, ramPctHist, diskSnapshot);

        var grid = (DataGrid)GetFieldValue(win, "ProcGrid");
        grid.UnselectAll();
    }

    private static void ReapplyMainMetrics(
        MainWindow win,
        SystemMetricsSnapshot metrics,
        float[] cpuTotalHist,
        float[] cpuKernelHist,
        float[] ramPctHist,
        DiskTelemetrySnapshot diskSnapshot)
    {
        var interval = TimeSpan.FromMilliseconds(800);
        var hwOverview = (HardwareOverview)GetFieldValue(win, "ProcessHardwareOverview");
        hwOverview.UpdateMetrics(metrics);

        var cpuSpark = (SparklineControl)GetFieldValue(win, "CpuSparkline");
        cpuSpark.UpdateHistory(cpuTotalHist, cpuKernelHist, metrics, interval);
        var cpuText = (TextBlock)GetFieldValue(win, "CpuSparklineText");
        cpuText.Text = $"{metrics.CpuTotalPercent:F1}%";

        var ramSpark = (SparklineControl)GetFieldValue(win, "RamSparkline");
        ramSpark.UpdateHistory(ramPctHist, null, metrics, interval);
        var ramText = (TextBlock)GetFieldValue(win, "RamSparklineText");
        ramText.Text = $"{metrics.MemoryLoadPercent:F1}%";

        var compactView = (CompactProcessView)GetFieldValue(win, "CompactView");
        compactView.SetSystemMetrics(
            metrics.CpuTotalPercent,
            metrics.MemoryLoadPercent,
            metrics.UsedRamGb,
            metrics.CpuModelName,
            metrics.TotalRamGb);

        CallPrivateMethod(win, "ApplyDiskMetrics", diskSnapshot);
        // The lamps follow the fast probe, which the frozen capture host never runs; seed the
        // full card and compact header lamps in the reading-and-writing colour the seeded rates
        // describe.
        var diskCard = (DiskMetricDisplay)GetFieldValue(win, "DiskMetricCard");
        diskCard.SetActivity(new DiskActivityReading(true, true, true));
        compactView.SetDiskActivity(new DiskActivityReading(true, true, true));
    }

    private static SystemMetricsSnapshot BuildMetricsSnapshot()
    {
        const long gib = 1024L * 1024 * 1024;
        const long mib = 1024L * 1024;
        var totalRam = 32L * gib;
        var usedRam = (long)(14.8 * gib);
        return new SystemMetricsSnapshot
        {
            CpuTotalPercent = 28.4,
            CpuKernelPercent = 6.2,
            CpuUserPercent = 22.2,
            TotalPhysicalBytes = totalRam,
            UsedPhysicalBytes = usedRam,
            AvailablePhysicalBytes = totalRam - usedRam,
            MemoryLoadPercent = 46.2,
            CommitTotalBytes = (long)(18.4 * gib),
            CommitLimitBytes = 40L * gib,
            CommitPeakBytes = (long)(21.2 * gib),
            PagedPoolBytes = 640L * mib,
            NonPagedPoolBytes = 312L * mib,
            SystemCacheBytes = (long)(4.2 * gib),
            HandleCount = 118420,
            ThreadCount = 3284,
            ProcessCount = 186,
            PhysicalCores = 8,
            LogicalProcessors = 16,
            Sockets = 1,
            CpuModelName = "AMD Ryzen 7 7800X3D 8-Core Processor"
        };
    }

    private static (
        float[] CpuTotal,
        float[] CpuKernel,
        float[] CpuUser,
        float[] RamPct,
        float[] RamUsedGb,
        float[] CommitGb) BuildSystemHistories(SystemMetricsSnapshot latest)
    {
        const int count = 60;
        var cpuTotal = new float[count];
        var cpuKernel = new float[count];
        var cpuUser = new float[count];
        var ramPct = new float[count];
        var ramUsed = new float[count];
        var commitGb = new float[count];

        for (var i = 0; i < count; i++)
        {
            var t = i / (double)(count - 1);
            var wave = Math.Sin(t * Math.PI * 5.2) * 8.5
                + Math.Sin(t * Math.PI * 11.4 + 0.6) * 4.2
                + Math.Cos(t * Math.PI * 2.1) * 5.0;
            var total = i == count - 1 ? latest.CpuTotalPercent : Math.Clamp(29.0 + wave, 11.0, 62.0);
            var kernel = i == count - 1 ? latest.CpuKernelPercent : Math.Clamp(5.6 + Math.Sin(t * Math.PI * 7.0 + 0.4) * 2.1 + total * 0.08, 2.5, 16.0);
            cpuTotal[i] = (float)total;
            cpuKernel[i] = (float)Math.Min(kernel, total);
            cpuUser[i] = (float)Math.Max(0, total - cpuKernel[i]);

            var memWave = Math.Sin(t * Math.PI * 3.0 - 0.5) * 3.8 + Math.Cos(t * Math.PI * 6.5) * 1.4;
            var pct = i == count - 1 ? latest.MemoryLoadPercent : Math.Clamp(44.5 + memWave, 36.0, 56.0);
            ramPct[i] = (float)pct;
            ramUsed[i] = (float)(latest.TotalRamGb * pct / 100.0);
            commitGb[i] = (float)(i == count - 1 ? latest.CommitTotalGb : Math.Clamp(17.8 + memWave * 0.45 + 0.6, 14.0, 24.0));
        }

        return (cpuTotal, cpuKernel, cpuUser, ramPct, ramUsed, commitGb);
    }

    private static void SeedSystemMetricsCollector(
        SystemMetricsSnapshot latest,
        float[] cpuTotal,
        float[] cpuKernel,
        float[] cpuUser,
        float[] ramPct,
        float[] ramUsed,
        float[] commitGb)
    {
        var collector = SystemMetricsCollector.Instance;
        SetPropertyValue(collector, nameof(SystemMetricsCollector.Latest), latest);
        CopyIntoArrayField(collector, "_cpuTotalHistory", cpuTotal);
        CopyIntoArrayField(collector, "_cpuKernelHistory", cpuKernel);
        CopyIntoArrayField(collector, "_cpuUserHistory", cpuUser);
        CopyIntoArrayField(collector, "_ramPercentHistory", ramPct);
        CopyIntoArrayField(collector, "_ramUsedGbHistory", ramUsed);
        CopyIntoArrayField(collector, "_commitGbHistory", commitGb);
        SetFieldValue(collector, "_historyCount", 60);
        SetFieldValue(collector, "_historyHead", 0);
        SetFieldValue(collector, "_cpuModelName", latest.CpuModelName);
        SetFieldValue(collector, "_physicalCores", latest.PhysicalCores);
        SetFieldValue(collector, "_sockets", latest.Sockets);
        SetFieldValue(collector, "_hasCpuReading", true);
    }

    private static DiskTelemetrySnapshot BuildDiskSnapshot()
    {
        const int count = DiskMetricsCollector.HistoryCapacity;
        var active0 = new float[count];
        var read0 = new float[count];
        var write0 = new float[count];
        var active1 = new float[count];
        var read1 = new float[count];
        var write1 = new float[count];
        var activeAll = new float[count];
        var readAll = new float[count];
        var writeAll = new float[count];

        for (var i = 0; i < count; i++)
        {
            var t = i / (double)(count - 1);
            var burst0 = Math.Exp(-Math.Pow((t - 0.30) / 0.08, 2)) * 28.0
                + Math.Exp(-Math.Pow((t - 0.72) / 0.09, 2)) * 32.0;
            var rawA0 = Math.Clamp(16.0 + Math.Sin(t * Math.PI * 8.0) * 6.5 + burst0, 4.0, 82.0);
            var rawR0 = Math.Clamp(85.0 + Math.Sin(t * Math.PI * 6.2 + 0.3) * 32.0 + burst0 * 4.2, 12.0, 320.0) * 1_000_000.0;
            var rawW0 = Math.Clamp(42.0 + Math.Cos(t * Math.PI * 9.0) * 18.0 + burst0 * 1.9, 6.0, 165.0) * 1_000_000.0;

            var burst1 = Math.Exp(-Math.Pow((t - 0.48) / 0.09, 2)) * 22.0;
            var rawA1 = Math.Clamp(11.0 + Math.Cos(t * Math.PI * 5.6) * 4.5 + burst1, 2.0, 56.0);
            var rawR1 = Math.Clamp(42.0 + Math.Sin(t * Math.PI * 4.8 + 1.1) * 18.0 + burst1 * 2.8, 5.0, 180.0) * 1_000_000.0;
            var rawW1 = Math.Clamp(22.0 + Math.Cos(t * Math.PI * 7.2 + 0.5) * 10.0 + burst1 * 1.4, 3.0, 95.0) * 1_000_000.0;

            // Smoothly ease the tail into the exact displayed snapshot values so there is no end kink.
            var ease = t > 0.85 ? (t - 0.85) / 0.15 : 0.0;
            ease = ease * ease * (3.0 - 2.0 * ease);
            var a0 = rawA0 * (1.0 - ease) + 29.4 * ease;
            var r0 = rawR0 * (1.0 - ease) + 142_800_000.0 * ease;
            var w0 = rawW0 * (1.0 - ease) + 68_400_000.0 * ease;
            var a1 = rawA1 * (1.0 - ease) + 18.2 * ease;
            var r1 = rawR1 * (1.0 - ease) + 58_600_000.0 * ease;
            var w1 = rawW1 * (1.0 - ease) + 31_200_000.0 * ease;

            active0[i] = (float)a0;
            read0[i] = (float)r0;
            write0[i] = (float)w0;
            active1[i] = (float)a1;
            read1[i] = (float)r1;
            write1[i] = (float)w1;
            activeAll[i] = (float)((a0 + a1) * 0.5);
            readAll[i] = (float)(r0 + r1);
            writeAll[i] = (float)(w0 + w1);
        }

        var disk0 = new DiskMetrics
        {
            Id = "0",
            VolumeNames = "C:",
            ActivePercent = 29.4,
            ReadBytesPerSecond = 142_800_000,
            WriteBytesPerSecond = 68_400_000,
            TransfersPerSecond = 412,
            ResponseMilliseconds = 0.42,
            QueueLength = 1.18,
            TotalReadBytes = 18_400_000_000L,
            TotalWrittenBytes = 9_200_000_000L,
            ActiveHistory = active0,
            ReadHistory = read0,
            WriteHistory = write0
        };

        var disk1 = new DiskMetrics
        {
            Id = "1",
            VolumeNames = "D:",
            ActivePercent = 18.2,
            ReadBytesPerSecond = 58_600_000,
            WriteBytesPerSecond = 31_200_000,
            TransfersPerSecond = 186,
            ResponseMilliseconds = 0.38,
            QueueLength = 0.54,
            TotalReadBytes = 6_800_000_000L,
            TotalWrittenBytes = 3_400_000_000L,
            ActiveHistory = active1,
            ReadHistory = read1,
            WriteHistory = write1
        };

        var combined = new DiskMetrics
        {
            Id = string.Empty,
            VolumeNames = string.Empty,
            ActivePercent = 23.8,
            ReadBytesPerSecond = 201_400_000,
            WriteBytesPerSecond = 99_600_000,
            TransfersPerSecond = 598,
            ResponseMilliseconds = 0.41,
            QueueLength = 1.72,
            TotalReadBytes = 25_200_000_000L,
            TotalWrittenBytes = 12_600_000_000L,
            ActiveHistory = activeAll,
            ReadHistory = readAll,
            WriteHistory = writeAll
        };

        return new DiskTelemetrySnapshot
        {
            Status = DiskMetricsStatus.Ready,
            TotalCapacityBytes = 2_000_398_934_016L,
            Disks = [disk0, disk1],
            Combined = combined
        };
    }

    private static GpuTelemetrySnapshot BuildGpuSnapshot()
    {
        const ulong gib = 1024UL * 1024 * 1024;
        const string luid = "0x00000000_0x00010F4A";
        var engines = new Dictionary<GpuEngineId, double>
        {
            [new GpuEngineId(luid, 0, 0, "3D")] = 38.4,
            [new GpuEngineId(luid, 0, 1, "Copy")] = 6.2,
            [new GpuEngineId(luid, 0, 2, "VideoDecode")] = 11.8
        };

        var adapter = new GpuAdapterMeasurement(luid, 0, new GpuUsage(engines))
        {
            Hardware = new GpuHardwareInfo(0x00010F4AUL, "NVIDIA GeForce RTX 4070", 12UL * gib, IsSoftware: false),
            DedicatedVideoMemoryUsedBytes = (ulong)(3.84 * gib)
        };

        return new GpuTelemetrySnapshot(
            GpuMetricsStatus.Ready,
            Stopwatch.GetTimestamp(),
            new Dictionary<int, GpuProcessMeasurement>(),
            EngineInstances: 3)
        {
            Adapters = [adapter]
        };
    }

    private static List<ProcessInfo> BuildProcesses()
    {
        const long mib = 1024L * 1024;
        const string user = @"WORKSTATION\Studio";
        const string system = @"NT AUTHORITY\SYSTEM";
        var startBase = DateTime.Now.AddHours(-3);

        ProcessInfo P(
            int pid,
            string name,
            string friendly,
            string exePath,
            double cpu,
            long memMb,
            int threads,
            string owner = user,
            ProcessPriorityClass priority = ProcessPriorityClass.Normal,
            string title = "",
            double diskMb = 0) => new()
            {
                Pid = pid,
                ParentPid = 1000,
                Name = name,
                FriendlyName = friendly,
                ExePath = exePath,
                UserName = owner,
                Status = "Running",
                CpuPercent = cpu,
                WorkingSetBytes = memMb * mib,
                PrivateBytes = (long)(memMb * 0.85) * mib,
                // Half read and half write so the compact Disk column shows the combined rate.
                DiskReadBytesPerSecond = diskMb * 500_000,
                DiskWriteBytesPerSecond = diskMb * 500_000,
                ThreadCount = threads,
                StartTime = startBase.AddMinutes(pid % 90),
                Priority = priority,
                MainWindowTitle = title
            };

        return
        [
            P(4120, "blender.exe", "Blender", @"C:\Apps\Blender\blender.exe", 9.4, 2410, 48, title: "studio-scene.blend", diskMb: 38.4),
            P(5284, "firefox.exe", "Firefox", @"C:\Program Files\Mozilla Firefox\firefox.exe", 3.1, 780, 56, title: "CyberGems — Documentation", diskMb: 2.8),
            P(5312, "firefox.exe", "Firefox", @"C:\Program Files\Mozilla Firefox\firefox.exe", 1.8, 520, 32, diskMb: 0.6),
            P(5348, "firefox.exe", "Firefox", @"C:\Program Files\Mozilla Firefox\firefox.exe", 1.2, 410, 28),
            P(5390, "firefox.exe", "Firefox", @"C:\Program Files\Mozilla Firefox\firefox.exe", 0.7, 295, 22),
            P(5416, "firefox.exe", "Firefox", @"C:\Program Files\Mozilla Firefox\firefox.exe", 0.4, 212, 18),
            P(5462, "firefox.exe", "Firefox", @"C:\Program Files\Mozilla Firefox\firefox.exe", 0.2, 168, 16),
            P(6210, "Code.exe", "Visual Studio Code", @"C:\Apps\VSCode\Code.exe", 1.9, 540, 38, title: "capture-config.json", diskMb: 1.1),
            P(6244, "Code.exe", "Visual Studio Code", @"C:\Apps\VSCode\Code.exe", 1.1, 392, 26),
            P(6288, "Code.exe", "Visual Studio Code", @"C:\Apps\VSCode\Code.exe", 0.6, 264, 18),
            P(6312, "Code.exe", "Visual Studio Code", @"C:\Apps\VSCode\Code.exe", 0.3, 188, 14),
            P(7104, "obs64.exe", "OBS Studio", @"C:\Program Files\obs-studio\bin\64bit\obs64.exe", 2.8, 612, 42, priority: ProcessPriorityClass.AboveNormal, title: "OBS Studio", diskMb: 12.4),
            P(7480, "DockerDesktop.exe", "Docker Desktop", @"C:\Program Files\Docker\Docker\DockerDesktop.exe", 1.6, 892, 36, title: "Docker Desktop", diskMb: 4.8),
            P(8020, "CyberViewer.exe", "CyberViewer", @"C:\Apps\CyberGems\CyberViewer.exe", 0.9, 284, 18, title: "CyberViewer"),
            P(8116, "CyberSnap.exe", "CyberSnap", @"C:\Apps\CyberGems\CyberSnap.exe", 0.5, 196, 16, title: "CyberSnap"),
            P(8204, "CyberNotes.exe", "CyberNotes", @"C:\Apps\CyberGems\CyberNotes.exe", 0.4, 164, 14, title: "CyberNotes"),
            P(8312, "CyberFeeds.exe", "CyberFeeds", @"C:\Apps\CyberGems\CyberFeeds.exe", 0.3, 148, 12, title: "CyberFeeds"),
            P(8420, "CyberWall.exe", "CyberWall", @"C:\Apps\CyberGems\CyberWall.exe", 0.3, 118, 14, priority: ProcessPriorityClass.AboveNormal),
            P(8518, "CyberPaste.exe", "CyberPaste", @"C:\Apps\CyberGems\CyberPaste.exe", 0.2, 96, 10),
            P(8604, "CyberClock.exe", "CyberClock", @"C:\Apps\CyberGems\CyberClock.exe", 0.1, 74, 8),
            P(9012, "Spotify.exe", "Spotify", @"C:\Apps\Spotify\Spotify.exe", 0.6, 318, 28, title: "Spotify"),
            P(9180, "WindowsTerminal.exe", "Windows Terminal", @"C:\Program Files\WindowsApps\WindowsTerminal\WindowsTerminal.exe", 0.2, 132, 16, title: "PowerShell"),
            P(3412, "explorer.exe", "Windows Explorer", @"C:\Windows\explorer.exe", 0.5, 248, 44, title: "Program Manager"),
            P(1420, "dwm.exe", "Desktop Window Manager", @"C:\Windows\System32\dwm.exe", 0.8, 186, 22, system, ProcessPriorityClass.High),
            P(1124, "svchost.exe", "Service Host: Local Service", @"C:\Windows\System32\svchost.exe", 0.2, 92, 18, system),
            P(1188, "svchost.exe", "Service Host: Network Service", @"C:\Windows\System32\svchost.exe", 0.1, 78, 14, system),
            P(1240, "svchost.exe", "Service Host: Audio Endpoint", @"C:\Windows\System32\svchost.exe", 0.1, 64, 12, system)
        ];
    }

    private static List<StartupAppInfo> BuildStartupApps(bool isSpanish) =>
    [
        new("CyberManager", "CyberGems", @"""C:\Apps\CyberGems\CyberManager.exe"" --minimized", StartupEntrySource.RegistryUser, true, "Run", "CyberManager"),
        new("CyberSnap", "CyberGems", @"""C:\Apps\CyberGems\CyberSnap.exe"" --tray", StartupEntrySource.RegistryUser, true, "Run", "CyberSnap"),
        new("CyberWall", "CyberGems", @"""C:\Apps\CyberGems\CyberWall.exe"" --minimized", StartupEntrySource.RegistryMachine, true, "Run", "CyberWall"),
        new("CyberPaste", "CyberGems", @"""C:\Apps\CyberGems\CyberPaste.exe"" --silent", StartupEntrySource.RegistryUser, true, "Run", "CyberPaste"),
        new("CyberNotes", "CyberGems", @"""C:\Apps\CyberGems\CyberNotes.exe"" --background", StartupEntrySource.StartupFolderUser, true, "StartupFolder", "CyberNotes.lnk"),
        new("CyberClock", "CyberGems", @"""C:\Apps\CyberGems\CyberClock.exe"" --widget", StartupEntrySource.RegistryUser, true, "Run", "CyberClock"),
        new(isSpanish ? "Notificación de seguridad de Windows" : "Windows Security Notification", "Microsoft Corporation", @"C:\Windows\System32\SecurityHealthSystray.exe", StartupEntrySource.RegistryMachine, true, "Run", "SecurityHealth"),
        new("NVIDIA App", "NVIDIA Corporation", @"""C:\Program Files\NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe"" -tray", StartupEntrySource.RegistryMachine, true, "Run", "NVIDIAApp"),
        new("Realtek HD Audio Manager", "Realtek Semiconductor Corp.", @"""C:\Program Files\Realtek\Audio\HDA\RtkAudUService64.exe"" -background", StartupEntrySource.RegistryMachine, true, "Run", "RtkAudUService"),
        new("OneDrive", "Microsoft Corporation", @"""C:\Program Files\Microsoft OneDrive\OneDrive.exe"" /background", StartupEntrySource.RegistryUser, false, "Run", "OneDrive"),
        new("Steam Client Bootstrapper", "Valve Corporation", @"""C:\Program Files (x86)\Steam\steam.exe"" -silent", StartupEntrySource.RegistryMachine32, false, "Run32", "Steam"),
        new(isSpanish ? "Comprobador de actualizaciones" : "Update Checker", "Audio Utility Lab", @"""C:\Apps\AudioLab\Updater.exe"" --auto", StartupEntrySource.StartupFolderCommon, false, "StartupFolderCommon", "AudioLabUpdater.lnk")
    ];

    private static SeededWindowsServiceSource BuildServices(bool isSpanish)
    {
        var entries = new List<WindowsServiceEntry>
        {
            new("AudioSrv", isSpanish ? "Audio de Windows" : "Windows Audio", ServiceState.Running, 1240, true, 2, false,
                isSpanish ? "Administra el audio para programas basados en Windows." : "Manages audio for Windows-based programs."),
            new("BFE", isSpanish ? "Motor de filtrado de base" : "Base Filtering Engine", ServiceState.Running, 1188, true, 2, false,
                isSpanish ? "Servicio que administra las directivas de firewall y de seguridad IP." : "Manages firewall and Internet Protocol security policies."),
            new("BITS", isSpanish ? "Servicio de transferencia inteligente en segundo plano" : "Background Intelligent Transfer Service", ServiceState.Running, 1124, true, 2, true,
                isSpanish ? "Transfiere archivos en segundo plano usando ancho de banda de red inactivo." : "Transfers files in the background using idle network bandwidth."),
            new("Dhcp", isSpanish ? "Cliente DHCP" : "DHCP Client", ServiceState.Running, 1188, true, 2, false,
                isSpanish ? "Registra y actualiza direcciones IP y registros DNS." : "Registers and updates IP addresses and DNS records."),
            new("Dnscache", isSpanish ? "Cliente DNS" : "DNS Client", ServiceState.Running, 1188, false, 2, false,
                isSpanish ? "Almacena en caché nombres DNS y registra el nombre completo del equipo." : "Caches Domain Name System names and registers the computer name."),
            new("EventLog", isSpanish ? "Registro de eventos de Windows" : "Windows Event Log", ServiceState.Running, 1124, true, 2, false,
                isSpanish ? "Administra eventos y registros de eventos del sistema." : "Manages events and event logs generated by the operating system."),
            new("LanmanWorkstation", isSpanish ? "Estación de trabajo" : "Workstation", ServiceState.Running, 1124, true, 2, false,
                isSpanish ? "Crea y mantiene conexiones de red cliente con servidores remotos." : "Creates and maintains client network connections to remote servers."),
            new("MpsSvc", isSpanish ? "Firewall de Windows Defender" : "Windows Defender Firewall", ServiceState.Running, 1188, true, 2, false,
                isSpanish ? "Ayuda a proteger el equipo impidiendo accesos no autorizados." : "Helps protect the computer by preventing unauthorized access."),
            new("NlaSvc", isSpanish ? "Reconocimiento de ubicación de red" : "Network Location Awareness", ServiceState.Running, 1188, true, 2, false,
                isSpanish ? "Recopila y almacena información de configuración para la red." : "Collects and stores configuration information for the network."),
            new("Schedule", isSpanish ? "Programador de tareas" : "Task Scheduler", ServiceState.Running, 1124, true, 2, false,
                isSpanish ? "Permite configurar y programar tareas automatizadas." : "Enables users to configure and schedule automated tasks."),
            new("Spooler", isSpanish ? "Cola de impresión" : "Print Spooler", ServiceState.Stopped, 0, false, 3, false,
                isSpanish ? "Este servicio pone trabajos de impresión en cola y administra la interacción." : "Spools print jobs and handles interaction with printers."),
            new("SysMain", "SysMain", ServiceState.Running, 1124, true, 2, false,
                isSpanish ? "Mantiene y mejora el rendimiento del sistema a lo largo del tiempo." : "Maintains and improves system performance over time."),
            new("Themes", isSpanish ? "Temas" : "Themes", ServiceState.Running, 1240, true, 2, false,
                isSpanish ? "Proporciona administración de temas de experiencia de usuario." : "Provides user experience theme management."),
            new("W32Time", isSpanish ? "Hora de Windows" : "Windows Time", ServiceState.Running, 1124, true, 3, false,
                isSpanish ? "Mantiene la sincronización de fecha y hora en todos los clientes." : "Maintains date and time synchronization on all clients."),
            new("WinDefend", isSpanish ? "Servicio Antivirus de Microsoft Defender" : "Microsoft Defender Antivirus Service", ServiceState.Running, 2044, false, 2, false,
                isSpanish ? "Protege a los usuarios frente a malware y software potencialmente no deseado." : "Helps protect users from malware and potentially unwanted software."),
            new("wuauserv", "Windows Update", ServiceState.Stopped, 0, false, 3, false,
                isSpanish ? "Habilita la detección, descarga e instalación de actualizaciones." : "Enables the detection, download, and installation of updates.")
        };

        var details = new Dictionary<string, WindowsServiceDetails>(StringComparer.OrdinalIgnoreCase)
        {
            ["AudioSrv"] = new(@"C:\Windows\System32\svchost.exe -k LocalServiceNetworkRestricted -p", @"NT AUTHORITY\LocalService", ["AudioEndpointBuilder", "RpcSs"], ["Themes"]),
            ["BFE"] = new(@"C:\Windows\System32\svchost.exe -k LocalServiceNoNetworkFirewall -p", @"NT AUTHORITY\LocalService", ["RpcSs"], ["MpsSvc", "IKEEXT"]),
            ["BITS"] = new(@"C:\Windows\System32\svchost.exe -k netsvcs -p", "LocalSystem", ["RpcSs"], []),
            ["Dhcp"] = new(@"C:\Windows\System32\svchost.exe -k LocalServiceNetworkRestricted -p", @"NT AUTHORITY\LocalService", ["NSI", "Afd"], []),
            ["Dnscache"] = new(@"C:\Windows\System32\svchost.exe -k NetworkService -p", @"NT AUTHORITY\NetworkService", ["nsi"], []),
            ["EventLog"] = new(@"C:\Windows\System32\svchost.exe -k LocalServiceNetworkRestricted -p", @"NT AUTHORITY\LocalService", [], ["Schedule"]),
            ["LanmanWorkstation"] = new(@"C:\Windows\System32\svchost.exe -k NetworkService -p", @"NT AUTHORITY\NetworkService", ["NSI", "MRxSmb20"], []),
            ["MpsSvc"] = new(@"C:\Windows\System32\svchost.exe -k LocalServiceNoNetworkFirewall -p", @"NT AUTHORITY\LocalService", ["bfe"], []),
            ["NlaSvc"] = new(@"C:\Windows\System32\svchost.exe -k NetworkService -p", @"NT AUTHORITY\NetworkService", ["NSI", "RpcSs"], []),
            ["Schedule"] = new(@"C:\Windows\System32\svchost.exe -k netsvcs -p", "LocalSystem", ["RpcSs", "SystemEventsBroker"], []),
            ["Spooler"] = new(@"C:\Windows\System32\spoolsv.exe", "LocalSystem", ["RPCSS"], []),
            ["SysMain"] = new(@"C:\Windows\System32\svchost.exe -k LocalSystemNetworkRestricted -p", "LocalSystem", ["rpcss"], []),
            ["Themes"] = new(@"C:\Windows\System32\svchost.exe -k netsvcs -p", "LocalSystem", [], []),
            ["W32Time"] = new(@"C:\Windows\System32\svchost.exe -k LocalService", @"NT AUTHORITY\LocalService", [], []),
            ["WinDefend"] = new(@"""C:\ProgramData\Microsoft\Windows Defender\Platform\MsMpEng.exe""", "LocalSystem", ["RpcSs"], []),
            ["wuauserv"] = new(@"C:\Windows\System32\svchost.exe -k netsvcs -p", "LocalSystem", ["rpcss"], [])
        };

        return new SeededWindowsServiceSource(entries, details);
    }

    private static void SeedSyntheticProcessIcons(List<ProcessInfo> processes, List<StartupAppInfo> startupApps)
    {
        var palette = new Dictionary<string, (WColor Bg, string Label)>(StringComparer.OrdinalIgnoreCase)
        {
            ["blender.exe"] = (WColor.FromRgb(0xE8, 0x7D, 0x0D), "B"),
            ["firefox.exe"] = (WColor.FromRgb(0xFF, 0x6A, 0x1A), "F"),
            ["Code.exe"] = (WColor.FromRgb(0x00, 0x7A, 0xCC), "VS"),
            ["obs64.exe"] = (WColor.FromRgb(0x30, 0x38, 0x46), "OB"),
            ["DockerDesktop.exe"] = (WColor.FromRgb(0x1D, 0x63, 0xED), "D"),
            ["CyberManager.exe"] = (WColor.FromRgb(0x0E, 0x74, 0x90), "CM"),
            ["CyberViewer.exe"] = (WColor.FromRgb(0x0E, 0x9F, 0xB5), "CV"),
            ["CyberSnap.exe"] = (WColor.FromRgb(0x08, 0x91, 0xB2), "CS"),
            ["CyberNotes.exe"] = (WColor.FromRgb(0x02, 0x84, 0xC7), "CN"),
            ["CyberFeeds.exe"] = (WColor.FromRgb(0x14, 0xB8, 0xA6), "CF"),
            ["CyberWall.exe"] = (WColor.FromRgb(0x10, 0xB9, 0x81), "CW"),
            ["CyberPaste.exe"] = (WColor.FromRgb(0x06, 0xB6, 0xD4), "CP"),
            ["CyberClock.exe"] = (WColor.FromRgb(0x38, 0xBD, 0xF8), "CC"),
            ["Spotify.exe"] = (WColor.FromRgb(0x1D, 0xB9, 0x54), "S"),
            ["WindowsTerminal.exe"] = (WColor.FromRgb(0x33, 0x41, 0x55), ">_"),
            ["explorer.exe"] = (WColor.FromRgb(0xEAB308 >> 16, (0xEAB308 >> 8) & 0xFF, 0x08), "E"),
            ["dwm.exe"] = (WColor.FromRgb(0x47, 0x55, 0x69), "W"),
            ["svchost.exe"] = (WColor.FromRgb(0x64, 0x74, 0x8B), "SV"),
            ["SecurityHealthSystray.exe"] = (WColor.FromRgb(0x02, 0x84, 0xC7), "WS"),
            ["NVIDIA App.exe"] = (WColor.FromRgb(0x76, 0xB9, 0x00), "NV"),
            ["RtkAudUService64.exe"] = (WColor.FromRgb(0x0F, 0x76, 0x6E), "RT"),
            ["OneDrive.exe"] = (WColor.FromRgb(0x00, 0x78, 0xD4), "OD"),
            ["steam.exe"] = (WColor.FromRgb(0x1B, 0x28, 0x38), "ST"),
            ["Updater.exe"] = (WColor.FromRgb(0x63, 0x66, 0xF1), "UP")
        };

        var sharedCache = typeof(PathToIconConverter).GetField("SharedCache", AnyStatic)?.GetValue(null)
            ?? throw new InvalidOperationException("Cannot access PathToIconConverter.SharedCache.");
        var entriesObj = sharedCache.GetType().GetField("_entries", AnyInstance)?.GetValue(sharedCache)
            ?? throw new InvalidOperationException("Cannot access ProcessIconCache._entries.");
        var entries = (System.Collections.IDictionary)entriesObj;
        var iconSourceCtor = typeof(ProcessIconSource).GetConstructor(AnyInstance, null, [typeof(Dispatcher)], null)
            ?? throw new MissingMethodException(typeof(ProcessIconSource).FullName, ".ctor");
        var completeMethod = typeof(ProcessIconSource).GetMethod("Complete", AnyInstance)
            ?? throw new MissingMethodException(typeof(ProcessIconSource).FullName, "Complete");
        var now = DateTimeOffset.UtcNow;
        var future = now.AddDays(1);
        var dispatcher = Dispatcher.CurrentDispatcher;

        void Register(string? exePath, string exeName)
        {
            if (string.IsNullOrWhiteSpace(exePath) || entries.Contains(exePath))
            {
                return;
            }

            var (bg, label) = palette.TryGetValue(exeName, out var style)
                ? style
                : (WColor.FromRgb(0x47, 0x55, 0x69), exeName[..1].ToUpperInvariant());
            var icon = CreateSyntheticIcon(bg, label);
            var source = iconSourceCtor.Invoke([dispatcher]);
            completeMethod.Invoke(source, [icon, DateTime.UtcNow, future]);
            entries[exePath] = source;
        }

        foreach (var proc in processes)
        {
            Register(proc.ExePath, proc.Name);
        }

        foreach (var startup in startupApps)
        {
            var exePath = StartupAppsCollector.ExtractExecutablePath(startup.Command) ?? startup.Command;
            Register(exePath, WPath.GetFileName(exePath));
        }
    }

    private static RenderTargetBitmap CreateSyntheticIcon(WColor bg, string label)
    {
        const int size = 32;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var brush = new SolidColorBrush(bg);
            brush.Freeze();
            dc.DrawRoundedRectangle(brush, null, new Rect(1, 1, size - 2, size - 2), 7, 7);

            var fontSize = label.Length >= 2 ? 12.0 : 15.0;
            var formatted = new FormattedText(
                label,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                fontSize,
                Brushes.White,
                1.0);
            dc.DrawText(formatted, new Point((size - formatted.Width) / 2.0, (size - formatted.Height) / 2.0));
        }

        var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        return rtb;
    }

    private static void CaptureShortcuts(AppSettings settings, string outPath)
    {
        var dlg = new KeyboardShortcutsWindow(settings)
        {
            Left = -4000,
            Top = 40,
            Width = 620,
            Height = 640,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowActivated = false
        };
        dlg.Show();
        PumpUi(160);

        var root = (FrameworkElement)dlg.Content;
        var bitmap = RenderVisualWithMargin(root, margin: 16);
        SavePng(TrimTransparent(bitmap, pad: 10), outPath);
        dlg.Close();
        PumpUi(40);
    }

    private static void CaptureOnboarding(Lang targetLang, string outPath)
    {
        var settings = new AppSettings
        {
            Language = targetLang,
            Theme = AppTheme.CyberManager,
            AccentTint = "cyan",
            ColorIntensity = 100,
            OnboardingCompleted = false
        };
        var dlg = new OnboardingWindow(
            isReplay: false,
            onLiveSettingsChanged: null,
            settings: settings,
            persist: false)
        {
            Left = -4000,
            Top = 40,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowActivated = false
        };
        dlg.Show();
        PumpUi(220);
        try
        {
            if (dlg.CurrentStep != 0)
                throw new InvalidOperationException("Capture assertion failed: onboarding did not open on the welcome step.");
            var themeSection = (TextBlock?)dlg.FindName("ThemeSectionText")
                ?? throw new InvalidOperationException("Capture assertion failed: onboarding theme title is missing.");
            var tintSection = (TextBlock?)dlg.FindName("TintSectionText")
                ?? throw new InvalidOperationException("Capture assertion failed: onboarding tint title is missing.");
            var themeDesc = (TextBlock?)dlg.FindName("ThemeDescText")
                ?? throw new InvalidOperationException("Capture assertion failed: onboarding theme helper is missing.");
            var tintDesc = (TextBlock?)dlg.FindName("TintDescText")
                ?? throw new InvalidOperationException("Capture assertion failed: onboarding tint helper is missing.");
            var host = (StackPanel?)dlg.FindName("TintSwatchHost")
                ?? throw new InvalidOperationException("Capture assertion failed: onboarding tint swatches are missing.");
            if (!ReferenceEquals(themeSection.Parent, tintSection.Parent) || !ReferenceEquals(host.Parent, tintSection.Parent))
                throw new InvalidOperationException("Capture assertion failed: onboarding theme and tint must share one card.");
            if (!string.Equals(themeSection.Text, Strings.T("OnboardingThemeLabel"), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Capture assertion failed: onboarding theme title is '{themeSection.Text}'.");
            if (themeDesc.Text != Strings.T("ThemeDesc") || tintDesc.Text != Strings.T("AccentTintDesc"))
                throw new InvalidOperationException("Capture assertion failed: onboarding appearance helpers are not localized.");
            if (host.Children.Count != AccentTints.All.Length)
                throw new InvalidOperationException("Capture assertion failed: onboarding must show all ten accent swatches.");
            var selected = host.Children.OfType<TintSwatchControl>().SingleOrDefault(s => s.IsChecked == true)
                ?? throw new InvalidOperationException("Capture assertion failed: onboarding has no selected accent swatch.");
            var checkVisible = (bool)(typeof(TintSwatchControl).GetProperty("IsCheckVisible", AnyInstance)?.GetValue(selected) ?? false);
            if (!checkVisible)
                throw new InvalidOperationException("Capture assertion failed: onboarding selected swatch must show its centered check.");
            var root = (FrameworkElement)dlg.Content;
            root.UpdateLayout();
            PumpUi(80);
            var bitmap = RenderVisualWithMargin(root, margin: 16);
            SavePng(TrimTransparent(bitmap, pad: 10), outPath);
        }
        finally
        {
            dlg.Close();
            PumpUi(60);
        }
    }

    private static void CaptureWidgetShowcase(
        AppSettings settings,
        SystemMetricsSnapshot metrics,
        float[] cpuTotalHist,
        float[] cpuKernelHist,
        float[] ramPctHist,
        DiskTelemetrySnapshot diskSnapshot,
        string outPath)
    {
        AppTheme[] themes = [AppTheme.CyberManager, AppTheme.Gray, AppTheme.Light];
        var rows = new BitmapSource[themes.Length][];
        for (var r = 0; r < themes.Length; r++)
        {
            rows[r] = RenderWidgetRow(settings, themes[r], metrics, cpuTotalHist, cpuKernelHist, ramPctHist, diskSnapshot);
        }

        const int pad = 14;
        const int colGap = 24;
        const int rowGap = 18;

        var rowWidths = rows.Select(row => row.Sum(c => c.PixelWidth) + colGap * (row.Length - 1)).ToArray();
        var rowHeights = rows.Select(row => row.Max(c => c.PixelHeight)).ToArray();
        var contentWidth = rowWidths.Max();

        var totalWidth = contentWidth + pad * 2;
        var totalHeight = rowHeights.Sum() + rowGap * (rows.Length - 1) + pad * 2;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var curY = (double)pad;
            for (var r = 0; r < rows.Length; r++)
            {
                var x = pad + (contentWidth - rowWidths[r]) / 2.0;
                foreach (var card in rows[r])
                {
                    var y = curY + (rowHeights[r] - card.PixelHeight) / 2.0;
                    dc.DrawImage(card, new Rect(x, y, card.PixelWidth, card.PixelHeight));
                    x += card.PixelWidth + colGap;
                }

                curY += rowHeights[r] + rowGap;
            }
        }

        var composite = new RenderTargetBitmap(totalWidth, totalHeight, 96, 96, PixelFormats.Pbgra32);
        composite.Render(visual);
        composite.Freeze();
        SavePng(TrimTransparent(composite, pad: 8), outPath);
    }

    private static void CaptureResourceAlerts(MainWindow win, bool isSpanish, string outPath)
    {
        var specs = new (AppTheme Theme, List<(string Caption, Action Open)> Messages)[]
        {
            (AppTheme.CyberManager,
            [
                ($"{Strings.T("AlertCpu")} · 94%\n{Strings.T("AlertProcesses")}", () => { }),
                ($"{Strings.T("AlertRam")} · 89%\n{Strings.T("AlertProcesses")}", () => { }),
                ($"{Strings.T("AlertSpace")} · D:\\ {(isSpanish ? "Multimedia" : "Media")}\n{Strings.T("AlertFree", 8.4)}", () => { })
            ]),
            (AppTheme.Gray,
            [
                ($"{Strings.T("AlertCpu")} · 92%\n{Strings.T("AlertProcesses")}", () => { }),
                ($"{Strings.T("AlertSpace")} · C:\\ {(isSpanish ? "Sistema" : "System")}\n{Strings.T("AlertFree", 9.2)}", () => { })
            ]),
            (AppTheme.Light,
            [
                ($"{Strings.T("AlertRam")} · 88%\n{Strings.T("AlertProcesses")}", () => { }),
                ($"{Strings.T("AlertSpace")} · E:\\ {(isSpanish ? "Respaldos" : "Backups")}\n{Strings.T("AlertFree", 7.6)}", () => { })
            ])
        };

        var cards = new BitmapSource[specs.Length];
        for (var i = 0; i < specs.Length; i++)
        {
            ThemeManager.Apply(specs[i].Theme, "cyan");
            CallPrivateMethod(win, "ShowResourceAlerts", specs[i].Messages);
            var presenter = GetFieldValue(win, "_alertPresenter");
            var alertWin = (Window)GetFieldValue(presenter, "_window");
            var dismissTimer = (DispatcherTimer)GetFieldValue(presenter, "_dismissTimer");
            dismissTimer.Stop();
            alertWin.Left = -4000;
            alertWin.Top = 40;
            PumpUi(340);
            alertWin.BeginAnimation(UIElement.OpacityProperty, null);
            alertWin.Opacity = 1.0;
            System.Windows.Input.Keyboard.ClearFocus();
            PumpUi(60);

            var frame = (FrameworkElement)alertWin.Content;
            cards[i] = TrimTransparent(RenderVisualWithMargin(frame, margin: 16), pad: 6);
            alertWin.Close();
            PumpUi(60);
        }

        ThemeManager.Apply(AppTheme.CyberManager, "cyan");

        const int pad = 16;
        const int colGap = 28;
        var totalWidth = cards.Sum(c => c.PixelWidth) + colGap * (cards.Length - 1) + pad * 2;
        var maxHeight = cards.Max(c => c.PixelHeight);
        var totalHeight = maxHeight + pad * 2;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var x = (double)pad;
            foreach (var card in cards)
            {
                var y = pad + (maxHeight - card.PixelHeight) / 2.0;
                dc.DrawImage(card, new Rect(x, y, card.PixelWidth, card.PixelHeight));
                x += card.PixelWidth + colGap;
            }
        }

        var composite = new RenderTargetBitmap(totalWidth, totalHeight, 96, 96, PixelFormats.Pbgra32);
        composite.Render(visual);
        composite.Freeze();
        SavePng(TrimTransparent(composite, pad: 8), outPath);
    }

    private static BitmapSource[] RenderWidgetRow(
        AppSettings settings,
        AppTheme theme,
        SystemMetricsSnapshot metrics,
        float[] cpuTotalHist,
        float[] cpuKernelHist,
        float[] ramPctHist,
        DiskTelemetrySnapshot diskSnapshot)
    {
        ThemeManager.Apply(theme, "cyan");
        WidgetLayout[] layouts = [WidgetLayout.Expanded, WidgetLayout.Compact, WidgetLayout.Minimal];
        var cards = new BitmapSource[layouts.Length];

        var widgetCtor = typeof(FloatingMetricsWindow).GetConstructor(
            AnyInstance,
            null,
            [typeof(AppSettings), typeof(ResourceDictionary)],
            null) ?? throw new MissingMethodException(typeof(FloatingMetricsWindow).FullName, ".ctor");

        for (var i = 0; i < layouts.Length; i++)
        {
            settings.WidgetLayoutMode = layouts[i];
            settings.WidgetCompactMode = layouts[i] == WidgetLayout.Compact;
            settings.WidgetLayoutByMonitor.Clear();
            settings.WidgetLayoutByScreenSize.Clear();

            var widget = (FloatingMetricsWindow)widgetCtor.Invoke([settings, null]);
            widget.Left = -4000;
            widget.Top = 40;
            widget.ShowActivated = false;
            widget.Show();
            PumpUi(100);
            widget.SetLayoutMode(layouts[i]);
            widget.UpdateMetrics(
                metrics.CpuTotalPercent,
                metrics.CpuUserPercent,
                metrics.CpuKernelPercent,
                cpuTotalHist,
                cpuKernelHist,
                metrics.MemoryLoadPercent,
                ramPctHist,
                metrics.UsedRamGb,
                metrics.AvailableRamGb,
                metrics.TotalRamGb,
                metrics.CpuModelName,
                metrics,
                TimeSpan.FromMilliseconds(800));
            widget.UpdateDiskMetrics(diskSnapshot);
            // The lamp follows the fast activity probe, which the capture host never runs; seed
            // it in the reading-and-writing colour the seeded rates describe.
            widget.SetDiskActivity(new DiskActivityReading(true, true, true));
            widget.UpdateLayout();
            PumpUi(160);

            var card = (FrameworkElement)GetFieldValue(widget, "WidgetCard");
            cards[i] = TrimTransparent(RenderVisualWithMargin(card, margin: 18), pad: 6);

            widget.Close();
            PumpUi(40);
        }

        settings.WidgetLayoutMode = null;
        return cards;
    }

    private static void CaptureTrayMenu(string outPath)
    {
        var mainService = new TrayIconService();
        var subService = new TrayIconService();
        CallPrivateMethod(mainService, "BuildContextMenu");
        CallPrivateMethod(subService, "BuildContextMenu");
        mainService.SetWidgetChecked(true);
        subService.SetWidgetChecked(true);
        mainService.UpdateLocalization();
        subService.UpdateLocalization();

        // Strip #if DEBUG Dev badge from header so captures match release builds.
        var headerItem = (WMenuItem)GetFieldValue(mainService, "_headerMenuItem");
        if (headerItem.Header is TextBlock headerText)
        {
            for (var i = headerText.Inlines.Count - 1; i >= 0; i--)
            {
                if (headerText.Inlines.ElementAt(i) is InlineUIContainer)
                {
                    headerText.Inlines.Remove(headerText.Inlines.ElementAt(i));
                }
            }
        }

        var mainMenu = (ContextMenu)GetFieldValue(mainService, "_contextMenu");
        var helpItem = (WMenuItem)GetFieldValue(mainService, "_helpMenuItem");
        var subHelpItem = (WMenuItem)GetFieldValue(subService, "_helpMenuItem");

        var mainItems = DetachItems(mainMenu.Items);
        var subItems = DetachItems(subHelpItem.Items);

        var mainStack = new StackPanel();
        foreach (var item in mainItems)
        {
            mainStack.Children.Add(item);
        }

        var subStack = new StackPanel();
        foreach (var item in subItems)
        {
            subStack.Children.Add(item);
        }

        var mainCard = WrapMenuCard(mainStack);
        var subCard = WrapMenuCard(subStack);

        var canvas = new Canvas
        {
            Background = Brushes.Transparent,
            Width = 760,
            Height = 560
        };
        Grid.SetIsSharedSizeScope(canvas, true);

        Canvas.SetLeft(mainCard, 20);
        Canvas.SetTop(mainCard, 20);
        canvas.Children.Add(mainCard);
        canvas.Children.Add(subCard);

        var host = new Window
        {
            Left = -4000,
            Top = 40,
            Width = 760,
            Height = 560,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false,
            ShowActivated = false,
            Content = canvas
        };
        host.Show();
        PumpUi(140);

        // Highlight the Help row as the active trigger for the open submenu.
        HighlightHelpTriggerRow(helpItem);
        PumpUi(80);

        // Align the right-side Help submenu with the Help row, keeping the bottom close to the main card.
        var helpOrigin = helpItem.TranslatePoint(new Point(0, 0), canvas);
        var leftEdge = 20 + mainCard.ActualWidth + 6;
        var desiredTop = helpOrigin.Y - 6;
        var preferredBottom = 20 + mainCard.ActualHeight + 48;
        var clampedTop = Math.Max(20, Math.Min(desiredTop, preferredBottom - subCard.ActualHeight));

        Canvas.SetLeft(subCard, leftEdge);
        Canvas.SetTop(subCard, clampedTop);
        var neededWidth = Math.Ceiling(leftEdge + subCard.ActualWidth + 32);
        var neededHeight = Math.Ceiling(Math.Max(20 + mainCard.ActualHeight, clampedTop + subCard.ActualHeight) + 32);
        canvas.Width = neededWidth;
        canvas.Height = neededHeight;
        host.Width = neededWidth;
        host.Height = neededHeight;
        PumpUi(100);

        var bitmap = RenderVisualToBitmap(canvas, (int)neededWidth, (int)neededHeight);
        SavePng(TrimTransparent(bitmap, pad: 12), outPath);

        host.Close();
        mainService.Dispose();
        subService.Dispose();
        PumpUi(40);
    }

    private static List<UIElement> DetachItems(ItemCollection items)
    {
        var list = new List<UIElement>(items.Count);
        foreach (var obj in items)
        {
            if (obj is UIElement el)
            {
                list.Add(el);
            }
        }

        items.Clear();
        return list;
    }

    private static Border WrapMenuCard(UIElement child)
    {
        var border = new Border
        {
            Child = child,
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4, 5, 4, 5),
            SnapsToDevicePixels = true,
            Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                Opacity = 0.5,
                BlurRadius = 22,
                ShadowDepth = 5,
                Direction = 270
            }
        };
        border.SetResourceReference(Border.BackgroundProperty, "TrayMenuBgBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "MenuGlassBorderBrush");
        return border;
    }

    private static void HighlightHelpTriggerRow(WMenuItem helpItem)
    {
        helpItem.ApplyTemplate();
        if (helpItem.Template.FindName("Bd", helpItem) is Border bd)
        {
            bd.SetResourceReference(Border.BackgroundProperty, "CardSecondaryBrush");
        }

        if (helpItem.Icon is WMediaPath iconPath)
        {
            iconPath.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
        }
    }

    private static void SaveWindowPng(Window win, string outPath)
    {
        win.UpdateLayout();
        PumpUi(40);
        var width = Math.Max(1, (int)Math.Round(win.ActualWidth));
        var height = Math.Max(1, (int)Math.Round(win.ActualHeight));
        var bitmap = RenderVisualToBitmap(win, width, height);
        SavePng(bitmap, outPath);
    }

    private static RenderTargetBitmap RenderVisualWithMargin(FrameworkElement element, int margin)
    {
        element.UpdateLayout();
        var w = Math.Max(1, (int)Math.Ceiling(element.ActualWidth));
        var h = Math.Max(1, (int)Math.Ceiling(element.ActualHeight));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var brush = new VisualBrush(element)
            {
                Stretch = Stretch.None,
                AlignmentX = AlignmentX.Left,
                AlignmentY = AlignmentY.Top,
                Viewbox = new Rect(0, 0, w, h),
                ViewboxUnits = BrushMappingMode.Absolute
            };
            dc.DrawRectangle(brush, null, new Rect(margin, margin, w, h));
        }

        var rtb = new RenderTargetBitmap(w + margin * 2, h + margin * 2, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        return rtb;
    }

    private static RenderTargetBitmap RenderVisualToBitmap(Visual visual, int width, int height)
    {
        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();
        return rtb;
    }

    private static BitmapSource TrimTransparent(BitmapSource source, int pad)
    {
        var w = source.PixelWidth;
        var h = source.PixelHeight;
        var stride = w * 4;
        var pixels = new byte[h * stride];
        source.CopyPixels(pixels, stride, 0);

        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (var y = 0; y < h; y++)
        {
            var row = y * stride;
            for (var x = 0; x < w; x++)
            {
                if (pixels[row + x * 4 + 3] > 2)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX < minX || maxY < minY)
        {
            return source;
        }

        minX = Math.Max(0, minX - pad);
        minY = Math.Max(0, minY - pad);
        maxX = Math.Min(w - 1, maxX + pad);
        maxY = Math.Min(h - 1, maxY + pad);

        var crop = new CroppedBitmap(source, new Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1));
        crop.Freeze();
        return crop;
    }

    private static void SavePng(BitmapSource bitmap, string outPath)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(outPath);
        encoder.Save(stream);
    }

    private static void PumpUi(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static object GetFieldValue(object target, string fieldName) =>
        target.GetType().GetField(fieldName, AnyInstance)?.GetValue(target)
        ?? throw new MissingFieldException(target.GetType().FullName, fieldName);

    private static object? TryGetFieldValue(object target, string fieldName) =>
        target.GetType().GetField(fieldName, AnyInstance)?.GetValue(target);

    private static void SetFieldValue(object target, string fieldName, object? value)
    {
        var field = target.GetType().GetField(fieldName, AnyInstance)
            ?? throw new MissingFieldException(target.GetType().FullName, fieldName);
        field.SetValue(target, value);
    }

    private static void SetPropertyValue(object target, string propName, object? value)
    {
        var prop = target.GetType().GetProperty(propName, AnyInstance)
            ?? throw new MissingMemberException(target.GetType().FullName, propName);
        prop.SetValue(target, value);
    }

    private static void SetStaticProperty(Type type, string propName, object? value)
    {
        var prop = type.GetProperty(propName, AnyStatic)
            ?? throw new MissingMemberException(type.FullName, propName);
        prop.SetValue(null, value);
    }

    private static void CopyIntoArrayField(object target, string fieldName, float[] values)
    {
        var arr = (float[])GetFieldValue(target, fieldName);
        Array.Copy(values, arr, Math.Min(arr.Length, values.Length));
    }

    private static void CallPrivateMethod(object target, string methodName, params object?[] args) =>
        _ = CallPrivateMethodWithReturn(target, methodName, args);

    private static object? CallPrivateMethodWithReturn(object target, string methodName, params object?[] args)
    {
        var method = target.GetType().GetMethod(methodName, AnyInstance)
            ?? throw new MissingMethodException(target.GetType().FullName, methodName);
        return method.Invoke(target, args);
    }

    private static void PopulateServicesDirectly(ServicesView servicesView, SeededWindowsServiceSource source)
    {
        var rowsObj = (System.Collections.IList)GetFieldValue(servicesView, "_rows");
        var byNameObj = (System.Collections.IDictionary)GetFieldValue(servicesView, "_byName");
        rowsObj.Clear();
        byNameObj.Clear();

        var rowType = typeof(CyberManager.UI.ViewModels.WindowsServiceRow);
        var rowCtor = rowType.GetConstructor(AnyInstance, null, [typeof(WindowsServiceEntry)], null)
            ?? throw new MissingMethodException(rowType.FullName, ".ctor");

        foreach (var entry in source.Collect())
        {
            var row = rowCtor.Invoke([entry]);
            byNameObj[entry.Name] = row;
            rowsObj.Add(row);
        }

        var servicesGrid = (DataGrid)GetFieldValue(servicesView, "ServicesGrid");
        servicesGrid.ItemsSource = rowsObj;
        SetFieldValue(servicesView, "_loadedOnce", true);
        ((TextBlock)GetFieldValue(servicesView, "StatusText")).Text = string.Empty;
        CallPrivateMethod(servicesView, "UpdateCount");
        CallPrivateMethod(servicesView, "UpdateButtons");
    }

    private static void PopulateSelectedServiceDetails(ServicesView servicesView, SeededWindowsServiceSource source)
    {
        var servicesGrid = (DataGrid)GetFieldValue(servicesView, "ServicesGrid");
        if (servicesGrid.SelectedItem is not CyberManager.UI.ViewModels.WindowsServiceRow selected)
        {
            return;
        }

        var nextGen = (int)GetFieldValue(servicesView, "_detailGeneration") + 1;
        SetFieldValue(servicesView, "_detailGeneration", nextGen);

        var details = source.GetDetails(selected.Name);
        ((TextBlock)GetFieldValue(servicesView, "DetailTitle")).Text = selected.DisplayName;
        ((TextBlock)GetFieldValue(servicesView, "DetailDescription")).Text = selected.Description;
        ((TextBlock)GetFieldValue(servicesView, "DetailText")).Text = Strings.T(
            "ServicesDetails",
            details.BinaryPath,
            details.Account,
            details.Dependencies.Count == 0 ? Strings.T("ServicesNone") : string.Join(", ", details.Dependencies),
            details.ActiveDependents.Count == 0 ? Strings.T("ServicesNone") : string.Join(", ", details.ActiveDependents));
    }

    private static void LoadAppResources(Application app)
    {
        var path = WPath.Combine(AppContext.BaseDirectory, "AppResources.xaml");
        var raw = File.ReadAllText(path);
        var start = raw.IndexOf("<Application.Resources>", StringComparison.Ordinal);
        var end = raw.IndexOf("</Application.Resources>", StringComparison.Ordinal);
        if (start < 0 || end <= start)
        {
            throw new InvalidOperationException("Could not locate <Application.Resources> in AppResources.xaml.");
        }

        var inner = raw[(start + "<Application.Resources>".Length)..end];
        var dictXml =
            "<ResourceDictionary xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
            "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" " +
            "xmlns:primitives=\"clr-namespace:System.Windows.Controls.Primitives;assembly=PresentationFramework\" " +
            "xmlns:controls=\"clr-namespace:CyberManager.UI.Controls;assembly=CyberManager\">" +
            inner +
            "</ResourceDictionary>";

        var dictionary = (ResourceDictionary)XamlReader.Parse(dictXml);
        app.Resources.MergedDictionaries.Add(dictionary);
    }

    private sealed class SeededWindowsServiceSource(
        IReadOnlyList<WindowsServiceEntry> entries,
        Dictionary<string, WindowsServiceDetails> details) : IWindowsServiceSource
    {
        public IReadOnlyList<WindowsServiceEntry> Collect() => entries;

        public WindowsServiceDetails GetDetails(string name) =>
            details.TryGetValue(name, out var value)
                ? value
                : new WindowsServiceDetails(string.Empty, string.Empty, [], []);

        public WindowsServiceEntry GetStatus(string name) =>
            entries.First(entry => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase));

        public void Send(string name, ServiceAction action)
        {
            // No-op in capture host.
        }
    }
}
