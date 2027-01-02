using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Interop;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using CyberManager.UI.ViewModels;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Key = System.Windows.Input.Key;
using ModifierKeys = System.Windows.Input.ModifierKeys;

namespace CyberManager.UI;

public enum MainTab
{
    Processes,
    Performance,
    Startup,
    Settings,
    About,
    Services
}

[SuppressMessage("Design", "CA1001", Justification = "WPF window-owned services are released from the window lifecycle.")]
public partial class MainWindow : Window
{
    public MainTab CurrentTab { get; private set; } = MainTab.Processes;
    private MainTab _previousNonSettingsTab = MainTab.Processes;

    public void SelectTab(MainTab tab, string? subTab = null)
    {
        if (tab == MainTab.About)
        {
            ShowAboutDialog();
            return;
        }

        CurrentTab = tab;
        if (tab != MainTab.Settings) _previousNonSettingsTab = tab;

        TabProcessesBtn.IsChecked = tab == MainTab.Processes;
        TabPerformanceBtn.IsChecked = tab == MainTab.Performance;
        TabStartupBtn.IsChecked = tab == MainTab.Startup;
        TabServicesBtn.IsChecked = tab == MainTab.Services;

        ProcessesTabContent.Visibility = tab == MainTab.Processes ? Visibility.Visible : Visibility.Collapsed;
        PerformanceTabContent.Visibility = tab == MainTab.Performance ? Visibility.Visible : Visibility.Collapsed;
        StartupTabContent.Visibility = tab == MainTab.Startup ? Visibility.Visible : Visibility.Collapsed;
        ServicesTabContent.Visibility = tab == MainTab.Services ? Visibility.Visible : Visibility.Collapsed;
        SettingsTabContent.Visibility = tab == MainTab.Settings ? Visibility.Visible : Visibility.Collapsed;

        // The tab icons follow their button's Foreground through a binding, so the selected
        // color is applied by the tab style alone and needs no code here.

        if (tab == MainTab.Performance)
        {
            PerformanceTabContent.Activate();
            if (!string.IsNullOrEmpty(subTab))
            {
                PerformanceTabContent.SelectSubTab(subTab);
            }
        }
        else
        {
            PerformanceTabContent.Deactivate();
        }

        if (tab == MainTab.Startup)
        {
            // Read once per visit: startup entries only change when software is installed.
            StartupTabContent.Activate();
        }

        if (tab == MainTab.Settings)
        {
            SettingsTabContent.Activate();
        }
        else
        {
            SettingsTabContent.Deactivate();
        }
        UpdateGpuSamplingState();
        if (_isLoaded && tab == MainTab.Processes) _ = RefreshAsync(cancellationToken: _lifetimeCts.Token);
    }

    private void NavigateToTab(MainTab tab, string? subTab = null)
    {
        if (tab == MainTab.About)
        {
            ShowAboutDialog();
            return;
        }

        if (_isCompactMode)
        {
            ApplyViewMode(compact: false, restoreBounds: false);
        }

        SelectTab(tab, subTab);
    }

    private void TabClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement elem && elem.Tag is string tag)
        {
            var targetTab = tag switch
            {
                "Processes" => MainTab.Processes,
                "Performance" => MainTab.Performance,
                "Startup" => MainTab.Startup,
                "Services" => MainTab.Services,
                "Settings" => MainTab.Settings,
                "About" => MainTab.About,
                _ => MainTab.Processes
            };
            if (CurrentTab != targetTab)
            {
                NavigateToTab(targetTab);
            }
        }
    }
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int HTCAPTION = 0x0002;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);

    private readonly ProcessCollector _collector = new();
    private readonly DispatcherTimer _timer = new();
    private readonly DispatcherTimer _diskTimer = new();
    private readonly DispatcherTimer _diskActivityTimer = new();
    private readonly DiskMetricsCollector _diskCollector = new();
    private DiskTelemetrySnapshot _diskSnapshot = new();
    private int _diskRefreshInFlight;
    private int _diskActivityInFlight;
    private readonly DispatcherTimer _searchDebounceTimer = new();
    private readonly DispatcherTimer _searchHistoryTimer = new();
    private DateTime _searchHistorySuppressedUntilUtc = DateTime.MinValue;
    private System.Windows.Controls.Primitives.Popup? _searchHistoryPopup;
    private FrameworkElement? _historySearchBox;
    private readonly List<Button> _historyItemButtons = new();
    private readonly DispatcherTimer _settingsSaveTimer = new();
    private readonly CancellationTokenSource _lifetimeCts = new();
    private readonly SemaphoreSlim _processActionGate = new(1, 1);
    private readonly ProcessListViewModel _processList = new();
    private readonly HashSet<string> _expandedGroups = new(StringComparer.OrdinalIgnoreCase);
    private readonly TerminatedProcessTracker _terminatedProcesses = new();
    private readonly SuspendedProcessTracker _suspendedProcesses = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<ProcessIdentity, DateTime> _newProcessHighlights = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<ProcessIdentity, (ProcessInfo Info, DateTime Expires)> _exitingProcesses = new();
    private readonly HashSet<ProcessIdentity> _knownProcesses = new();
    private readonly Dictionary<ProcessIdentity, ProcessInfo> _lastKnownProcesses = new();
    private bool _hasInitializedKnownProcesses;
    private readonly GlobalHotkeyService _hotkeyService = new();
    private readonly TrayIconService _trayService = new();
    private FloatingMetricsWindow? _metricsWidget;
    private Dialogs.TrayPinTipWindow? _trayPinTipWindow;
    private bool _isOnboardingOpen;
    private DispatcherTimer? _trayPinTipTimer;
    private bool _isExplicitExit;
    private bool _isCloseDialogOpen;
    private bool _isLoaded;
    private bool _isClosed;
    private bool _detectionPaused;
    private List<ProcessInfo> _all = new();
    private List<ProcessInfo> _view = new();
    private string _pendingSearch = "";
    private int _refreshInFlight;
    private double _lastUsedRamGb;
    private double _lastTotalRamGb;
    private double _lastRamPercent;
    private double _lastCpuPercent;
    private string _lastCpuModel = "";
    private AppTheme _trayTheme = (AppTheme)(-1);
    private string _trayTint = string.Empty;
    private int _trayIntensity = -1;
    private string? _appliedLanguageCode;

    // Fallbacks for the theme colours: only used if the resource is missing (design time, tests).
    private static readonly Color CpuFallback = Color.FromRgb(0x10, 0xB9, 0x81);
    private static readonly Color RamFallback = Color.FromRgb(0x24, 0xA6, 0xB5);

    private readonly MetricToolTipContent _cpuTip;
    private readonly MetricToolTipContent _ramTip;
    private ContextMenuTarget? _contextMenuTarget;
    private bool _contextMenuOpen;
    private bool _contextMenuKeepsSelection;
    private ProcessInfo? _primarySelection;
    private bool _refreshAfterContextMenu;
    private bool _contextMenuClosePending;
    private string? _pendingContextMenuMessage;
    private bool _isCompactMode;
    private bool _syncingSelection;
    private bool _suppressSelectionMirror;
    private bool _syncingHeavyFilter;
    private bool _syncingGroupToggle;
    private bool _syncingSystemFilter;
    private bool _syncingCategoryFilter;
    private FrameworkElement? _suppressedMinimizeToolTipTarget;
    private object? _suppressedMinimizeToolTipContent;

    // The list has no rows until the first collection completes, which takes noticeably longer
    // than a refresh on a cold start. Until then the branded loader owns the list area: without
    // this flag the empty state and the loader are two independent signals and the slower one
    // wins, which is how "No processes found" ended up replacing the loader on some starts.
    private bool _hasLoadedOnce;

    // Message of the last failed refresh, so an empty list can explain itself instead of
    // claiming there are no processes. Cleared as soon as a collection succeeds.
    private string? _lastLoadError;

    // Row the current Shift+Arrow run is anchored to. Stored as a process identity rather than a
    // ProcessInfo reference because the list is rebuilt on every refresh (default 800 ms), which
    // replaces the item objects. Null means the next arrow key starts a new run from the row that
    // is selected at that moment.
    private ProcessIdentity? _selectionAnchor;

    // Left-button press on the branding: About opens only if the pointer does not move
    // beyond the drag threshold, so dragging the window from the branding keeps working.
    private Point _brandingPressPoint;
    private bool _brandingPressed;
    private const double BrandingClickThreshold = 4.0;

    private string _sortColumn = "CpuPercent";
    private ListSortDirection _sortDirection = ListSortDirection.Descending;

    private sealed record ProcessIdentity(int Pid, DateTime StartTime);

    private readonly TopmostGuard _alwaysOnTopGuard;

    private sealed record ContextMenuTarget(
        ProcessInfo Item,
        int Pid,
        DateTime StartTime,
        bool IsGroupParent,
        string Name,
        IReadOnlyList<ProcessIdentity> GroupMembers);

    public MainWindow()
    {
        InitializeComponent();
        MainWindowComposition.Apply(this);
        SearchHistoryInput.Attach(FullSearchBar, SearchBox, ClearBtn,
            () => TryOpenSearchHistory(FullSearchBar, SearchBox), CloseSearchHistoryPopup, ClearSearchState);
        // "Always on top" can silently lose the topmost band in long sessions; the same guard the
        // widget uses keeps the main window pinned without any per-call reassertions.
        _alwaysOnTopGuard = new TopmostGuard(this);
        StateChanged += MainWindow_StateChanged;
        IsVisibleChanged += MainWindow_IsVisibleChanged;
        ApplyNavTabLabels();
        CpuSparklineBorder.ToolTip = MetricToolTipContent.Create(out _cpuTip);
        RamSparklineBorder.ToolTip = MetricToolTipContent.Create(out _ramTip);
        ProcGrid.ItemsSource = _processList.Items;
        CompactView.ItemsSource = _processList.Items;
        CompactView.ToggleRequested += CompactView_ToggleRequested;
        ServicesTabContent.ProcessRequested += ShowServiceProcess;
        FullTitleBar.SizeChanged += (_, _) => UpdateTitlebarNavigation();
        NavTabBarBorder.SizeChanged += (_, _) => UpdateTitlebarNavigation();
        CompactView.MaximizeRequested += Maximize_Click;
        CompactView.EndTaskRequested += Kill_Click;
        CompactView.RestartRequested += Restart_Click;
        CompactView.NewTaskRequested += NewTask_Click;
        CompactView.PauseDetectionRequested += (_, _) => SetDetectionPaused(!_detectionPaused);
        CompactView.PinRequested += CompactView_PinRequested;
        CompactView.SettingsRequested += Settings_Click;
        CompactView.MinimizeRequested += Minimize_Click;
        CompactView.CloseRequested += Close_Click;
        CompactView.AboutRequested += About_Click;
        SettingsTabContent.AboutRequested += About_Click;
        SettingsTabContent.CloseRequested += () =>
        {
            if (CurrentTab == MainTab.Settings) NavigateToTab(_previousNonSettingsTab);
        };
        CompactView.DragRequested += CompactView_DragRequested;
        CompactView.SearchChanged += CompactView_SearchChanged;
        CompactView.SearchSubmitted += CompactView_SearchSubmitted;
        CompactView.SearchHistoryRequested += SearchHistoryRequested;
        CompactView.SearchHistoryDownRequested += TryFocusFirstSearchHistoryItem;
        CompactView.SearchHistoryDismissRequested += TryDismissSearchHistoryPopup;
        CompactView.SearchFocusLost += CompactView_SearchFocusLost;
        CompactView.ClearSelectionRequested += ClearSelectionBtn_Click;
        CompactView.HeavyFilterChanged += CompactView_HeavyFilterChanged;
        CompactView.RowFontSizeChanged += (_, size) => SetRowFontSize(size, persist: true);
        CompactView.DiskPerformanceRequested += (_, _) => OpenDiskPerformance();
        CompactView.SortColumnRequested += (_, sortColumn) => ApplyDiskSortColumn(sortColumn);
        CompactView.ColumnVisibilityChanged += (_, _) => SaveCompactHiddenColumns();
        CompactView.CategoryFilterChanged += CompactView_CategoryFilterChanged;
        CompactView.RefreshRequested += Refresh_Click;
        CompactView.GroupByAppChanged += (_, enabled) => SetGroupByApp(enabled);
        CompactView.HideSystemProcessesChanged += (_, enabled) => SetSystemFilterControls(enabled);
        CompactView.WidgetToggleRequested += (_, _) => ToggleMetricsWidget();
        CompactView.MoreRequested += CompactView_MoreRequested;
        // Both titlebars show the same notice and share one confirm/download flow.
        CompactView.UpdateRequested += UpdatePill_UpdateRequested;
        CompactView.ProcessGrid.SelectionChanged += ProcGrid_SelectionChanged;
        CompactView.ProcessGrid.Sorting += ProcGrid_Sorting;
        CompactView.ProcessGrid.PreviewMouseRightButtonDown += CompactGrid_PreviewMouseRightButtonDown;
        CompactView.ProcessGrid.PreviewKeyDown += ProcGrid_PreviewKeyDown;
        CyberManagerWindowChrome.Apply(this, 8);
        DpiChanged += MainWindow_DpiChanged;
        Loaded += OnLoaded;
        Closing += OnClosing;
        IsVisibleChanged += OnVisibilityChanged;
        StateChanged += OnWindowStateChanged;
        Closed += OnClosed;
        _timer.Interval = TimeSpan.FromMilliseconds(App.Settings.RefreshIntervalMs);
        _timer.Tick += (_, _) => _ = RefreshAsync(cancellationToken: _lifetimeCts.Token);
        _diskTimer.Interval = DiskMetricsCollector.SampleInterval;
        _diskTimer.Tick += (_, _) => _ = RefreshDiskMetricsAsync();
        // The disk lamp needs its own cadence: at the metrics interval it could only change
        // twice a second, which is why the earlier LED felt slow.
        _diskActivityTimer.Interval = DiskMetricsCollector.ActivityInterval;
        _diskActivityTimer.Tick += (_, _) => _ = RefreshDiskActivityAsync();
        InitializeGpuSampling();
        PerformanceTabContent.GpuSummaryActivityChanged += UpdateGpuSamplingState;
        _searchDebounceTimer.Interval = TimeSpan.FromMilliseconds(150);
        _searchDebounceTimer.Tick += (_, _) => { _searchDebounceTimer.Stop(); ApplySortingAndFilter(); };
        _searchHistoryTimer.Interval = TimeSpan.FromMilliseconds(750);
        _searchHistoryTimer.Tick += (_, _) =>
        {
            _searchHistoryTimer.Stop();
            CommitSearchHistory(_pendingSearch);
        };
        _settingsSaveTimer.Interval = TimeSpan.FromMilliseconds(350);
        _settingsSaveTimer.Tick += async (_, _) =>
        {
            _settingsSaveTimer.Stop();
            await App.Settings.SaveAsync(_lifetimeCts.Token);
        };
        SettingsTabContent.HotkeyChangeRequested += SettingsView_HotkeyChangeRequested;
        SettingsTabContent.WidgetHotkeyChangeRequested += SettingsView_WidgetHotkeyChangeRequested;
        SettingsTabContent.DefaultsReset += SettingsView_DefaultsReset;
        SettingsTabContent.WelcomeGuideRequested += () => ShowOnboarding(isReplay: true);
        SettingsTabContent.SettingsChanged += SyncUiFromSettings;
        StartupTabContent.FilterPreferenceChanged += filter =>
        {
            App.Settings.StartupFilter = filter;
            ThrottledSaveSettings();
        };
        StartupTabContent.RestoreFilterPreference(App.Settings.StartupFilter);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = true;
        StartResourceAlerts();
        try
        {
            PrepareServicesMeasurement();
            ApplyStoredSorting();
            ApplyLanguage();
            ApplyTheme();
            ApplyColumnVisibility();
            SyncSearchFromSettings();
            SetGroupByApp(App.Settings.GroupProcesses);
            SetSystemFilterControls(App.Settings.HideSystemProcesses);
            ApplyModePinState();
            SetHeavyFilterControls(App.Settings.HeavyProcessesOnly);
            SyncCategoryFilterRadio();
            UpdateCategoryChips();
            KillBtn.IsEnabled = CanEndProcessSelection(Selected);
            SetRowFontSize(App.Settings.RowFontSize > 0 ? App.Settings.RowFontSize : 13, persist: false);
            SetStatus(Strings.T("Ready"));
            ApplyViewMode(App.Settings.CompactMode, restoreBounds: true);

            // Setup System Tray
            _trayService.Initialize(
                this,
                ToggleTrayVisibility,
                OpenSystemInfoFromTray,
                () => _ = RefreshAsync(force: true, cancellationToken: _lifetimeCts.Token),
                ToggleMetricsWidget,
                OpenSettingsFromTray,
                OpenAboutFromTray,
                CheckForUpdatesFromShell,
                ExitApplication,
                () => ShowTrayPinTip(automatic: false),
                OpenKeyboardShortcutsFromTray,
                onShow: ShowFromTray);

            // Single instance: a second launch broadcasts a wake-up that lands on this
            // window's message loop. Surfacing through the shared entry point keeps the
            // behaviour identical to the tray icon, including when minimized or hidden.
            App.SingleInstance.Attach(this);
            App.SingleInstance.ActivationRequested += () => Dispatcher.BeginInvoke(ShowFromTray);

            // Register Global Hotkeys. Both failures surface the existing unavailable status
            // so a duplicate or reserved widget shortcut never fails silently.
            if (!_hotkeyService.Register(this, GlobalHotkeyService.MainHotkeyId, App.Settings.GlobalHotkey))
            {
                SetStatus(Strings.T("GlobalHotkeyUnavailable"));
            }
            if (!_hotkeyService.Register(this, GlobalHotkeyService.WidgetHotkeyId, App.Settings.WidgetHotkey))
            {
                SetStatus(Strings.T("GlobalHotkeyUnavailable"));
            }
            _hotkeyService.HotkeyPressed += OnGlobalHotkeyPressed;

            // Restore the floating widget when it was left open.
            if (App.Settings.WidgetVisible)
            {
                SetMetricsWidgetVisible(true);
            }

            // Start Minimized Check (keep window visible during first-run onboarding)
            var args = Environment.GetCommandLineArgs();
            if (!_servicesMeasurementRequested && App.Settings.OnboardingCompleted &&
                (App.Settings.StartMinimized || args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase))))
            {
                Hide();
            }

            if (App.Settings.AutoCheckForUpdates)
                _ = CheckForUpdatesOnStartupAsync();

            if (!App.Settings.OnboardingCompleted)
            {
                Dispatcher.BeginInvoke(
                    () => ShowOnboarding(isReplay: false),
                    System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
            else if (!App.Settings.HasSeenTrayPinTip)
            {
                ScheduleTrayPinTip();
            }

            _ = RefreshAsync(cancellationToken: _lifetimeCts.Token);
            UpdateTimerState();
        }
        catch (Exception ex)
        {
            SetStatus(Strings.T("InitError", ex.Message));
        }
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            // A user-driven close (X button, Alt+F4, taskbar close) always asks what to do
            // first, unless the choice has already been remembered. An explicit exit coming
            // from the tray menu or a shutdown skips the question entirely.
            if (!_isExplicitExit && !_isCloseDialogOpen)
            {
                e.Cancel = true;
                RequestCloseFromUser();
                return;
            }

            ClearSearchState();
            SaveCurrentWindowBounds();
            App.Settings.Save();

            if (App.Settings.MinimizeToTrayOnClose && !_isExplicitExit)
            {
                e.Cancel = true;
                Hide();
                return;
            }

            _isClosed = true;
            ServicesTabContent.Shutdown();
            _alertTimer.Stop();
            _alertPresenter.Dispose();
            _timer.Stop();
            StopGpuSampling();
            _diskTimer.Stop();
            _searchDebounceTimer.Stop();
            _searchHistoryTimer.Stop();
            _settingsSaveTimer.Stop();
            _lifetimeCts.Cancel();
            _updateNotice?.Close();
            _trayPinTipTimer?.Stop();
            _trayPinTipWindow?.Close();
            _hotkeyService.Dispose();
            _trayService.Dispose();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Close error: {ex}");
        }
    }

    /// <summary>
    /// Handles a close request coming from the user. When a choice has been remembered the
    /// stored action is applied directly; otherwise the close dialog is shown and its
    /// result is honored.
    /// </summary>
    private void RequestCloseFromUser()
    {
        if (_isCloseDialogOpen) return;

        var remembered = CloseWindowDialog.ReadRememberedAction(App.Settings);
        if (remembered != null)
        {
            ApplyCloseAction(remembered.Value);
            return;
        }

        _isCloseDialogOpen = true;
        CloseWindowAction action;
        try
        {
            var dlg = new CloseWindowDialog { Owner = this };
            ModalBackdrop.ShowModal(dlg);
            action = dlg.ChosenAction;
        }
        finally
        {
            _isCloseDialogOpen = false;
        }

        ApplyCloseAction(action);
    }

    /// <summary>Applies the outcome of the close dialog.</summary>
    private void ApplyCloseAction(CloseWindowAction action)
    {
        switch (action)
        {
            case CloseWindowAction.MinimizeToTray:
                // The explicit choice wins over the "send to tray on close" setting.
                ClearSearchState();
                SaveCurrentWindowBounds();
                App.Settings.Save();
                Hide();
                break;

            case CloseWindowAction.Quit:
                ExitApplication();
                break;

            default:
                // Cancel: leave the window open.
                break;
        }
    }

    private void OnVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!_isLoaded || _isClosed) return;

        if (IsVisible && WindowState != WindowState.Minimized)
        {
            _ = RefreshAsync(cancellationToken: _lifetimeCts.Token);
        }

        // The process list has nothing to show while hidden, but the floating widget may still
        // be on screen, so the timer state is recomputed rather than unconditionally stopped.
        UpdateTimerState();
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (!_isLoaded || _isClosed) return;

        if (WindowState == WindowState.Minimized &&
            App.Settings.MinimizeToTrayOnMinimize &&
            IsVisible)
        {
            Hide();
            return;
        }

        UpdateMaximizeButtonIcon();
        if (IsVisible && WindowState != WindowState.Minimized)
        {
            _ = RefreshAsync(cancellationToken: _lifetimeCts.Token);
        }

        UpdateTimerState();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _isClosed = true;
        ServicesTabContent.Shutdown();
        StopGpuSampling();
        _timer.Stop();
        _diskTimer.Stop();
        _diskActivityTimer.Stop();
        _diskCollector.Dispose();
        _searchDebounceTimer.Stop();
        _searchHistoryTimer.Stop();
        _settingsSaveTimer.Stop();
        _lifetimeCts.Cancel();
        _alertPresenter.Dispose();
        _metricsWidget?.Close();
        _lifetimeCts.Dispose();
    }

    private void ApplyViewMode(bool compact, bool restoreBounds)
    {
        // The panel is anchored to the outgoing mode's search bar; never let it
        // float into the other layout.
        CloseSearchHistoryPopup();

        var changingMode = !restoreBounds && _isCompactMode != compact;
        var transitionArea = changingMode ? MonitorPlacement.GetNearestWorkArea(this) : Rect.Empty;
        var transitionBounds = new Rect(Left, Top, Math.Max(1, ActualWidth), Math.Max(1, ActualHeight));
        if (changingMode)
        {
            SaveCurrentWindowBounds();
            if (WorkAreaMaximize.IsFilled(this)) WorkAreaMaximize.Restore(this, restoreBounds: false);
        }

        _isCompactMode = compact;
        App.Settings.CompactMode = compact;
        ApplyModePinState();

        if (compact)
        {
            if (WorkAreaMaximize.IsFilled(this))
            {
                WorkAreaMaximize.Restore(this);
            }
            WindowState = WindowState.Normal;
            if (restoreBounds)
            {
                MinWidth = 500;
                MinHeight = 220;
                RestoreWindowBounds(compact: true);
            }
            else if (changingMode)
            {
                ApplyTransitionBounds(compact, transitionBounds, transitionArea);
            }

            FullTitleBar.Visibility = Visibility.Collapsed;
            ProcessesTabContent.Visibility = Visibility.Collapsed;
            PerformanceTabContent.Visibility = Visibility.Collapsed;
            StartupTabContent.Visibility = Visibility.Collapsed;
            ServicesTabContent.Visibility = Visibility.Collapsed;
            SettingsTabContent.Visibility = Visibility.Collapsed;
            PerformanceTabContent.Deactivate();
            CompactViewHost.Visibility = Visibility.Visible;
        }
        else
        {
            if (restoreBounds)
            {
                MinWidth = 900;
                MinHeight = 520;
                RestoreWindowBounds(compact: false);
            }
            else if (changingMode)
            {
                ApplyTransitionBounds(compact, transitionBounds, transitionArea);
                if (App.Settings.MainWindowMaximized) WorkAreaMaximize.Fill(this);
            }

            FullTitleBar.Visibility = Visibility.Visible;
            CompactViewHost.Visibility = Visibility.Collapsed;
            SelectTab(CurrentTab);
        }

        AttachMoreMenuToActiveView();
        UpdateGpuSamplingState();
        ApplySortingAndFilter();
        CompactView.RowFontSize = Math.Clamp(App.Settings.RowFontSize, 11, 17);
        CompactView.SelectedItem = Selected;
        KeepWindowInWorkArea();
        UpdateMaximizeButtonIcon();
        if (_contextMenuOpen)
        {
            KeepContextTargetVisible();
        }
        // The footer disk lamp comes and goes with compact mode.
        UpdateTimerState();
        if (!restoreBounds)
        {
            SaveCurrentWindowBounds();
            ThrottledSaveSettings();
        }
    }

    private void KeepWindowInWorkArea()
    {
        if (WindowState != WindowState.Normal) return;

        // A saved position may point at a monitor that is gone (unplugged, rearranged, or a
        // different DPI layout). When the top-left corner no longer falls on any monitor, recenter
        // on the primary one so the window cannot open where the user cannot reach it.
        if (!MonitorPlacement.IsPointOnAnyMonitor(this, Left, Top))
        {
            var primary = SystemParameters.WorkArea;
            Width = Math.Min(Width, primary.Width);
            Height = Math.Min(Height, primary.Height);
            Left = primary.Left + Math.Max(0, (primary.Width - Width) / 2);
            Top = primary.Top + Math.Max(0, (primary.Height - Height) / 2);
            return;
        }

        var workArea = MonitorPlacement.GetNearestWorkArea(this);
        if (workArea.Width <= 0 || workArea.Height <= 0) return;

        // A minimum size larger than the current monitor can make it impossible
        // to keep the full window on-screen, so lower it for this monitor.
        MinWidth = Math.Min(MinWidth, workArea.Width);
        MinHeight = Math.Min(MinHeight, workArea.Height);
        Width = Math.Min(Width, workArea.Width);
        Height = Math.Min(Height, workArea.Height);

        Left = Math.Clamp(Left, workArea.Left, Math.Max(workArea.Left, workArea.Right - Width));
        Top = Math.Clamp(Top, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - Height));
    }

    private void ApplyTransitionBounds(bool compact, Rect current, Rect workArea)
    {
        if (workArea.IsEmpty || workArea.Width <= 0 || workArea.Height <= 0) workArea = SystemParameters.WorkArea;
        var minimum = compact ? new Size(500, 220) : new Size(900, 520);
        var requested = compact
            ? new Size(Math.Max(0, App.Settings.CompactWindowWidth), Math.Max(0, App.Settings.CompactWindowHeight))
            : new Size(Math.Max(0, App.Settings.MainWindowWidth), Math.Max(0, App.Settings.MainWindowHeight));
        var bounds = WindowModePlacement.Resolve(current, requested, workArea, minimum);
        // Place before increasing the minimum size: growing at a monitor edge
        // must not make Windows adopt the neighbouring monitor's DPI first.
        Left = bounds.Left;
        Top = bounds.Top;
        MinWidth = Math.Min(minimum.Width, workArea.Width);
        MinHeight = Math.Min(minimum.Height, workArea.Height);
        Width = bounds.Width;
        Height = bounds.Height;
    }

    private void RestoreWindowBounds(bool compact)
    {
        if (compact)
        {
            if (double.IsFinite(App.Settings.CompactWindowWidth) && App.Settings.CompactWindowWidth >= MinWidth)
                Width = App.Settings.CompactWindowWidth;
            if (double.IsFinite(App.Settings.CompactWindowHeight) && App.Settings.CompactWindowHeight >= MinHeight)
                Height = App.Settings.CompactWindowHeight;
            if (double.IsFinite(App.Settings.CompactWindowLeft) && double.IsFinite(App.Settings.CompactWindowTop))
            {
                Left = App.Settings.CompactWindowLeft;
                Top = App.Settings.CompactWindowTop;
            }

            WindowState = WindowState.Normal;
            return;
        }

        if (double.IsFinite(App.Settings.MainWindowWidth) && App.Settings.MainWindowWidth >= MinWidth)
            Width = App.Settings.MainWindowWidth;
        if (double.IsFinite(App.Settings.MainWindowHeight) && App.Settings.MainWindowHeight >= MinHeight)
            Height = App.Settings.MainWindowHeight;
        if (double.IsFinite(App.Settings.MainWindowLeft) && double.IsFinite(App.Settings.MainWindowTop))
        {
            Left = App.Settings.MainWindowLeft;
            Top = App.Settings.MainWindowTop;
        }

        WindowState = App.Settings.MainWindowMaximized
            ? WindowState.Maximized
            : WindowState.Normal;
    }

    private void SaveCurrentWindowBounds()
    {
        if (_isCompactMode)
        {
            if (WindowState == WindowState.Normal && !WorkAreaMaximize.IsFilled(this))
            {
                App.Settings.CompactWindowLeft = Left;
                App.Settings.CompactWindowTop = Top;
                App.Settings.CompactWindowWidth = Width;
                App.Settings.CompactWindowHeight = Height;
            }

            App.Settings.CompactWindowBoundsSaved = true;
            return;
        }

        if (WorkAreaMaximize.IsFilled(this) || WindowState == WindowState.Maximized)
        {
            App.Settings.MainWindowMaximized = true;
            App.Settings.MainWindowBoundsSaved = true;
            return;
        }

        if (WindowState == WindowState.Normal)
        {
            App.Settings.MainWindowLeft = Left;
            App.Settings.MainWindowTop = Top;
            App.Settings.MainWindowWidth = Width;
            App.Settings.MainWindowHeight = Height;
            App.Settings.MainWindowMaximized = false;
        }
        else if (WindowState == WindowState.Maximized)
        {
            App.Settings.MainWindowMaximized = true;
        }

        App.Settings.MainWindowBoundsSaved = true;
    }

    private void SetStatus(string status, string? toolTip = null, string? compactStatus = null)
    {
        FooterText.Text = status;
        FooterText.ToolTip = toolTip;
        CompactView.SetStatus(compactStatus ?? status);
        CompactView.SetStatusToolTip(toolTip);
    }

    /// <summary>
    /// Refreshes both metric card tooltips. The cards show a percentage and a sparkline, so the
    /// tooltip carries the absolute figures the cards cannot fit — the CPU model, the installed and
    /// used memory — plus the click affordance that opens System Information. The content is
    /// updated in place rather than rebuilt, so a tooltip that is already open keeps ticking along.
    /// </summary>
    private void UpdateMetricToolTips()
    {
        var cpuModel = string.IsNullOrWhiteSpace(_lastCpuModel) ? Strings.T("Unknown") : _lastCpuModel;
        var hint = $"{Strings.T("CpuHistory")} ({Strings.T("OpenSystemInfoTip")})";
        _cpuTip.SetContent(
            Strings.T("Cpu"),
            $"{_lastCpuPercent:F1}%",
            UsageHeat.Solid(_lastCpuPercent, UsageHeat.FromResource("CpuColor", CpuFallback)),
            $"{Strings.T("CpuModel")}: {cpuModel}",
            hint);

        _ramTip.SetContent(
            Strings.T("Ram"),
            $"{_lastRamPercent:F1}%",
            UsageHeat.Solid(_lastRamPercent, UsageHeat.FromResource("RamColor", RamFallback)),
            _lastTotalRamGb > 0
                ? $"{Strings.T("TotalRam", _lastTotalRamGb)}\n{Strings.T("MemTotal", _lastUsedRamGb)}"
                : string.Empty,
            $"{Strings.T("MemoryHistory")} ({Strings.T("OpenSystemInfoTip")})");
    }

    /// <summary>
    /// The metrics timer must run whenever something on screen is showing the samples: the main
    /// window itself, or the floating widget while the main window sits in the tray.
    /// </summary>
    private bool ShouldSampleMetrics =>
        (IsVisible && WindowState != WindowState.Minimized) || _metricsWidget?.IsVisible == true;

    private void UpdateTimerState()
    {
        if (_isClosed) return;
        UpdateGpuSamplingState();

        if (ShouldSampleMetrics)
        {
            _timer.Start();
            if (!_diskTimer.IsEnabled)
            {
                _diskTimer.Start();
                _ = RefreshDiskMetricsAsync();
            }
        }
        else
        {
            _timer.Stop();
            _diskTimer.Stop();
        }

        // The activity probe only runs while a lamp is on screen; otherwise it is stopped and
        // the lamps go dark instead of freezing on their last colour.
        if (ShouldSampleDiskActivity)
        {
            if (!_diskActivityTimer.IsEnabled) _diskActivityTimer.Start();
        }
        else
        {
            StopDiskActivitySampling();
        }
    }

    // The full card, the compact footer chip, or the widget's expanded/compact layout: every
    // main-window mode shows a lamp whenever the window is visible, and the minimal widget does not.
    private bool ShouldSampleDiskActivity =>
        (IsVisible && WindowState != WindowState.Minimized) ||
        _metricsWidget?.ShowsDiskLamp == true;

    private void StopDiskActivitySampling()
    {
        _diskActivityTimer.Stop();
        CompactView.SetDiskActivity(default);
        DiskMetricCard.SetActivity(default);
        _metricsWidget?.SetDiskActivity(default);
    }

    private async Task RefreshDiskActivityAsync()
    {
        if (_isClosed || Interlocked.Exchange(ref _diskActivityInFlight, 1) != 0) return;
        try
        {
            // Same reason as the metrics sample: driver queries can block, so they stay off the UI thread.
            var reading = await Task.Run(_diskCollector.SampleActivity);
            if (!_isClosed) ApplyDiskActivity(reading);
        }
        catch (ObjectDisposedException) when (_isClosed) { }
        catch (Exception ex)
        {
            // Ten probes a second would flood the log; stop until the next timer recomputation.
            Trace.TraceError("Disk activity probe failed: {0}", ex);
            if (!_isClosed) StopDiskActivitySampling();
        }
        finally { Interlocked.Exchange(ref _diskActivityInFlight, 0); }
    }

    private void ApplyDiskActivity(DiskActivityReading reading)
    {
        if (IsVisible)
        {
            CompactView.SetDiskActivity(reading);
            DiskMetricCard.SetActivity(reading);
        }
        if (_metricsWidget is { ShowsDiskLamp: true } widget) widget.SetDiskActivity(reading);
    }

    private async Task RefreshDiskMetricsAsync()
    {
        if (_isClosed || Interlocked.Exchange(ref _diskRefreshInFlight, 1) != 0) return;
        try
        {
            // Device discovery and driver queries can block. Keep collection off the UI thread.
            var snapshot = await Task.Run(_diskCollector.Sample);
            if (!_isClosed) ApplyDiskMetrics(snapshot);
        }
        catch (ObjectDisposedException) when (_isClosed) { }
        catch (Exception ex)
        {
            Trace.TraceError("Disk telemetry failed: {0}", ex);
            if (!_isClosed) ApplyDiskMetrics(new() { Status = DiskMetricsStatus.Unavailable });
        }
        finally { Interlocked.Exchange(ref _diskRefreshInFlight, 0); }
    }

    private void ApplyDiskMetrics(DiskTelemetrySnapshot snapshot)
    {
        _diskSnapshot = snapshot;
        ProcessHardwareOverview.UpdateStorage(snapshot.TotalCapacityBytes);
        DiskMetricCard.UpdateMetrics(snapshot);
        CompactView.UpdateDiskMetrics(snapshot);
        PerformanceTabContent.UpdateDiskMetrics(snapshot);
        _metricsWidget?.UpdateDiskMetrics(snapshot);
    }

    private void DiskActivity_Click(object sender, RoutedEventArgs e) => OpenDiskPerformance();

    private void FullToolbar_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (FullMetricsPanel is null || FullActionPanel is null) return;
        ResponsiveMetricsToolbar.Arrange(FullToolbar, FullSearchBar, FullMetricsPanel, FullActionPanel);
    }

    private void OpenDiskPerformance()
    {
        ShowFromTray();
        NavigateToTab(MainTab.Performance, "Disks");
    }

    private void ToggleMetricsWidget() => SetMetricsWidgetVisible(_metricsWidget?.IsVisible != true);

    /// <summary>
    /// Shows or hides the floating widget and keeps the button, the tray check mark and the
    /// persisted setting in sync.
    /// </summary>
    private void SetMetricsWidgetVisible(bool visible)
    {
        if (_isClosed) return;

        if (visible)
        {
            EnsureMetricsWidget();
            _metricsWidget!.Show();
        }
        else
        {
            _metricsWidget?.Hide();
        }

        App.Settings.WidgetVisible = visible;
        WidgetToggleBtn.IsChecked = visible;
        CompactView.SetWidgetVisible(visible);
        UpdateWidgetToggleHint();
        _trayService.SetWidgetChecked(visible);
        ThrottledSaveSettings();
        UpdateTimerState();

        // Seed the widget right away instead of waiting for the next timer tick. With the main
        // window hidden this only refreshes the metrics, not the process list.
        if (visible) _ = RefreshAsync(cancellationToken: _lifetimeCts.Token);
    }

    private void EnsureMetricsWidget()
    {
        if (_metricsWidget != null) return;

        var widget = new FloatingMetricsWindow();
        widget.CloseRequested += () => SetMetricsWidgetVisible(false);
        widget.AlwaysOnTopChanged += onTop =>
        {
            if (_isClosed) return;

            App.Settings.WidgetAlwaysOnTop = onTop;
            widget.ApplyAlwaysOnTop(onTop);
            ThrottledSaveSettings();
        };
        widget.LayoutModeChanged += (layout, monitorName, screenSize) =>
        {
            if (_isClosed) return;

            App.Settings.SetWidgetLayout(monitorName, layout, screenSize);
            ThrottledSaveSettings();
            // The disk lamp is hidden only in the widget's minimal layout; the probe follows the layout.
            UpdateTimerState();
        };
        widget.MetricVisibilityChanged += (_, _) =>
        {
            if (_isClosed) return;

            ThrottledSaveSettings();
            // Hiding the disk row or compact lamp removes the last disk indicator on screen.
            UpdateTimerState();
        };
        // The widget hides and shows on its own (tray, close button); the probe must follow.
        widget.IsVisibleChanged += (_, _) =>
        {
            if (!_isClosed) UpdateTimerState();
        };
        widget.PositionChanged += (left, top) =>
        {
            if (_isClosed) return;

            App.Settings.WidgetLeft = left;
            App.Settings.WidgetTop = top;
            App.Settings.WidgetBoundsSaved = true;
            ThrottledSaveSettings();
        };
        widget.MenuActionRequested += OnMetricsWidgetMenuAction;
        widget.UpdateDiskMetrics(_diskSnapshot);

        _metricsWidget = widget;
    }

    private void OnMetricsWidgetMenuAction(WidgetMenuAction action)
    {
        switch (action)
        {
            case WidgetMenuAction.ShowMainWindow:
                ShowFromTray();
                break;
            case WidgetMenuAction.SystemInformation:
                OpenSystemInfoFromTray();
                break;
            case WidgetMenuAction.CpuPerformance:
                ShowFromTray();
                NavigateToTab(MainTab.Performance, "Cpu");
                break;
            case WidgetMenuAction.MemoryPerformance:
                ShowFromTray();
                NavigateToTab(MainTab.Performance, "Memory");
                break;
            case WidgetMenuAction.GpuPerformance:
                ShowFromTray();
                NavigateToTab(MainTab.Performance, "Summary");
                break;
            case WidgetMenuAction.DiskPerformance:
                OpenDiskPerformance();
                break;
            case WidgetMenuAction.Settings:
                OpenSettingsFromTray();
                break;
            case WidgetMenuAction.About:
                // The pinned widget must not cover the About dialog it opens.
                var aboutWidget = _metricsWidget;
                if (aboutWidget != null) aboutWidget.Topmost = false;
                try { OpenAboutFromTray(); }
                finally { if (!_isClosed && aboutWidget != null) aboutWidget.Topmost = App.Settings.WidgetAlwaysOnTop; }
                break;
            case WidgetMenuAction.Exit:
                ExitApplication();
                break;
        }
    }

    private static string FormatHotkeyForDisplay(string hotkey) =>
        string.Join(
            "+",
            hotkey.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private async Task RefreshAsync(bool force = false, CancellationToken cancellationToken = default)
    {
        if (_isClosed || Interlocked.Exchange(ref _refreshInFlight, 1) == 1) return;
        try
        {
            // When detection is frozen the process list keeps its last snapshot, but the
            // system metrics (CPU / RAM) must keep updating so the gauges stay live. An
            // explicit refresh (button, F5, tray menu) passes force: true so it always
            // collects the current state, even while frozen.
            //
            // Collecting the process list is also wasted work while it is off screen, which is
            // the case when the app sits in the tray with only the floating widget visible.
            var listOnScreen = IsVisible && WindowState != WindowState.Minimized &&
                (_isCompactMode || CurrentTab == MainTab.Processes);
            if (force || (!_detectionPaused && listOnScreen))
            {
                if (_all.Count == 0)
                {
                    SetStatus(Strings.T("CollectingProcesses"));
                }

                var now = DateTime.UtcNow;
                foreach (var kv in _newProcessHighlights)
                {
                    if (kv.Value < now) _newProcessHighlights.TryRemove(kv.Key, out _);
                }

                foreach (var kv in _exitingProcesses)
                {
                    if (kv.Value.Expires < now)
                    {
                        _exitingProcesses.TryRemove(kv.Key, out _);
                        _lastKnownProcesses.Remove(kv.Key);
                    }
                }

                var data = await _collector.CollectAsync(cancellationToken);
                var liveProcesses = _terminatedProcesses.FilterSnapshot(data);
                _suspendedProcesses.Apply(liveProcesses);

                if (!_hasInitializedKnownProcesses)
                {
                    foreach (var p in liveProcesses)
                    {
                        var id = new ProcessIdentity(p.Pid, p.StartTime);
                        _knownProcesses.Add(id);
                        _lastKnownProcesses[id] = p;
                    }
                    _hasInitializedKnownProcesses = true;
                }
                else
                {
                    var currentIdentities = new HashSet<ProcessIdentity>(liveProcesses.Count);
                    foreach (var p in liveProcesses)
                    {
                        var identity = new ProcessIdentity(p.Pid, p.StartTime);
                        currentIdentities.Add(identity);

                        _exitingProcesses.TryRemove(identity, out _);

                        if (!_knownProcesses.Contains(identity))
                        {
                            if (App.Settings.HighlightNewProcesses && p.Pid > 4)
                            {
                                _newProcessHighlights[identity] = now.AddSeconds(2.0);
                            }
                            _knownProcesses.Add(identity);
                        }

                        _lastKnownProcesses[identity] = p;

                        if (_newProcessHighlights.TryGetValue(identity, out var expires) && expires > now)
                        {
                            p.IsNewlyCreated = true;
                        }
                    }

                    // Processes that were known but are missing from live collection enter the exiting phase
                    foreach (var knownId in _knownProcesses)
                    {
                        if (!currentIdentities.Contains(knownId) && !_exitingProcesses.ContainsKey(knownId))
                        {
                            if (knownId.Pid > 4 && _lastKnownProcesses.TryGetValue(knownId, out var lastInfo))
                            {
                                var exitingCopy = new ProcessInfo
                                {
                                    Pid = lastInfo.Pid,
                                    ParentPid = lastInfo.ParentPid,
                                    Name = lastInfo.Name,
                                    FriendlyName = lastInfo.FriendlyName,
                                    ExePath = lastInfo.ExePath,
                                    UserName = lastInfo.UserName,
                                    Status = "Exited",
                                    IsTerminating = true,
                                    CpuPercent = 0,
                                    WorkingSetBytes = lastInfo.WorkingSetBytes,
                                    PrivateBytes = lastInfo.PrivateBytes,
                                    ThreadCount = lastInfo.ThreadCount,
                                    StartTime = lastInfo.StartTime,
                                    Priority = lastInfo.Priority,
                                    MainWindowTitle = lastInfo.MainWindowTitle
                                };
                                _exitingProcesses[knownId] = (exitingCopy, now.AddSeconds(1.8));
                            }
                        }
                    }

                    _knownProcesses.RemoveWhere(id => !currentIdentities.Contains(id));
                    var toClean = _lastKnownProcesses.Keys
                        .Where(id => !currentIdentities.Contains(id) && !_exitingProcesses.ContainsKey(id))
                        .ToList();
                    foreach (var id in toClean) _lastKnownProcesses.Remove(id);
                }

                _all = liveProcesses
                    .Concat(_exitingProcesses.Values.Select(v => v.Info))
                    .ToList();

                _lastLoadError = null;
                _hasLoadedOnce = true;
                if (GpuColumnsVisible)
                    foreach (var process in _all) process.GpuUsage = _gpuSnapshot?.ForProcess(process);
                ApplySortingAndFilter();
                SetListLoading(false);
            }

            var sysMetrics = SystemMetricsCollector.Instance.Sample(_all.Count);
            ProcessHardwareOverview.UpdateMetrics(sysMetrics);
            var (cpuHistory, cpuKernelHistory) = SystemMetricsCollector.Instance.GetCpuHistory();
            var (ramGbHistory, ramPctHistory) = SystemMetricsCollector.Instance.GetRamHistory();

            CpuSparkline.UpdateHistory(cpuHistory, cpuKernelHistory, sysMetrics, _timer.Interval);
            CpuSparklineText.Text = $"{sysMetrics.CpuTotalPercent:F1}%";
            CompactView.SetSystemMetrics(
                sysMetrics.CpuTotalPercent,
                sysMetrics.MemoryLoadPercent,
                sysMetrics.UsedRamGb,
                sysMetrics.CpuModelName,
                sysMetrics.TotalRamGb);

            RamSparkline.UpdateHistory(ramPctHistory, null, sysMetrics, _timer.Interval);
            RamSparklineText.Text = $"{sysMetrics.MemoryLoadPercent:F1}%";

            if (!_isCompactMode && CurrentTab == MainTab.Performance && IsVisible && WindowState != WindowState.Minimized)
                PerformanceTabContent.UpdateMetrics();

            _lastUsedRamGb = sysMetrics.UsedRamGb;
            _lastTotalRamGb = sysMetrics.TotalRamGb;
            _lastRamPercent = sysMetrics.MemoryLoadPercent;
            _lastCpuPercent = sysMetrics.CpuTotalPercent;
            _lastCpuModel = sysMetrics.CpuModelName ?? "";

            // Heat tint over each card's theme background, so the cards warm up towards red as the
            // machine fills instead of staying a flat colour. The compact pills share the ramp.
            CpuHeatOverlay.Background = UsageHeat.Tint(_lastCpuPercent, UsageHeat.FromResource("CpuColor", CpuFallback));
            RamHeatOverlay.Background = UsageHeat.Tint(_lastRamPercent, UsageHeat.FromResource("RamColor", RamFallback));
            UpdateMetricToolTips();

            if (_metricsWidget is { IsVisible: true } widget)
            {
                widget.UpdateMetrics(
                    sysMetrics.CpuTotalPercent,
                    sysMetrics.CpuUserPercent,
                    sysMetrics.CpuKernelPercent,
                    cpuHistory,
                    cpuKernelHistory,
                    sysMetrics.MemoryLoadPercent,
                    ramPctHistory,
                    sysMetrics.UsedRamGb,
                    sysMetrics.AvailableRamGb,
                    sysMetrics.TotalRamGb,
                    sysMetrics.CpuModelName,
                    sysMetrics,
                    _timer.Interval);
            }

            // The footer pill shows the process count only. CPU and RAM already have their own
            // cards and sparklines above, so repeating them here (with a different RAM unit)
            // was redundant and crowded the status line into the controls on the right.
            StatsText.Text = Strings.T("ProcessesCount", _all.Count);
            UpdateCategoryChips();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            // Keep the last valid snapshot visible instead of showing a blank list
            // when a transient NT query or permission error occurs. The loader is dismissed
            // either way: a failure is an answer, and leaving the spinner running would hide
            // the error behind an endless "collecting processes" message.
            var message = $"{Strings.T("RefreshFailed")}: {ex.Message}";
            _lastLoadError = message;
            _hasLoadedOnce = true;
            SetListLoading(false);
            UpdateEmptyState();
            SetStatus(message, message);
            Debug.WriteLine($"Refresh error: {ex}");
        }
        finally
        {
            Volatile.Write(ref _refreshInFlight, 0);
        }
    }

    private void SystemInfo_Click(object sender, RoutedEventArgs e)
    {
        string? sub = null;
        if (sender == ProcessHardwareOverview) sub = "Summary";
        if (sender == CpuSparklineBorder || sender == CpuSparkline) sub = "Cpu";
        else if (sender == RamSparklineBorder || sender == RamSparkline) sub = "Memory";
        NavigateToTab(MainTab.Performance, sub);
    }

    private void CpuCardSysInfo_Click(object sender, RoutedEventArgs e) =>
        NavigateToTab(MainTab.Performance, "Cpu");

    private void RamCardSysInfo_Click(object sender, RoutedEventArgs e) =>
        NavigateToTab(MainTab.Performance, "Memory");

    private void MetricsWidgetItem_Click(object sender, RoutedEventArgs e) => ToggleMetricsWidget();

    /// <summary>
    /// Reflects the widget state each time one of the metrics card menus opens. A checkable menu
    /// item keeps its own state, so it has to be resynced from the real window instead of trusted.
    /// </summary>
    private void MetricsCardMenu_Opened(object sender, RoutedEventArgs e)
    {
        var visible = _metricsWidget?.IsVisible == true;
        CpuMenuWidgetItem.IsChecked = visible;
        RamMenuWidgetItem.IsChecked = visible;
        DiskMenuWidgetItem.IsChecked = visible;

        // Same acrylic surface as the More menu; without the blur the glass
        // background read as plain translucency over the cards behind it.
        if (sender is ContextMenu menu &&
            PresentationSource.FromVisual(menu) is HwndSource source && source.Handle != IntPtr.Zero)
        {
            MenuGlassEffect.UseTransparentBackdrop(source.Handle);
        }
    }

    private void SystemInfoBorder_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space)
        {
            e.Handled = true;
            SystemInfo_Click(sender, e);
        }
    }



    private void GroupChevron_MouseDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement fe && fe.DataContext is ProcessInfo p && p.IsGroupParent)
        {
            if (_expandedGroups.Contains(p.Name))
            {
                _expandedGroups.Remove(p.Name);
            }
            else
            {
                _expandedGroups.Add(p.Name);
            }
            ApplySortingAndFilter();
        }
    }

    private void ProcGrid_Sorting(object sender, DataGridSortingEventArgs e)
    {
        e.Handled = true;
        var sortMember = e.Column.SortMemberPath;
        if (string.IsNullOrEmpty(sortMember)) return;

        ListSortDirection newDirection;
        if (_sortColumn == sortMember)
        {
            newDirection = _sortDirection == ListSortDirection.Ascending
                ? ListSortDirection.Descending
                : ListSortDirection.Ascending;
        }
        else
        {
            newDirection = (sortMember is "CpuPercent" or "WorkingSetBytes" or "ThreadCount" or "GpuPercent" or "DiskBytesPerSecond")
                ? ListSortDirection.Descending
                : ListSortDirection.Ascending;
        }

        _sortColumn = sortMember;
        _sortDirection = newDirection;

        if (!GpuBenchmarkOverride.HasValue || !IsGpuColumn(e.Column))
        {
            App.Settings.SortColumn = _sortColumn;
            App.Settings.SortAscending = _sortDirection == ListSortDirection.Ascending;
            ThrottledSaveSettings();
        }

        UpdateSortDirections();
        ApplySortingAndFilter();
    }

    private void ApplyDiskSortColumn(string sortColumn)
    {
        if (!DiskHeaderMenu.IsDiskSortColumn(sortColumn)) return;
        var direction = string.Equals(_sortColumn, sortColumn, StringComparison.Ordinal)
            ? (_sortDirection == ListSortDirection.Ascending
                ? ListSortDirection.Descending
                : ListSortDirection.Ascending)
            : ListSortDirection.Descending;

        _sortColumn = sortColumn;
        _sortDirection = direction;
        App.Settings.SortColumn = _sortColumn;
        App.Settings.SortAscending = _sortDirection == ListSortDirection.Ascending;
        ThrottledSaveSettings();
        UpdateSortDirections();
        ApplySortingAndFilter();
    }

    private void UpdateSortDirections()
    {
        foreach (var column in ProcGrid.Columns.Concat(CompactView.ProcessGrid.Columns))
            column.SortDirection = DiskHeaderMenu.ColumnShowsSort(column, _sortColumn) ? _sortDirection : null;
        UpdateDiskSortPresentation(_sortColumn);
    }

    /// <summary>
    /// Mirrors the active Disk sort mode into both headers: the full header's small mode label,
    /// the compact tooltip and accessible state, and the checked item in the next menu opening.
    /// </summary>
    private void UpdateDiskSortPresentation(string? sortColumn)
    {
        var activeSort = sortColumn ?? string.Empty;
        if (DiskColumn.Header is DiskSortHeaderContent diskHeader)
            diskHeader.SetSortState(activeSort);
        if (FindHeaderForColumn(ProcGrid, DiskHeaderMenu.CombinedSortColumn) is { } diskCell)
        {
            AutomationProperties.SetHelpText(diskCell, DiskHeaderMenu.HeaderMenuHint);
            AutomationProperties.SetItemStatus(diskCell, DiskHeaderMenu.SortStateText(activeSort));
        }
        CompactView.ActiveSortColumn = activeSort;
    }

    private static DataGridColumnHeader? FindHeaderForColumn(DataGrid grid, string sortMemberPath) =>
        HeaderContextMenu.FindHeader(grid, sortMemberPath);

    /// <summary>
    /// Restores the column and direction the user last sorted by, so the ordering survives
    /// restarts. Runs once during load, before the first list build.
    /// </summary>
    private void ApplyStoredSorting()
    {
        if (!string.IsNullOrWhiteSpace(App.Settings.SortColumn))
        {
            _sortColumn = App.Settings.SortColumn;
        }

        _sortDirection = App.Settings.SortAscending
            ? ListSortDirection.Ascending
            : ListSortDirection.Descending;

        if (GpuBenchmarkOverride.HasValue)
        {
            _sortColumn = AppSettings.DefaultSortColumn;
            _sortDirection = ListSortDirection.Descending;
        }

        foreach (var column in ProcGrid.Columns.Concat(CompactView.ProcessGrid.Columns))
        {
            column.SortDirection = DiskHeaderMenu.ColumnShowsSort(column, _sortColumn) ? _sortDirection : null;
        }
        UpdateDiskSortPresentation(_sortColumn);
    }

    private void ApplySortingAndFilter()
    {
        var q = _pendingSearch.Trim();
        SearchHint.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;
        ClearBtn.Visibility = string.IsNullOrEmpty(q) ? Visibility.Collapsed : Visibility.Visible;

        // GPU columns exist only in the full grid, so sorting by one falls back to the default
        // sort in compact mode. The Disk column exists in both grids now.
        var compactGpuFallback = _isCompactMode && (_sortColumn is "GpuPercent" or "GpuEngineFormatted");
        var fallbackSort = compactGpuFallback;
        var effectiveSort = fallbackSort ? AppSettings.DefaultSortColumn : _sortColumn;
        var effectiveDirection = fallbackSort ? ListSortDirection.Descending : _sortDirection;
        UpdateDiskSortPresentation(effectiveSort);
        foreach (var column in CompactView.ProcessGrid.Columns)
            column.SortDirection = DiskHeaderMenu.ColumnShowsSort(column, effectiveSort) ? effectiveDirection : null;
        if (!_isCompactMode)
        {
            foreach (var column in ProcGrid.Columns)
                column.SortDirection = DiskHeaderMenu.ColumnShowsSort(column, effectiveSort) ? effectiveDirection : null;
        }
        _view = ProcessListViewModel.Build(
            _all,
            new ProcessListQuery(
                q,
                App.Settings.ShowIdleProcess,
                App.Settings.GroupProcesses,
                App.Settings.ShowSuspended,
                effectiveSort,
                effectiveDirection,
                _expandedGroups,
                App.Settings.HeavyProcessesOnly,
                HideSystemProcesses: App.Settings.HideSystemProcesses,
                CategoryFilter: App.Settings.CategoryFilter));

        UpdateCategoryChips();

        // The refresh tick rebuilds the item collection every interval, which would otherwise
        // throw away a multi-selection. Snapshot the whole selection (by PID) before the rebuild
        // and re-apply it afterwards, so a batch the user is assembling survives refreshes.
        var previousSelection = GetMultiSelection(ProcGrid);
        if (previousSelection.Count == 0)
        {
            previousSelection = GetMultiSelection(CompactView.ProcessGrid);
        }

        if (_contextMenuOpen)
        {
            _processList.UpdatePreservingOrder(_view);
            _refreshAfterContextMenu = true;

            if (_contextMenuTarget is { } target && !_view.Any(process => MatchesContextTarget(process, target)))
            {
                CloseContextMenuForUnavailableProcess();
            }
            else
            {
                KeepContextTargetVisible();
            }
        }
        else
        {
            _processList.Update(_view);
        }

        RestoreSelection(previousSelection);

        UpdateEmptyState();
        KillBtn.IsEnabled = CanEndProcessSelection(Selected);
        CompactView.SetEndTaskEnabled(CanEndProcessSelection(Selected));
        UpdateRestartControls(Selected);

        string timeStr = DateTime.Now.ToString("HH:mm:ss", CultureInfo.CurrentCulture);
        string status;
        string toolTip;
        // The compact footer is the only status line in that mode, and its pill-free layout
        // hides the process count otherwise visible in the full window, so it always gets
        // the live list count prepended.
        string compactStatus = $"{Strings.T("ProcessesCount", _view.Count)}  •  {Strings.T("Updated")} {timeStr}";
        if (!_hasLoadedOnce)
        {
            // Nothing has been collected yet, so the footer must not claim the list was just
            // updated: the loader is still on screen.
            status = Strings.T("CollectingProcesses");
            toolTip = status;
            compactStatus = status;
        }
        else if (!string.IsNullOrEmpty(q))
        {
            status = Strings.T("ProcessesShown", _view.Count, _all.Count) + $" • {Strings.T("Updated")} {timeStr}";
            toolTip = Strings.T("ProcessesFilterTip", _view.Count, _all.Count, timeStr);
        }
        else
        {
            status = $"{Strings.T("Updated")} {timeStr}";
            toolTip = App.Settings.GroupProcesses
                ? Strings.T("GroupedProcessesTip", _view.Count, _all.Count, timeStr)
                : Strings.T("NormalProcessesTip", _all.Count, timeStr);
        }

        SetStatus(status, toolTip, compactStatus);
    }

    /// <summary>
    /// Shows or hides the branded loading overlay on both process lists. Each mode hosts its own
    /// instance, so routing every change through this single call is what stops a mode switch from
    /// exposing a list that is still loading.
    /// </summary>
    private void SetListLoading(bool loading)
    {
        LoaderOverlay.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;
        CompactView.SetLoading(loading);
    }

    /// <summary>
    /// Single decision point for the "nothing to show" state of both lists. The message is only
    /// allowed to appear once a collection has completed: before that the loader owns the list
    /// area, which is what previously let the empty state race the loader on a slow start.
    /// </summary>
    private void UpdateEmptyState()
    {
        if (!_hasLoadedOnce)
        {
            EmptyStateText.Visibility = Visibility.Collapsed;
            ProcGrid.Visibility = Visibility.Collapsed;
            CompactView.SetEmptyState(false);
            return;
        }

        var message = ProcessListEmptyState.Resolve(_all.Count, _view.Count, _pendingSearch, _lastLoadError);
        if (message is null)
        {
            EmptyStateText.Visibility = Visibility.Collapsed;
            ProcGrid.Visibility = Visibility.Visible;
            CompactView.SetEmptyState(false);
            return;
        }

        EmptyStateText.Text = message;
        EmptyStateText.Visibility = Visibility.Visible;
        ProcGrid.Visibility = Visibility.Collapsed;
        CompactView.SetEmptyState(true, message);
    }

    private ProcessInfo? Selected => ProcGrid.SelectedItem as ProcessInfo;

    private void SetSelectedProcess(ProcessInfo? process)
    {
        // A click or programmatic selection starts a new navigation run, so the previous
        // Shift+Arrow anchor must not carry over.
        _selectionAnchor = process == null ? null : new ProcessIdentity(process.Pid, process.StartTime);

        _syncingSelection = true;
        try
        {
            ProcGrid.SelectedItem = process;
            CompactView.SelectedItem = process;
            EnsureCurrentCell(ProcGrid, process);
            EnsureCurrentCell(CompactView.ProcessGrid, process);
        }
        finally
        {
            _syncingSelection = false;
        }

        KillBtn.IsEnabled = CanEndProcessSelection(process);
        CompactView.SetEndTaskEnabled(CanEndProcessSelection(process));
        UpdateRestartControls(process);
        UpdateSelectionSummary(process == null
            ? Array.Empty<ProcessInfo>()
            : new[] { process });
    }

    /// <summary>
    /// Gives the grid a current cell for <paramref name="process"/>. A DataGrid whose
    /// <c>CurrentCell</c> is unset silently ignores every keyboard gesture aimed at its rows —
    /// arrow navigation, Shift+Arrow range extension and Ctrl+A all bail out early — so whenever
    /// the application programmatically chooses a row it must also anchor the current cell.
    /// Assigning <c>SelectedItem</c> alone is not enough, because that path does not touch
    /// <c>CurrentCell</c>.
    /// </summary>
    private static void EnsureCurrentCell(DataGrid grid, ProcessInfo? process)
    {
        if (process == null) return;
        if (grid.Columns.Count == 0) return;
        if (grid.ItemContainerGenerator.ContainerFromItem(process) is not DataGridRow) return;

        var column = grid.CurrentColumn ?? grid.Columns[0];
        if (!column.Visibility.Equals(Visibility.Visible))
        {
            column = grid.Columns.FirstOrDefault(c => c.Visibility == Visibility.Visible) ?? column;
        }

        grid.CurrentCell = new DataGridCellInfo(process, column);
    }

    private void CompactView_ToggleRequested(object? sender, RoutedEventArgs e) =>
        ApplyViewMode(!_isCompactMode, restoreBounds: false);

    private void ApplyModePinState()
    {
        Topmost = App.Settings.ResolveAlwaysOnTop(_isCompactMode);
        CompactView.SetPinned(App.Settings.CompactAlwaysOnTop);
    }

    private void CompactView_PinRequested(object? sender, RoutedEventArgs e)
    {
        App.Settings.ToggleAlwaysOnTop(_isCompactMode);
        ApplyModePinState();
        ThrottledSaveSettings();
        _trayService.UpdateLocalization();
    }

    private void CompactView_DragRequested(object? sender, RoutedEventArgs e)
    {
        // The compact view already resolved double clicks into MaximizeRequested, so any drag
        // request that reaches this point is a genuine window move.
        e.Handled = true;
        DragWindow();
    }

    private void HeavyFilterToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (!_syncingHeavyFilter)
        {
            SetHeavyFilterControls(HeavyFilterToggle.IsChecked == true);
        }
    }

    private void CompactView_HeavyFilterChanged(object? sender, EventArgs e) =>
        SetHeavyFilterControls(CompactView.IsHeavyFilterEnabled);

    private void CompactView_CategoryFilterChanged(object? sender, ProcessCategoryFilter filter)
    {
        if (App.Settings.CategoryFilter != filter)
        {
            App.Settings.CategoryFilter = filter;
            ThrottledSaveSettings();
            SyncCategoryFilterRadio();
            ApplySortingAndFilter();
        }
    }

    private void SetHeavyFilterControls(bool enabled)
    {
        var changed = App.Settings.HeavyProcessesOnly != enabled;
        App.Settings.HeavyProcessesOnly = enabled;

        _syncingHeavyFilter = true;
        try
        {
            HeavyFilterToggle.IsChecked = enabled;
            CompactView.SetHeavyFilter(enabled);
        }
        finally
        {
            _syncingHeavyFilter = false;
        }

        if (changed)
        {
            ThrottledSaveSettings();
            ApplySortingAndFilter();
        }
    }

    private ProcessInfo? GetActionTarget(object source)
    {
        if (source is not MenuItem || _contextMenuTarget is not { } target)
        {
            return Selected;
        }

        var currentTarget = _view.FirstOrDefault(process => MatchesContextTarget(process, target));
        if (currentTarget != null)
        {
            return currentTarget;
        }

        CloseContextMenuForUnavailableProcess();
        return null;
    }

    private static bool MatchesContextTarget(ProcessInfo process, ContextMenuTarget target)
    {
        if (process.IsGroupParent != target.IsGroupParent) return false;
        if (target.IsGroupParent)
        {
            return process.Name.Equals(target.Name, StringComparison.OrdinalIgnoreCase) &&
                   process.Children.Count == target.GroupMembers.Count &&
                   target.GroupMembers.All(member =>
                       process.Children.Any(child => SameProcessIdentity(child, member)));
        }

        return process.Pid == target.Pid && SameStartTime(process.StartTime, target.StartTime);
    }

    private static bool SameStartTime(DateTime left, DateTime right) =>
        left != default && right != default && left.ToFileTimeUtc() == right.ToFileTimeUtc();

    private static bool SameProcessIdentity(ProcessInfo process, ProcessIdentity target) =>
        process.Pid == target.Pid && SameStartTime(process.StartTime, target.StartTime);

    private void ProcGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Let the column header open its own visibility menu instead of the row context menu.
        if (FindVisualParent<DataGridColumnHeader>(e.OriginalSource as DependencyObject) != null) return;

        // The empty strip to the right of the last header is not covered by the column headers
        // presenter, so the hit reaches the grid's ScrollViewer and no menu would open. Compare the
        // pointer against the presenter bounds and open the column menu when it is on the header row.
        if (IsHeaderStripHit(e.OriginalSource as DependencyObject, e.GetPosition(ProcGrid)))
        {
            e.Handled = true;
            ShowColumnVisibilityMenu(ProcGrid);
            return;
        }

        var row = FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row?.DataContext is not ProcessInfo process)
        {
            if (ProcContextMenu.IsOpen) ProcContextMenu.IsOpen = false;
            e.Handled = true;
            return;
        }

        PrepareContextMenu(row, process, ProcGrid);
    }

    /// <summary>
    /// True when the pointer sits on the header row but not on a real column header, i.e. the empty
    /// strip that appears to the right of the last column when the columns do not fill the grid.
    /// </summary>
    private bool IsHeaderStripHit(DependencyObject? source, Point positionInGrid)
    {
        if (source is null) return false;
        // Anything inside a row is a process hit, never a header strip.
        if (FindVisualParent<DataGridRow>(source) != null) return false;

        var presenter = FindVisualChild<DataGridColumnHeadersPresenter>(ProcGrid);
        if (presenter is null || !presenter.IsVisible) return false;

        var origin = presenter.TransformToAncestor(ProcGrid).Transform(new Point(0, 0));
        var bounds = new Rect(origin, presenter.RenderSize);

        // The column headers presenter spans the whole grid width, but the columns only cover its
        // left part. The blank area to the right of the last column is the "dead strip": the pointer
        // lands on the presenter (or the grid's ScrollViewer) with no header under it. Treat any
        // pointer inside the header row band that is not on a header as the strip.
        if (positionInGrid.Y < bounds.Top - 2 || positionInGrid.Y > bounds.Bottom + 2) return false;

        var headerRight = GetLastVisibleHeaderRight();
        return positionInGrid.X > headerRight;
    }

    private double GetLastVisibleHeaderRight() =>
        HeaderContextMenu.LastVisibleHeaderRight(ProcGrid, ProcGrid);

    private void CompactGrid_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        // The empty strip of the header row has no header and no row to raise a menu of its own.
        if (CompactView.TryOpenColumnMenuForStrip(
                e.OriginalSource as DependencyObject,
                e.GetPosition(CompactView.ProcessGrid)))
        {
            e.Handled = true;
            return;
        }

        var row = FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row?.DataContext is not ProcessInfo process)
        {
            if (ProcContextMenu.IsOpen) ProcContextMenu.IsOpen = false;
            e.Handled = true;
            return;
        }

        PrepareContextMenu(row, process, CompactView.ProcessGrid);
        ProcContextMenu.IsOpen = true;
        e.Handled = true;
    }

    private void ProcGrid_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        // A column header provides its own visibility menu. Marking the event handled here
        // would make WPF cancel that menu, so leave it alone and let the header's menu open.
        if (FindVisualParent<DataGridColumnHeader>(e.OriginalSource as DependencyObject) != null)
        {
            return;
        }

        var row = FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject)
                  ?? ProcContextMenu.PlacementTarget as DataGridRow;
        if (row?.DataContext is not ProcessInfo process)
        {
            e.Handled = true;
            return;
        }

        PrepareContextMenu(row, process);
        _contextMenuOpen = true;
    }

    private void ProcContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        _contextMenuOpen = true;
        if (_contextMenuTarget is { } target)
        {
            UpdateContextMenuAvailability(target.Item);
        }
        KeepContextTargetVisible();

        if (PresentationSource.FromVisual(ProcContextMenu) is HwndSource source && source.Handle != IntPtr.Zero)
        {
            MenuGlassEffect.UseTransparentBackdrop(source.Handle);
        }
    }

    private void PrioritySubmenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && mi.Template.FindName("PART_Popup", mi) is System.Windows.Controls.Primitives.Popup popup)
        {
            if (popup.Child != null && PresentationSource.FromVisual(popup.Child) is HwndSource source && source.Handle != IntPtr.Zero)
            {
                MenuGlassEffect.UseTransparentBackdrop(source.Handle);
            }
        }
    }

    private void ProcContextMenu_Closed(object sender, RoutedEventArgs e)
    {
        ProcessInfo? primary = null;
        if (_contextMenuKeepsSelection && _primarySelection is { } pinned)
        {
            primary = _view.FirstOrDefault(item => SameProcessIdentity(item, new ProcessIdentity(pinned.Pid, pinned.StartTime)));
        }

        primary ??= Selected;

        if (primary == _contextMenuTarget?.Item || primary == null || !ReferenceEquals(ProcGrid.SelectedItem, primary))
        {
            SetSelectedProcess(primary);
        }

        _contextMenuKeepsSelection = false;
        _primarySelection = null;
        _contextMenuOpen = false;
        _contextMenuClosePending = false;
        ClearContextMenuTarget();

        if (_refreshAfterContextMenu)
        {
            _refreshAfterContextMenu = false;
            ApplySortingAndFilter();
        }

        if (_pendingContextMenuMessage is { } message)
        {
            SetStatus(message);
            _pendingContextMenuMessage = null;
        }
    }

    private void PrepareContextMenu(DataGridRow row, ProcessInfo process, DataGrid? sourceGrid = null)
    {
        sourceGrid ??= ProcGrid;

        // Right-clicking a row that is already part of a multi-selection must keep that
        // selection intact (Explorer behaviour) so batch items such as "End selected" can act on
        // the whole group. Assigning SelectedItem here would collapse it to the clicked row.
        _contextMenuKeepsSelection = IsPartOfMultiSelection(sourceGrid, process);

        if (_contextMenuTarget is { } previous && !ReferenceEquals(previous.Item, process))
        {
            previous.Item.IsContextTarget = false;
        }

        process.IsContextTarget = true;
        _contextMenuTarget = new ContextMenuTarget(
            process,
            process.Pid,
            process.StartTime,
            process.IsGroupParent,
            process.Name,
            process.IsGroupParent
                ? process.Children
                    .Select(child => new ProcessIdentity(child.Pid, child.StartTime))
                    .ToArray()
                : Array.Empty<ProcessIdentity>());

        if (_contextMenuKeepsSelection)
        {
            // Keep the batch but make the clicked row the primary target so keyboard actions and
            // the single-target context items still resolve to what the user pointed at.
            _primarySelection = process;
            sourceGrid.Focus();
            row.Focus();
        }
        else
        {
            SetSelectedProcess(process);
        }

        sourceGrid.ScrollIntoView(process);
        sourceGrid.UpdateLayout();

        var realizedRow = GetRowForItem(sourceGrid, process) ?? row;
        ProcContextMenu.PlacementTarget = realizedRow;
        ProcContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        ProcContextMenu.DataContext = process;
        ContextTargetHeader.Icon = CreateProcessIconImage(process.ExePath);
        UpdateContextMenuAvailability(process);
    }

    /// <summary>
    /// Process icon for the context menu header. Built in code because a MenuItem's
    /// Icon subtree does not inherit the menu's DataContext (the popup is a separate
    /// visual tree), so the XAML binding on the declared icon never resolved.
    /// </summary>
    private Image? CreateProcessIconImage(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath)) return null;
        if (FindResource("PathToIconConverter") is not PathToIconConverter converter) return null;
        if (converter.Convert(exePath, typeof(ImageSource), null, CultureInfo.InvariantCulture) is not INotifyPropertyChanged iconSource) return null;

        var image = new Image
        {
            Width = 20,
            Height = 20,
            Stretch = Stretch.Uniform,
            DataContext = iconSource
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        image.SetBinding(Image.SourceProperty, new Binding("Source"));
        return image;
    }

    /// <summary>
    /// True when <paramref name="process"/> is one of several rows flagged as selected in
    /// <paramref name="grid"/>.
    /// </summary>
    private static bool IsPartOfMultiSelection(DataGrid grid, ProcessInfo process) =>
        grid.SelectedItems.Count > 1 && grid.SelectedItems.Contains(process);

    private void UpdateContextMenuAvailability(ProcessInfo process)
    {
        var isSelf = ProcessCommandPolicy.IncludesCurrentProcess(process);
        var isProtected = ProcessCommandPolicy.IsProtectedSystemProcess(process);
        var protectedTooltip = isProtected ? Strings.T("ProtectedSystemProcess") : null;
        ContextExitSelfItem.Visibility = isSelf ? Visibility.Visible : Visibility.Collapsed;
        var lifecycleVisibility = isSelf ? Visibility.Collapsed : Visibility.Visible;
        ContextKillItem.Visibility = lifecycleVisibility;
        ContextKillTreeItem.Visibility = lifecycleVisibility;
        ContextRestartItem.Visibility = lifecycleVisibility;
        ContextSuspendItem.Visibility = lifecycleVisibility;
        ContextResumeItem.Visibility = lifecycleVisibility;
        ContextLifecycleSeparator.Visibility = lifecycleVisibility;
        ContextPrioritySeparator.Visibility = lifecycleVisibility;
        var isExiting = process.IsTerminating || process.Status == "Exited";
        var hasProcessTree = process.IsGroupParent && process.Children.Count > 0;
        var hasSuspendedProcesses = process.IsGroupParent
            ? process.Children.Any(IsSuspended)
            : IsSuspended(process);
        var hasRunningProcesses = process.IsGroupParent
            ? process.Children.Any(child => !IsSuspended(child))
            : !IsSuspended(process);
        var hasExecutablePath = !string.IsNullOrWhiteSpace(process.ExePath);

        ContextKillItem.IsEnabled = !isExiting && process.Pid > 0 && !isProtected;

        // Derive the batch state from the same grid the menu was opened on (the compact grid is
        // also mirrored into the full grid, so either one is authoritative). Using the visible
        // grid would be wrong while a view switch is still settling.
        var selection = GetActiveSelection();
        var batch = selection.Count > 1;
        ContextServicesItem.Visibility = isSelf ? Visibility.Collapsed : Visibility.Visible;
        ContextServicesItem.IsEnabled = !isExiting && !batch && !hasProcessTree && process.Pid > 0;
        ContextServicesItem.ToolTip = batch || hasProcessTree ? Strings.T("SingleProcessOnly") : null;
        ContextKillSelectionItem.Visibility = batch ? Visibility.Visible : Visibility.Collapsed;
        ContextKillSelectionItem.IsEnabled = batch && !selection.Any(ProcessCommandPolicy.BlocksAction);
        ContextExitSelfItem.IsEnabled = !batch;
        if (batch)
        {
            ContextKillSelectionItem.Header = Strings.T("EndSelected", selection.Count);
        }

        ContextPropertiesItem.IsEnabled = !isExiting && !batch && (process.Pid > 0 || hasExecutablePath);
        ContextPropertiesItem.ToolTip = batch ? Strings.T("SingleProcessOnly") : null;

        ContextKillTreeItem.IsEnabled = !isExiting && !batch && hasProcessTree && !isProtected;
        var restartReason = GetRestartDisabledReason(process);
        ContextRestartItem.IsEnabled = !isExiting && !batch && restartReason == null;
        ContextRestartItem.ToolTip = batch ? Strings.T("SingleProcessOnly") : restartReason;
        ContextSuspendItem.IsEnabled = !isExiting && !batch && hasRunningProcesses && !isProtected;
        ContextResumeItem.IsEnabled = !isExiting && !batch && hasSuspendedProcesses && !isProtected;

        // The remaining actions each open a dialog or a shell window for exactly one process.
        // Running them against a batch would fire off several windows at once, which is both
        // confusing and hard to undo, so they are single-selection only as well.
        ContextSetPriorityItem.IsEnabled = !isExiting && !batch && process.Pid > 0 && !isProtected;
        ContextCopyPathItem.IsEnabled = !batch && hasExecutablePath;
        ContextOpenFolderItem.IsEnabled = !batch && hasExecutablePath;
        ContextSearchOnlineItem.IsEnabled = !batch && !string.IsNullOrWhiteSpace(process.Name);
        ContextCopyInfoItem.IsEnabled = !isExiting && !batch && !string.IsNullOrWhiteSpace(process.Name);

        if (batch)
        {
            var tooltip = Strings.T("SingleProcessOnly");
            ContextKillTreeItem.ToolTip = tooltip;
            ContextSuspendItem.ToolTip = tooltip;
            ContextResumeItem.ToolTip = tooltip;
            ContextSetPriorityItem.ToolTip = tooltip;
            ContextCopyPathItem.ToolTip = tooltip;
            ContextOpenFolderItem.ToolTip = tooltip;
            ContextSearchOnlineItem.ToolTip = tooltip;
            ContextCopyInfoItem.ToolTip = tooltip;
        }
        else
        {
            ContextKillItem.ToolTip = protectedTooltip;
            ContextKillTreeItem.ToolTip = protectedTooltip;
            ContextSuspendItem.ToolTip = protectedTooltip;
            ContextResumeItem.ToolTip = protectedTooltip;
            ContextSetPriorityItem.ToolTip = protectedTooltip;
            ContextCopyPathItem.ToolTip = null;
            ContextOpenFolderItem.ToolTip = null;
            ContextSearchOnlineItem.ToolTip = null;
            // Copy information shows its shortcut inline via InputGestureText, so no tooltip badge here.
            ContextCopyInfoItem.ToolTip = null;
        }
    }

    private static bool IsSuspended(ProcessInfo process) =>
        string.Equals(process.Status, "Suspended", StringComparison.OrdinalIgnoreCase);

    private void ClearContextMenuTarget()
    {
        if (_contextMenuTarget is { } target)
        {
            target.Item.IsContextTarget = false;
        }

        _contextMenuTarget = null;
        ProcContextMenu.DataContext = null;
        ProcContextMenu.PlacementTarget = null;
    }

    private void CloseContextMenuForUnavailableProcess()
    {
        _pendingContextMenuMessage = Strings.T("ProcessUnavailable");
        if (_contextMenuClosePending) return;

        _contextMenuClosePending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            _contextMenuClosePending = false;
            if (ProcContextMenu.IsOpen)
            {
                ProcContextMenu.IsOpen = false;
            }
            else if (_contextMenuTarget != null)
            {
                _contextMenuOpen = false;
                ClearContextMenuTarget();
            }
        }));
    }

    private void KeepContextTargetVisible()
    {
        if (!_contextMenuOpen || _contextMenuTarget is not { } target) return;

        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (!_contextMenuOpen || !ReferenceEquals(_contextMenuTarget, target)) return;

            var grid = _isCompactMode ? CompactView.ProcessGrid : ProcGrid;
            grid.ScrollIntoView(target.Item);
            if (GetRowForItem(grid, target.Item) is { } row)
            {
                ProcContextMenu.PlacementTarget = row;
            }
        }));
    }

    private static DataGridRow? GetRowForItem(DataGrid grid, ProcessInfo process) =>
        grid.ItemContainerGenerator.ContainerFromItem(process) as DataGridRow;

    private static T? FindVisualChild<T>(DependencyObject parent)
        where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) return match;
            if (FindVisualChild<T>(child) is { } found) return found;
        }

        return null;
    }

    private static T? FindVisualParent<T>(DependencyObject? source)
        where T : DependencyObject
    {
        while (source != null)
        {
            if (source is T match) return match;
            source = VisualTreeWalk.GetParent(source);
        }

        return null;
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        NavigateToTab(MainTab.Settings);
    }

    private bool SettingsView_HotkeyChangeRequested(string hotkey)
    {
        var previousHotkey = App.Settings.GlobalHotkey;
        if (_hotkeyService.Register(this, GlobalHotkeyService.MainHotkeyId, hotkey))
        {
            App.Settings.GlobalHotkey = hotkey;
            _trayService.UpdateLocalization();
            UpdateWidgetToggleHint();
            return true;
        }

        if (!string.IsNullOrWhiteSpace(previousHotkey))
        {
            _hotkeyService.Register(this, GlobalHotkeyService.MainHotkeyId, previousHotkey);
        }

        SetStatus(Strings.T("GlobalHotkeyUnavailable"));
        return false;
    }

    private bool SettingsView_WidgetHotkeyChangeRequested(string hotkey)
    {
        var previousHotkey = App.Settings.WidgetHotkey;
        if (_hotkeyService.Register(this, GlobalHotkeyService.WidgetHotkeyId, hotkey))
        {
            App.Settings.WidgetHotkey = hotkey;
            UpdateWidgetToggleHint();
            return true;
        }

        if (!string.IsNullOrWhiteSpace(previousHotkey))
        {
            _hotkeyService.Register(this, GlobalHotkeyService.WidgetHotkeyId, previousHotkey);
        }

        SetStatus(Strings.T("GlobalHotkeyUnavailable"));
        return false;
    }

    /// <summary>
    /// Refreshes the titlebar widget button's accessible name and its shortcut hint, which is the
    /// only place the widget shortcut is surfaced outside the settings page. Both titlebars carry
    /// the same button, so the compact one gets the identical hint.
    /// </summary>
    private void UpdateWidgetToggleHint()
    {
        var label = Strings.T("FloatingWidget");
        var state = App.Settings.WidgetVisible
            ? Strings.T("WidgetVisibleState")
            : Strings.T("WidgetHiddenState");
        var name = $"{label} ({state})";
        var shortcut = string.IsNullOrWhiteSpace(App.Settings.WidgetHotkey)
            ? null
            : FormatHotkeyForDisplay(App.Settings.WidgetHotkey);
        WidgetToggleBtn.ToolTip = shortcut is null
            ? name
            : HotkeyToolTipContent.WithShortcut(name, shortcut);
        AutomationProperties.SetName(WidgetToggleBtn, name);
        CompactView.SetWidgetToggleHint(name, shortcut);
    }

    private void SettingsView_DefaultsReset()
    {
        WorkAreaMaximize.Restore(this);
        WindowState = WindowState.Normal;
        ApplyViewMode(compact: false, restoreBounds: true);
        ApplyModePinState();
        _timer.Interval = TimeSpan.FromMilliseconds(App.Settings.RefreshIntervalMs);
        ApplyStoredSorting();
        ApplyColumnVisibility();

        StartupTabContent.RestoreFilterPreference(App.Settings.StartupFilter);
        // Resetting the settings also clears the widget preferences, so the widget itself has to
        // follow instead of keeping a state the settings no longer describe.
        if (_metricsWidget is { } widget)
        {
            widget.ApplyAlwaysOnTop(App.Settings.WidgetAlwaysOnTop);
            widget.SetLayoutMode(App.Settings.ResolveWidgetLayout(null));
            widget.RefreshMetricVisibility();
            UpdateTimerState();
            if (widget.IsVisible != App.Settings.WidgetVisible)
            {
                SetMetricsWidgetVisible(App.Settings.WidgetVisible);
            }
        }
    }

    private void FullModeToggle_Click(object sender, RoutedEventArgs e) =>
        ApplyViewMode(!_isCompactMode, restoreBounds: false);

    // A ContextMenu dismisses itself when the pointer is pressed outside it, which is exactly
    // what happens when the user presses the button that opened it. By the time Click runs the
    // menu is already closed, so a plain IsOpen check would reopen it. Remember the dismissal
    // (only for a short window, so an unrelated later click is unaffected) and treat the
    // following click as a request to keep the menu closed.
    private DateTime _moreMenuDismissedAtUtc = DateTime.MinValue;
    private static readonly TimeSpan MoreMenuReopenGuard = TimeSpan.FromMilliseconds(400);

    // True while the options menu was opened through the Alt+M hotkey, whose flow pre-highlights
    // the first action for immediate activation. A mouse-opened menu must show no highlight.
    private bool _moreMenuKeyboardInvoked;

    private void MoreOptionsMenu_Opened(object sender, RoutedEventArgs e)
    {
        _moreMenuDismissedAtUtc = DateTime.MinValue;
        if (sender is not ContextMenu menu) return;
        PopulateMoreColumnsMenu();

        // Same acrylic surface as the process context menu; without the blur the glass
        // background reads as plain translucency over whatever is behind the popup.
        if (PresentationSource.FromVisual(menu) is HwndSource source && source.Handle != IntPtr.Zero)
        {
            MenuGlassEffect.UseTransparentBackdrop(source.Handle);
        }

        // Hotkey flow only: the popup gets its keyboard focus after it has opened, so arrows can
        // continue from the first action. Mouse-opened menus keep every item unhighlighted.
        if (!_moreMenuKeyboardInvoked) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!menu.IsOpen) return;
            var firstItem = menu.Items.OfType<MenuItem>()
                .FirstOrDefault(item => item.IsEnabled && item.Visibility == Visibility.Visible);
            if (firstItem is not null) Keyboard.Focus(firstItem);
        }));
    }

    private void MoreOptionsMenu_Closed(object sender, RoutedEventArgs e)
    {
        _moreMenuKeyboardInvoked = false;
        // Menu items close the menu on mouse up, so a pressed button means an outside press.
        if (Mouse.LeftButton == MouseButtonState.Pressed)
        {
            _moreMenuDismissedAtUtc = DateTime.UtcNow;
        }
    }

    /// <summary>
    /// Refreshes the More > Columns submenu for the visible process grid: every column in compact
    /// mode (including CPU, RAM and Disk) and the full grid's hideable columns outside it. Other
    /// tabs hide the entry because they have no process columns to toggle.
    /// </summary>
    private void PopulateMoreColumnsMenu()
    {
        if (MoreColumnsItem is null) return;
        MoreColumnsItem.Items.Clear();
        var itemStyle = TryFindResource("ModernMenuItem") as Style;

        if (_isCompactMode)
        {
            MoreColumnsItem.Visibility = Visibility.Visible;
            CompactView.PopulateMoreColumnItems(MoreColumnsItem.Items);
        }
        else if (CurrentTab == MainTab.Processes)
        {
            MoreColumnsItem.Visibility = Visibility.Visible;
            ColumnVisibilityMenu.Populate(
                MoreColumnsItem.Items,
                ProcGrid,
                column => ToggleColumnVisibility(ProcGrid, column),
                itemStyle,
                allowHideAll: false,
                keepOpenOnClick: true);
        }
        else
        {
            MoreColumnsItem.Visibility = Visibility.Collapsed;
        }
    }

    private void MoreBtn_Click(object sender, RoutedEventArgs e)
    {
        _moreMenuKeyboardInvoked = false;
        ToggleMoreMenu(MoreBtn);
    }

    private void MoreExit_Click(object sender, RoutedEventArgs e) => ExitApplication();

    private void CompactView_MoreRequested(object sender, RoutedEventArgs e)
    {
        _moreMenuKeyboardInvoked = false;
        ToggleMoreMenu(sender as Button ?? MoreBtn);
    }

    /// <summary>
    /// Opens the shared options menu below the given button, or closes it when it is already
    /// open or was just dismissed by the same press. Reusing one menu keeps the compact and the
    /// full view in sync without duplicating the items.
    /// </summary>
    private void ToggleMoreMenu(Button button)
    {
        if (button.ContextMenu is not { } menu) return;

        if (menu.IsOpen || DateTime.UtcNow - _moreMenuDismissedAtUtc < MoreMenuReopenGuard)
        {
            _moreMenuDismissedAtUtc = DateTime.MinValue;
            menu.IsOpen = false;
            return;
        }

        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    /// <summary>
    /// A ContextMenu can only belong to one button at a time, so the options menu follows the
    /// visible view: the compact title bar owns it in compact mode and the full title bar
    /// otherwise. Both views therefore share a single menu with the same items, handlers and
    /// highlighting, instead of duplicating it.
    /// </summary>
    private void AttachMoreMenuToActiveView()
    {
        var owner = _isCompactMode ? CompactView.MoreButton : MoreBtn;
        if (ReferenceEquals(owner.ContextMenu, MoreOptionsMenu)) return;

        if (ReferenceEquals(MoreBtn.ContextMenu, MoreOptionsMenu)) MoreBtn.ContextMenu = null;
        if (ReferenceEquals(CompactView.MoreButton.ContextMenu, MoreOptionsMenu))
        {
            CompactView.MoreButton.ContextMenu = null;
        }

        owner.ContextMenu = MoreOptionsMenu;
    }

    private static void OpenExternalUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }

    private void MoreDonate_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl("https://github.com/CyberGems/CyberManager#%EF%B8%8F-donate");

    private async void MoreStar_Click(object sender, RoutedEventArgs e) => await GitHubStarService.StarAsync();

    private void MoreDocs_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl("https://github.com/CyberGems/CyberManager/wiki");

    private void MoreFaq_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl("https://github.com/CyberGems/CyberManager/wiki/FAQ");

    private void MoreChangelog_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl("https://github.com/CyberGems/CyberManager/blob/main/CHANGELOG.md");

    private void MoreReportIssue_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl("https://github.com/CyberGems/CyberManager/issues");

    private void MoreCopyDiagnostics_Click(object sender, RoutedEventArgs e)
        => DiagnosticReport.TryCopy(this);

    private void MoreWebsite_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl("https://cybergems.org");

    private void MoreTrayPin_Click(object sender, RoutedEventArgs e)
        => ShowTrayPinTip(automatic: false);

    private void MoreCheckUpdates_Click(object sender, RoutedEventArgs e) =>
        CheckForUpdatesFromShell();

    private void About_Click(object sender, RoutedEventArgs e)
    {
        NavigateToTab(MainTab.About);
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => _ = RefreshAsync(force: true);

    private void PauseDetection_Click(object sender, RoutedEventArgs e) => SetDetectionPaused(!_detectionPaused);

    private void WidgetToggle_Click(object sender, RoutedEventArgs e) => ToggleMetricsWidget();

    /// <summary>
    /// Freezes or resumes automatic process detection. While frozen the list keeps its last
    /// snapshot and only system metrics keep updating, so the gauges stay live. An explicit
    /// refresh (button, F5, tray menu) still collects the current state on demand.
    /// </summary>
    private void SetDetectionPaused(bool paused)
    {
        if (_detectionPaused == paused) return;
        _detectionPaused = paused;

        PauseDetectionBtn.IsChecked = paused;
        PauseDetectionIcon.Data = Geometry.Parse(paused
            ? "M 5,3 L 19,12 L 5,21 Z"
            : "M 5,3 H 9 V 21 H 5 Z M 15,3 H 19 V 21 H 15 Z");

        PauseDetectionBtn.ToolTip = paused
            ? HotkeyToolTipContent.WithShortcut(Strings.T("ResumeDetection"), KeyboardShortcuts.PauseDetection)
            : HotkeyToolTipContent.WithShortcut(Strings.T("PauseDetection"), KeyboardShortcuts.PauseDetection);
        AutomationProperties.SetName(PauseDetectionBtn, paused
            ? Strings.T("ResumeDetection")
            : Strings.T("PauseDetection"));

        CompactView.SetDetectionPaused(paused);
        UpdateGpuSamplingState();
        SetStatus(paused ? Strings.T("DetectionPaused") : Strings.T("Ready"));
    }

    /// <summary>
    /// Attaches an empty, per-header context menu as soon as a header is realized. WPF resolves
    /// which ContextMenu to open before it raises <c>ContextMenuOpening</c>, so the header must
    /// already own one; otherwise the grid's row menu wins. Each header needs its own instance
    /// because a ContextMenu can only have a single logical parent.
    /// </summary>
    private void ColumnHeader_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not DataGridColumnHeader header || header.Column is null) return;
        if (!ProcGrid.Columns.Contains(header.Column)) return;
        if (header.Column.SortMemberPath == DiskHeaderMenu.CombinedSortColumn)
        {
            AutomationProperties.SetName(header, header.Column.Header?.ToString() ?? Strings.T("DiskLedLabel"));
            AutomationProperties.SetHelpText(header, DiskHeaderMenu.HeaderMenuHint);
            AutomationProperties.SetItemStatus(header, DiskHeaderMenu.SortStateText(_sortColumn));
        }
        if (header.ContextMenu is not null) return;

        header.ContextMenu = CreateHeaderMenu(header);
    }

    private ContextMenu CreateHeaderMenu(DataGridColumnHeader header) => new()
    {
        PlacementTarget = header,
        Style = TryFindResource("ModernContextMenu") as Style
    };

    /// <summary>Keyboard menu gesture on a focused full-grid column header.</summary>
    private void ColumnHeader_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not DataGridColumnHeader header || header.Column is null) return;
        if (!ProcGrid.Columns.Contains(header.Column)) return;
        if (HeaderContextMenu.TryNavigate(ProcGrid, header, e))
        {
            e.Handled = true;
            return;
        }
        if (!HeaderContextMenu.IsMenuGesture(e)) return;
        e.Handled = true;
        OpenHeaderMenuFromKeyboard(header);
    }

    /// <summary>Opens the full-grid header menu as a keyboard user and focuses its first entry.</summary>
    private void OpenHeaderMenuFromKeyboard(DataGridColumnHeader header)
    {
        if (header.Column is null || !ProcGrid.Columns.Contains(header.Column)) return;
        var menu = header.ContextMenu ??= CreateHeaderMenu(header);
        PopulateFullHeaderMenu(menu, header.Column);
        HeaderContextMenu.Open(menu, header, focusFirstItem: true);
    }

    /// <summary>Builds a full-grid header menu: visibility plus the Disk entries for its column.</summary>
    private void PopulateFullHeaderMenu(ContextMenu menu, DataGridColumn column)
    {
        PopulateColumnVisibilityMenu(menu, ProcGrid);
        if (!string.Equals(column.SortMemberPath, DiskHeaderMenu.CombinedSortColumn, StringComparison.Ordinal))
            return;
        DiskHeaderMenu.Populate(
            menu,
            _sortColumn,
            ApplyDiskSortColumn,
            OpenDiskPerformance,
            TryFindResource("ModernMenuItem") as Style,
            TryFindResource("ModernMenuSeparator") as Style);
    }

    /// <summary>
    /// Opens the Disk header menu from the keyboard (Alt+H): focuses the visible Disk header and
    /// opens its menu with the first entry focused, so arrow keys and Enter reach every option.
    /// </summary>
    internal bool OpenDiskHeaderMenuFromKeyboard()
    {
        var grid = _isCompactMode ? CompactView.ProcessGrid : ProcGrid;
        if (!_isCompactMode && CurrentTab != MainTab.Processes) return false;
        var header = FindHeaderForColumn(grid, DiskHeaderMenu.CombinedSortColumn);
        if (header is null || !header.IsVisible) return false;
        Keyboard.Focus(header);
        if (ReferenceEquals(grid, CompactView.ProcessGrid)) CompactView.OpenHeaderMenuFromKeyboard(header);
        else OpenHeaderMenuFromKeyboard(header);
        return true;
    }

    private bool TryOpenFocusedHeaderMenu(DataGrid grid, KeyEventArgs e)
    {
        if (!HeaderContextMenu.IsMenuGesture(e)) return false;
        var focused = Keyboard.FocusedElement as DataGridColumnHeader
            ?? FindVisualParent<DataGridColumnHeader>(e.OriginalSource as DependencyObject);
        if (focused?.Column is null || !grid.Columns.Contains(focused.Column)) return false;
        if (!focused.IsKeyboardFocused && !focused.IsKeyboardFocusWithin) return false;
        e.Handled = true;
        if (ReferenceEquals(grid, CompactView.ProcessGrid))
            CompactView.OpenHeaderMenuFromKeyboard(focused);
        else if (ReferenceEquals(grid, ProcGrid))
            OpenHeaderMenuFromKeyboard(focused);
        return true;
    }

    /// <summary>
    /// Rebuilds the column visibility menu of the header that was clicked, the way Task Manager
    /// does it, so each column can be toggled on or off.
    /// </summary>
    private void ColumnHeader_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not DataGridColumnHeader header || header.Column is null) return;
        // The implicit header style also covers any other grid in the window, so only build the
        // menu for the process grid (and let non-process headers keep any menu they define).
        if (!ProcGrid.Columns.Contains(header.Column)) return;

        var menu = header.ContextMenu ??= CreateHeaderMenu(header);
        PopulateFullHeaderMenu(menu, header.Column);
    }

    /// <summary>
    /// Opens the column visibility menu anchored to the grid, at the current pointer position. Used
    /// for hits on the header strip, where no column header exists to raise a menu of its own.
    /// </summary>
    private void ShowColumnVisibilityMenu(FrameworkElement anchor)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = anchor,
            Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint,
            Style = TryFindResource("ModernContextMenu") as Style
        };

        PopulateColumnVisibilityMenu(menu, ProcGrid);
        menu.IsOpen = true;
    }

    /// <summary>
    /// Fills a context menu with one checkable item per process grid column, reflecting the
    /// current visibility and preventing the last visible column from being hidden.
    /// </summary>
    private void PopulateColumnVisibilityMenu(ContextMenu menu, DataGrid grid)
    {
        ColumnVisibilityMenu.Populate(
            menu.Items,
            grid,
            column => ToggleColumnVisibility(grid, column),
            TryFindResource("ModernMenuItem") as Style,
            allowHideAll: false,
            keepOpenOnClick: false);
    }

    private void ToggleColumnVisibility(DataGrid grid, DataGridColumn column)
    {
        var visibleCount = grid.Columns.Count(c => c.Visibility == Visibility.Visible);
        if (column.Visibility == Visibility.Visible && visibleCount <= 1) return;

        column.Visibility = column.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;

        SaveHiddenColumns(grid);
        if (IsGpuColumn(column))
        {
            if (column == GpuPercentColumn) App.Settings.ShowGpuPercentColumn = column.Visibility == Visibility.Visible;
            else App.Settings.ShowGpuEngineColumn = column.Visibility == Visibility.Visible;
            if (!GpuColumnsVisible && (_sortColumn is "GpuPercent" or "GpuEngineFormatted"))
            {
                App.Settings.SortColumn = AppSettings.DefaultSortColumn;
                App.Settings.SortAscending = false;
                ApplyStoredSorting();
            }
            ThrottledSaveSettings();
            UpdateGpuSamplingState();
            ApplySortingAndFilter();
        }
    }

    private void SaveHiddenColumns(DataGrid grid)
    {
        App.Settings.HiddenProcessColumns = string.Join(",",
            grid.Columns
                .Where(column => column.Visibility != Visibility.Visible && !IsGpuColumn(column))
                .Select(column => column.SortMemberPath)
                .Where(path => !string.IsNullOrWhiteSpace(path)));
        ThrottledSaveSettings();
    }

    private void SaveCompactHiddenColumns()
    {
        App.Settings.HiddenCompactColumns = CompactView.HiddenColumns;
        ThrottledSaveSettings();
    }

    private void ApplyColumnVisibility()
    {
        CompactView.ApplyHiddenColumns(App.Settings.HiddenCompactColumns);
        var hidden = (App.Settings.HiddenProcessColumns ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var column in ProcGrid.Columns)
        {
            if (string.IsNullOrWhiteSpace(column.SortMemberPath)) continue;
            if (IsGpuColumn(column))
            {
                var visible = GpuBenchmarkOverride ?? (column == GpuPercentColumn
                    ? App.Settings.ShowGpuPercentColumn : App.Settings.ShowGpuEngineColumn);
                column.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                continue;
            }
            column.Visibility = hidden.Contains(column.SortMemberPath)
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        // Never let a stale setting produce an empty grid.
        if (ProcGrid.Columns.All(column => column.Visibility != Visibility.Visible))
        {
            ProcGrid.Columns[0].Visibility = Visibility.Visible;
        }
        UpdateGpuSamplingState();
    }

    private void GroupToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (_syncingGroupToggle) return;
        SetGroupByApp((sender as ToggleButton)?.IsChecked == true);
    }

    /// <summary>
    /// Applies the group-by-app setting to both action bars and the list. Both toolbars carry
    /// the same toggle, so every change goes through here and keeps them in sync.
    /// </summary>
    private void SetGroupByApp(bool enabled)
    {
        var changed = App.Settings.GroupProcesses != enabled;
        App.Settings.GroupProcesses = enabled;

        _syncingGroupToggle = true;
        try
        {
            GroupToggleBtn.IsChecked = enabled;
            CompactView.SetGroupByApp(enabled);
        }
        finally
        {
            _syncingGroupToggle = false;
        }

        if (changed)
        {
            ThrottledSaveSettings();
            ApplySortingAndFilter();
        }
    }

    private void SystemFilter_Checked(object sender, RoutedEventArgs e)
    {
        if (!_syncingSystemFilter)
        {
            SetSystemFilterControls((sender as ToggleButton)?.IsChecked == true);
        }
    }

    private void SetSystemFilterControls(bool enabled)
    {
        var changed = App.Settings.HideSystemProcesses != enabled;
        App.Settings.HideSystemProcesses = enabled;

        _syncingSystemFilter = true;
        try
        {
            SystemFilterToggleBtn.IsChecked = enabled;
            CompactView.SetHideSystemProcesses(enabled);
        }
        finally
        {
            _syncingSystemFilter = false;
        }

        if (changed)
        {
            ThrottledSaveSettings();
            ApplySortingAndFilter();
        }
    }

    private void CategoryFilter_Click(object sender, RoutedEventArgs e)
    {
        if (_syncingCategoryFilter) return;

        var targetFilter = ProcessCategoryFilter.All;
        if (ReferenceEquals(sender, CategoryAppsRadio))
            targetFilter = ProcessCategoryFilter.Applications;
        else if (ReferenceEquals(sender, CategoryBgRadio))
            targetFilter = ProcessCategoryFilter.Background;

        if (App.Settings.CategoryFilter != targetFilter)
        {
            App.Settings.CategoryFilter = targetFilter;
            ThrottledSaveSettings();
            ApplySortingAndFilter();
        }
    }

    private void SyncCategoryFilterRadio()
    {
        _syncingCategoryFilter = true;
        try
        {
            switch (App.Settings.CategoryFilter)
            {
                case ProcessCategoryFilter.Applications:
                    CategoryAppsRadio.IsChecked = true;
                    break;
                case ProcessCategoryFilter.Background:
                    CategoryBgRadio.IsChecked = true;
                    break;
                default:
                    CategoryAllRadio.IsChecked = true;
                    break;
            }
        }
        finally
        {
            _syncingCategoryFilter = false;
        }
    }

    private void UpdateCategoryChips()
    {
        if (CategoryAllRadio == null || CategoryAppsRadio == null || CategoryBgRadio == null)
            return;

        int totalCount = _all.Count;
        int appsCount = 0;
        for (int i = 0; i < _all.Count; i++)
        {
            if (_all[i].IsApplication)
                appsCount++;
        }
        int bgCount = totalCount - appsCount;

        CategoryAllRadio.Content = Strings.T("CategoryAllCount", totalCount);
        CategoryAppsRadio.Content = Strings.T("CategoryAppsCount", appsCount);
        CategoryBgRadio.Content = Strings.T("CategoryBgCount", bgCount);

        AutomationProperties.SetName(CategoryAllRadio, Strings.T("CategoryAll"));
        AutomationProperties.SetName(CategoryAppsRadio, Strings.T("CategoryApps"));
        AutomationProperties.SetName(CategoryBgRadio, Strings.T("CategoryBackground"));

        CompactView.UpdateCategoryFilterState(App.Settings.CategoryFilter, totalCount, appsCount, bgCount);
    }

    private void ProcGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var source = sender as DataGrid ?? ProcGrid;
        var selected = source.SelectedItem as ProcessInfo ?? Selected;
        var multiple = GetMultiSelection(source);

        // Shift+Arrow, rubber-band drag and Ctrl+A update the selection directly inside the grid.
        // Mirroring those back is unnecessary and actively harmful: ApplySelection replaces the
        // whole SelectedItems collection, which cancels the DataGrid's in-progress selection
        // tracking, so re-entrant changes are ignored. Only a change that the application itself
        // initiated (SetSelectedProcess / RestoreSelection) needs to be propagated.
        if (!_syncingSelection && !_suppressSelectionMirror)
        {
            _suppressSelectionMirror = true;
            _syncingSelection = true;
            try
            {
                MirrorSelection(multiple);
            }
            finally
            {
                _syncingSelection = false;
                _suppressSelectionMirror = false;
            }
        }

        KillBtn.IsEnabled = CanEndProcessSelection(selected);
        UpdateRestartControls(selected);
        UpdateSelectionSummary(multiple);
    }

    /// <summary>
    /// Mirrors the selection of one grid onto the other so switching between full and compact mode
    /// keeps it. With <c>SelectionMode="Extended"</c> assigning <c>SelectedItem</c> alone would
    /// collapse a multi-selection down to that single row, so each additional row is added to
    /// <c>SelectedItems</c> explicitly.
    /// </summary>
    private void MirrorSelection(List<ProcessInfo> selection)
    {
        var last = selection.Count > 0 ? selection[^1] : null;
        foreach (var grid in new[] { ProcGrid, CompactView.ProcessGrid })
        {
            ApplySelection(grid, selection, last);
        }
    }

    /// <summary>
    /// Mirrors a selection onto the grid that is not currently being driven.
    /// </summary>
    /// <remarks>
    /// Used by arrow navigation: the source grid has just been updated row by row and holds the
    /// authoritative range plus the current cell, so re-applying the selection to it would clear
    /// and rebuild the very collection we just built. Only the other grid needs to follow.
    /// </remarks>
    private void MirrorSelectionToOther(DataGrid source, IReadOnlyList<ProcessInfo> selection)
    {
        var other = ReferenceEquals(source, ProcGrid) ? CompactView.ProcessGrid : ProcGrid;
        if (ReferenceEquals(other, source)) return;

        var last = selection.Count > 0 ? selection[^1] : null;
        ApplySelection(other, selection, last);
    }

    /// <summary>
    /// Re-applies a selection captured before an item-collection rebuild. Items are matched by
    /// process identity (PID plus start time) so a recycled row does not inherit another
    /// process's selection when PIDs are reused.
    /// </summary>
    private void RestoreSelection(List<ProcessInfo> previousSelection)
    {
        if (previousSelection.Count == 0)
        {
            // Nothing was selected before: clear any stale selection left by the rebuild.
            if (ProcGrid.SelectedItems.Count > 0)
            {
                _syncingSelection = true;
                try
                {
                    ProcGrid.SelectedItems.Clear();
                    CompactView.ProcessGrid.SelectedItems.Clear();
                }
                finally
                {
                    _syncingSelection = false;
                }
            }

            UpdateSelectionSummary(Array.Empty<ProcessInfo>());
            return;
        }

        var wanted = previousSelection
            .Select(item => new ProcessIdentity(item.Pid, item.StartTime))
            .ToArray();

        var restored = _processList.Items
            .Where(item => wanted.Any(identity => SameProcessIdentity(item, identity)))
            .Distinct()
            .ToList();

        if (restored.Count == 0)
        {
            UpdateSelectionSummary(Array.Empty<ProcessInfo>());
            return;
        }

        _syncingSelection = true;
        try
        {
            MirrorSelection(restored);
        }
        finally
        {
            _syncingSelection = false;
        }

        KillBtn.IsEnabled = true;
        UpdateRestartControls(restored[^1]);
        UpdateSelectionSummary(restored);
    }

    private static void ApplySelection(DataGrid grid, IReadOnlyList<ProcessInfo> selection, ProcessInfo? last)
    {
        // Never assign SelectedItem while a multi-selection is being rebuilt: on an Extended
        // grid that assignment collapses the selection to that single row. Only the empty and
        // single-row cases go through SelectedItem, which also keeps the current cell in sync.
        if (selection.Count <= 1)
        {
            if (!ReferenceEquals(grid.SelectedItem, last))
            {
                grid.SelectedItem = last;
            }

            EnsureCurrentCell(grid, last);
            return;
        }

        if (grid.SelectedItems.Count != selection.Count ||
            selection.Any(process => !grid.SelectedItems.Contains(process)))
        {
            grid.SelectedItems.Clear();
            foreach (var process in selection)
            {
                grid.SelectedItems.Add(process);
            }
        }
    }

    /// <summary>
    /// Snapshot of the rows currently selected in the given grid, in display order.
    /// </summary>
    private static List<ProcessInfo> GetMultiSelection(DataGrid grid) =>
        grid.SelectedItems.OfType<ProcessInfo>().ToList();

    /// <summary>
    /// Resolves a multi-selection into the flat set of PIDs a single "end selected" action should
    /// operate on. A group parent stands for every instance it aggregates, and any group child
    /// that is already covered by a selected parent is not added twice.
    /// </summary>
    private static List<int> ResolveSelectionPids(IReadOnlyList<ProcessInfo> selection)
    {
        var pids = new HashSet<int>();
        foreach (var process in selection)
        {
            if (process.IsGroupParent)
            {
                foreach (var child in process.Children)
                {
                    pids.Add(child.Pid);
                }
            }

            if (process.Pid > 0)
            {
                pids.Add(process.Pid);
            }
        }

        return pids.ToList();
    }

    /// <summary>
    /// Number of running instances a selection covers: a group parent counts as all of its
    /// instances, an individual process counts as one. Used for the counter and the confirmation.
    /// </summary>
    private static int CountSelectionInstances(IReadOnlyList<ProcessInfo> selection)
    {
        var count = 0;
        foreach (var process in selection)
        {
            count += process.IsGroupParent && process.InstanceCount > 0
                ? process.InstanceCount
                : 1;
        }

        return count;
    }

    /// <summary>
    /// Reflects the current multi-selection in both action bars: the shared counter label plus
    /// the "End Task" button, whose label advertises how many processes it will terminate.
    /// </summary>
    private void UpdateSelectionSummary(IReadOnlyList<ProcessInfo> selection)
    {
        var count = selection.Count;
        var instances = CountSelectionInstances(selection);

        SelectionCountText.Text = count > 1
            ? Strings.T("SelectionCount", count, instances)
            : string.Empty;
        SelectionCountBadge.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
        ClearSelectionBtn.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;

        var hasSelection = count > 0;
        var includesSelf = selection.Any(ProcessCommandPolicy.IncludesCurrentProcess);
        KillBtn.IsEnabled = hasSelection && !includesSelf;
        KillBtn.ToolTip = includesSelf ? Strings.T("ProcessSelfActionUnavailable") : count > 1
            ? Strings.T("EndSelectedTooltip", count)
            : HotkeyToolTipContent.WithShortcut(Strings.T("EndTaskTooltip"), Strings.T("DeleteKey"));
        AutomationProperties.SetName(KillBtn, count > 1 ? Strings.T("EndSelected", count) : Strings.T("EndTask"));
        // WPF TextBlocks share their parent's UI Automation peer, so the badge count is exposed
        // through the clear button, which does own a peer of its own.
        AutomationProperties.SetName(ClearSelectionBtn, Strings.T("SelectionCountShort", count));

        CompactView.SetEndTaskEnabled(hasSelection && !includesSelf);
        CompactView.SetSelectionSummary(count);
    }

    private void ClearSelectionBtn_Click(object sender, RoutedEventArgs e)
    {
        _syncingSelection = true;
        try
        {
            ProcGrid.SelectedItems.Clear();
            CompactView.ProcessGrid.SelectedItems.Clear();
        }
        finally
        {
            _syncingSelection = false;
        }

        SetSelectedProcess(null);
        UpdateSelectionSummary(Array.Empty<ProcessInfo>());
    }

    private void ThrottledSaveSettings()
    {
        _settingsSaveTimer.Stop();
        _settingsSaveTimer.Start();
    }

    /// <summary>
    /// Assigns the navigation tab captions and tooltips.
    /// <para>
    /// The tab buttons take their width from the label, so the first layout pass has to see
    /// the localized caption. This is called from the constructor for that reason: Loaded runs
    /// inside the first layout pass, and a caption change made from there is not measured
    /// again, which left the buttons sized for the XAML placeholder and clipped the label.
    /// </para>
    /// </summary>
    private void ApplyNavTabLabels()
    {
        TabProcessesText.Text = Strings.T("NavProcesses");
        TabPerformanceText.Text = Strings.T("NavPerformance");
        TabStartupText.Text = Strings.T("NavStartup");
        TabServicesText.Text = Strings.T("NavServices");
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(UpdateTitlebarNavigation));
        TabProcessesBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("NavProcessesTip"), KeyboardShortcuts.Processes);
        TabPerformanceBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("NavPerformanceTip"), KeyboardShortcuts.Performance);
        TabStartupBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("NavStartupTip"), KeyboardShortcuts.Startup);
        SettingsBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("NavSettingsTip"), KeyboardShortcuts.SettingsTooltip);
        AutomationProperties.SetName(SettingsBtn, Strings.T("NavSettings"));
    }

    private void ApplyTheme()
    {
        var theme = App.Settings.Theme;
        var tint = AccentTints.Resolve(App.Settings.AccentTint).Id;
        var intensity = AccentTints.NormalizeIntensity(App.Settings.ColorIntensity);
        var changed = _trayTheme != theme || _trayTint != tint || _trayIntensity != intensity;
        ThemeManager.Apply(theme, tint, intensity);
        if (!changed) return;

        _trayTheme = theme;
        _trayTint = tint;
        _trayIntensity = intensity;
        _trayService.UpdateTheme();

        // Nothing to re-color on the tabs: their icons are bound to the tab Foreground,
        // which resolves the theme brushes dynamically.
    }

    private void ApplyLanguage()
    {
        try
        {
            ApplyNavTabLabels();

            PerformanceTabContent?.RefreshLocalization();
            StartupTabContent?.RefreshLocalization();
            ServicesTabContent?.RefreshLocalization();
            SettingsTabContent?.RefreshLocalization();
            _aboutWindow?.RefreshLocalization();
            _updateNotice?.RefreshLocalization();

            SubtitleText.Text = Strings.T("AppSubtitle");
            FullBrandingPanel.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("About"), KeyboardShortcuts.About);
            DiskMetricCard.RefreshLocalization();
            AutomationProperties.SetName(FullBrandingPanel, Strings.T("About"));
            SearchHint.Text = Strings.T("SearchPlaceholder");
            LoaderOverlay.RefreshLocalization();
            GroupToggleBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("GroupByApp"), KeyboardShortcuts.GroupByApp);
            AutomationProperties.SetName(GroupToggleBtn, Strings.T("GroupByApp"));
            SystemFilterToggleBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("HideSystemProcesses"), KeyboardShortcuts.HideSystemProcesses);
            AutomationProperties.SetName(SystemFilterToggleBtn, Strings.T("HideSystemProcesses"));
            RefreshBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("Refresh"), KeyboardShortcuts.Refresh);
            NewTaskBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("RunNewTask"), KeyboardShortcuts.RunNewTask);
            AutomationProperties.SetName(NewTaskBtn, Strings.T("RunNewTask"));
            AutomationProperties.SetAcceleratorKey(NewTaskBtn, KeyboardShortcuts.RunNewTask);
            UpdateWidgetToggleHint();
            UpdatePill.ApplyLanguage();
            _metricsWidget?.ApplyLocalization();
            CpuMenuWidgetItem.Header = Strings.T("FloatingWidget");
            RamMenuWidgetItem.Header = Strings.T("FloatingWidget");
            CpuMenuSysInfoItem.Header = $"{Strings.T("SystemInformation")}...";
            RamMenuSysInfoItem.Header = $"{Strings.T("SystemInformation")}...";
            PauseDetectionBtn.ToolTip = _detectionPaused
                ? HotkeyToolTipContent.WithShortcut(Strings.T("ResumeDetection"), KeyboardShortcuts.PauseDetection)
                : HotkeyToolTipContent.WithShortcut(Strings.T("PauseDetection"), KeyboardShortcuts.PauseDetection);
            AutomationProperties.SetName(PauseDetectionBtn, _detectionPaused
                ? Strings.T("ResumeDetection")
                : Strings.T("PauseDetection"));
            KillBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("EndTaskTooltip"), Strings.T("DeleteKey"));
            RestartBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("Restart"), KeyboardShortcuts.RestartProcess);
            ClearBtn.ToolTip = Strings.T("Clear");
            HeavyFilterToggle.ToolTip = Strings.T("ShowHeavyProcesses");
            AutomationProperties.SetName(RefreshBtn, Strings.T("Refresh"));
            AutomationProperties.SetName(KillBtn, Strings.T("Kill"));
            AutomationProperties.SetName(RestartBtn, Strings.T("Restart"));
            AutomationProperties.SetName(ClearBtn, Strings.T("Clear"));
            AutomationProperties.SetName(HeavyFilterToggle, Strings.T("ShowHeavyProcesses"));
            FullModeToggleBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("CompactMode"), KeyboardShortcuts.ToggleCompact);
            AutomationProperties.SetName(FullModeToggleBtn, Strings.T("CompactMode"));
            MoreBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("MoreOptions"), KeyboardShortcuts.More);
            AutomationProperties.SetName(MoreBtn, Strings.T("MoreOptions"));
            if (MoreOptionsMenu != null)
            {
                MoreDonateItem.Header = Strings.T("Donate");
                MoreSysInfoItem.Header = $"{Strings.T("SystemInformation")}...";
                MoreRefreshItem.Header = Strings.T("RefreshProcesses");
                MoreCompactItem.Header = Strings.T("CompactMode");
                MoreColumnsItem.Header = Strings.T("Columns");
                MoreHelpItem.Header = Strings.T("Help");
                MoreStarItem.Header = Strings.T("GitHubStar");
                MoreDocsItem.Header = Strings.T("OnlineDocs");
                MoreFaqItem.Header = Strings.T("Faq");
                MoreChangelogItem.Header = Strings.T("Changelog");
                MoreReportIssueItem.Header = Strings.T("ReportIssue");
                MoreCopyDiagnosticsItem.Header = Strings.T("DiagnosticInfo");
                MoreWebsiteItem.Header = Strings.T("Website");
                MoreTrayPinItem.Header = Strings.T("TrayMenuPinTip");
                MoreCheckUpdatesItem.Header = Strings.T("CheckForUpdates");
                MoreAboutItem.Header = Strings.T("AboutCyberManager");
                MoreExitItem.Header = Strings.T("ExitCyberManager");
            }
            MinimizeBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("Minimize"), KeyboardShortcuts.Minimize);
            CloseBtn.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("Close"), KeyboardShortcuts.Close);
            UpdateMaximizeButtonIcon();
            StatsBorder.ToolTip = Strings.T("OpenSystemInfoTip");
            AutomationProperties.SetName(StatsBorder, Strings.T("SystemInformation"));
            UpdateMetricToolTips();
            SetStatus(Strings.T("Ready"));
            CompactView.ApplyLanguage();
            // Runs after the compact view re-localizes its own labels, so the resolved
            // empty-state message (no matches, filters, or a load error) is the one left on
            // screen instead of the generic "no processes found".
            UpdateEmptyState();
            CompactView.SetPinned(App.Settings.CompactAlwaysOnTop);
            _trayService.UpdateLocalization();
            _trayPinTipWindow?.RefreshLanguage();
            CategoryChipSizing.ReserveCountWidth(CategoryAllRadio, "CategoryAllCount");
            CategoryChipSizing.ReserveCountWidth(CategoryAppsRadio, "CategoryAppsCount");
            CategoryChipSizing.ReserveCountWidth(CategoryBgRadio, "CategoryBgCount");
            UpdateCategoryChips();

            if (ProcGrid.Columns.Count >= 7)
            {
                // Map by SortMemberPath instead of index so reordering or hiding columns
                // cannot mislabel the headers.
                var headerKeys = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["Name"] = "Process",
                    ["Status"] = "Status",
                    ["CpuPercent"] = "Cpu",
                    ["GpuPercent"] = "GpuPercent",
                    ["GpuEngineFormatted"] = "GpuEngine",
                    ["Pid"] = "Pid",
                    ["UserName"] = "User",
                    ["WorkingSetBytes"] = "Memory",
                    ["DiskBytesPerSecond"] = "DiskLedLabel",
                    ["ThreadCount"] = "Threads",
                    ["Priority"] = "Priority",
                    ["ExePath"] = "Path"
                };

                foreach (var column in ProcGrid.Columns)
                {
                    if (column.SortMemberPath is { } path && headerKeys.TryGetValue(path, out var key))
                    {
                        if (path == DiskHeaderMenu.CombinedSortColumn && column.Header is DiskSortHeaderContent diskHeader)
                            diskHeader.Label = Strings.T(key);
                        else
                            column.Header = Strings.T(key);
                    }
                }

                foreach (var c in ProcGrid.Columns)
                {
                    c.SortDirection = DiskHeaderMenu.ColumnShowsSort(c, _sortColumn) ? _sortDirection : null;
                }
                UpdateDiskSortPresentation(_isCompactMode ? CompactView.ActiveSortColumn : _sortColumn);
            }
            foreach (var c in CompactView.ProcessGrid.Columns)
            {
                c.SortDirection = DiskHeaderMenu.ColumnShowsSort(c, _sortColumn) ? _sortDirection : null;
            }

            if (ProcContextMenu != null)
            {
                ContextKillItem.Header = Strings.T("Kill");
                ContextPropertiesItem.Header = Strings.T("ProcessProperties");
                ContextKillItem.InputGestureText = Strings.T("DeleteKey");
                ContextKillTreeItem.InputGestureText = $"Shift+{Strings.T("DeleteKey")}";
                ContextRestartItem.InputGestureText = KeyboardShortcuts.RestartProcess;
                ContextCopyPathItem.InputGestureText = KeyboardShortcuts.CopyPath;
                ContextCopyInfoItem.InputGestureText = KeyboardShortcuts.CopyProcessInfo;
                ContextKillTreeItem.Header = Strings.T("KillTree");
                ContextRestartItem.Header = Strings.T("Restart");
                ContextSuspendItem.Header = Strings.T("Suspend");
                ContextResumeItem.Header = Strings.T("Resume");
                ContextSetPriorityItem.Header = Strings.T("SetPriority");
                ContextPriorityRealTimeItem.Header = Strings.T("PriorityRealTime");
                ContextPriorityHighItem.Header = Strings.T("PriorityHigh");
                ContextPriorityAboveNormalItem.Header = Strings.T("PriorityAboveNormal");
                ContextPriorityNormalItem.Header = Strings.T("PriorityNormal");
                ContextPriorityBelowNormalItem.Header = Strings.T("PriorityBelowNormal");
                ContextPriorityIdleItem.Header = Strings.T("PriorityIdle");
                ContextCopyPathItem.Header = Strings.T("CopyPath");
                ContextCopyInfoItem.Header = Strings.T("CopyProcessInfo");
                ContextOpenFolderItem.Header = Strings.T("OpenFolder");
                ContextSearchOnlineItem.Header = Strings.T("SearchOnline");

                // Refresh state-dependent text that carries a localized reason. The selection
                // summary is re-applied afterwards because it rewrites the End Task labels that
                // the localization code above has just reset to their neutral form.
                UpdateRestartControls(Selected);
                UpdateSelectionSummary(GetActiveSelection());
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"ApplyLanguage error: {ex}");
            return;
        }
        _appliedLanguageCode = Strings.Current.Code;
    }

}
