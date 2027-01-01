using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.Core.Engine;
using CyberManager.UI.Services;

namespace CyberManager.UI.Controls;

public partial class CompactProcessView : UserControl
{
    public static readonly DependencyProperty ItemsSourceProperty =
        DependencyProperty.Register(
            nameof(ItemsSource),
            typeof(IEnumerable),
            typeof(CompactProcessView),
            new PropertyMetadata(null, OnItemsSourceChanged));

    public static readonly DependencyProperty SelectedItemProperty =
        DependencyProperty.Register(
            nameof(SelectedItem),
            typeof(object),
            typeof(CompactProcessView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty RowFontSizeProperty =
        DependencyProperty.Register(
            nameof(RowFontSize),
            typeof(double),
            typeof(CompactProcessView),
            new PropertyMetadata(12.0, OnRowFontSizeChanged));

    // Row text size range shared with the full-mode footer slider.
    private const double MinRowFontSize = 11;
    private const double MaxRowFontSize = 17;
    private const double BaseRowFontSize = 13;
    // Fixed-width columns designed for the 13px base; they scale with the zoom so the
    // numeric cells never clip at the larger end of the range. The total columns never
    // shrink below what their header needs: the total sits one step above the row text,
    // so "100.0%" at the largest zoom needs room for its bold tabular digits, the header's
    // 8px padding and the 12px sort arrow.
    private const double BasePidColumnWidth = 62;
    private const double BaseCpuColumnWidth = 72;
    private const double BaseMemoryColumnWidth = 82;
    // The disk rate column fits "999.9 MB/s" at the base size; its header ("DISQUE" in
    // French) plus the activity lamp and the sort arrow needs at least 88 DIP, so the column
    // never shrinks past it.
    private const double BaseDiskColumnWidth = 88;
    private const double MinCpuColumnWidth = 68;
    private const double MinDiskColumnWidth = 88;
    private bool _syncingRowFontSize;

    private bool _syncingSearch;
    private bool _syncingHeavyFilter;
    private bool _syncingGroupToggle;
    private bool _syncingSystemFilter;
    private bool _brandTitleVisible;
    private double _brandTitleWidth;
    private string? _widgetToggleLabel;
    private string? _widgetToggleShortcut;
    private bool _listFitQueued;
    internal int ListFitUpdateCount { get; private set; }
    private double _cpuPercent;
    private double _ramPercent;
    private double _usedRamGb;
    private string _cpuModelName = "";
    private double _totalRamGb;
    private DiskTelemetrySnapshot _diskSnapshot = new();
    // Created when the matching column header loads; a recycled header gets a fresh tooltip.
    private MetricToolTipContent? _cpuTip;
    private MetricToolTipContent? _ramTip;
    private MetricToolTipContent? _diskTip;
    private DataGridColumnHeader? _diskHeader;
    private string _activeSortColumn = "CpuPercent";

    // Fallbacks for the theme colours: only used if the resource is missing (design time, tests).
    private static readonly Color CpuFallback = Color.FromRgb(0x10, 0xB9, 0x81);
    private static readonly Color RamFallback = Color.FromRgb(0x24, 0xA6, 0xB5);
    private static readonly Color DiskFallback = Color.FromRgb(0xA7, 0x8B, 0xFA);

    private readonly double? _pixelsPerDipOverride;

    // Left-button press on the branding: About opens only if the pointer does not move beyond
    // the drag threshold, so dragging the window from the branding keeps working.
    private Point _brandingPressPoint;
    private bool _brandingPressed;
    private const double BrandingClickThreshold = 4.0;

    public CompactProcessView() : this(null) { }

    internal CompactProcessView(ResourceDictionary? resources, double? pixelsPerDipOverride = null)
    {
        _pixelsPerDipOverride = pixelsPerDipOverride;
        if (resources is not null) Resources = resources;
        InitializeComponent();
        DiskHeader.Led.StateChanged += (_, _) => UpdateMetricToolTips();
        DiskHeader.OpenPerformanceRequested += (_, _) => DiskPerformanceRequested?.Invoke(this, EventArgs.Empty);
        UpdateDiskMetrics(_diskSnapshot);
        ApplyRowFontSizeLayout();
        CompactTitleBar.SizeChanged += (_, _) => UpdateHeaderFit();
        CompactTitleBarActions.SizeChanged += (_, _) => UpdateHeaderFit();
        SearchHistoryInput.Attach(CompactSearchBar, SearchBox, ClearSearchButton,
            () => SearchHistoryRequested?.Invoke(CompactSearchBar, EventArgs.Empty),
            () => SearchHistoryDismissRequested?.Invoke(), SearchBox.Clear);
        ApplyLanguage();
        Loaded += (_, _) => { QueueListFit(); UpdateHeaderFit(); };
        IsVisibleChanged += (_, _) => { if (IsVisible) { QueueListFit(); UpdateHeaderFit(); } };
    }

    // The bar carries branding and the window actions only, so the wordmark fits at every
    // width the compact window reaches on a normal monitor (its minimum is 500 DIP; branding
    // takes 30 DIP, the nine actions ~255 DIP, the wordmark ~97 DIP and the update pill adds
    // 28 DIP). The gate stays for tiny work areas, where KeepWindowInWorkArea lowers the
    // minimum below that budget.

    /// <summary>
    /// Shows the app wordmark only when the remaining space fits it completely with breathing
    /// room on both sides.
    /// </summary>
    internal void UpdateHeaderFit()
    {
        var barWidth = CompactTitleBar.ActualWidth;
        if (barWidth <= 0) return;
        SetBrandTitleVisible(ShouldShowBrandTitle(barWidth));
    }

    private void SetBrandTitleVisible(bool visible)
    {
        if (_brandTitleVisible == visible) return;
        _brandTitleVisible = visible;
        CompactBrandTitle.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    private const double CompactBrandTitleMinGap = 10;

    // Tests exercise another DPI scale without a physical monitor at that scale.
    private double PixelsPerDip => _pixelsPerDipOverride ?? VisualTreeHelper.GetDpi(this).PixelsPerDip;

    private bool ShouldShowBrandTitle(double barWidth)
    {
        var titleShift = CompactBrandTitle.Margin.Left + CompactBrandTitle.Margin.Right + BrandTitleWidth();
        // When the title is visible, BrandingPanel includes it; subtract that shift so the
        // decision always compares against the icon-only width and cannot oscillate.
        var brandSlot = LayoutWidth(BrandingPanel) - (_brandTitleVisible ? titleShift : 0);
        var actionsSlot = LayoutWidth(CompactTitleBarActions);
        var free = barWidth - (brandSlot + titleShift + actionsSlot);
        return free >= 2 * CompactBrandTitleMinGap;
    }

    private static double LayoutWidth(FrameworkElement element) =>
        element.ActualWidth + element.Margin.Left + element.Margin.Right;

    private double BrandTitleWidth()
    {
        if (_brandTitleWidth > 0) return _brandTitleWidth;
        var dpi = PixelsPerDip;
        var family = CompactBrandTitle.FontFamily;
        var size = CompactBrandTitle.FontSize;
        var prefix = new FormattedText("Cyber", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(family, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal), size, Brushes.Black, dpi);
        var suffix = new FormattedText("Manager", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, Brushes.Black, dpi);
        // Round up plus a pixel so the hidden estimate never understates the laid-out text
        // width across DPI and font rounding; an optimistic estimate would show the wordmark
        // briefly and hide it again on the next resize step.
        _brandTitleWidth = Math.Ceiling(prefix.WidthIncludingTrailingWhitespace + suffix.WidthIncludingTrailingWhitespace) + 1;
        return _brandTitleWidth;
    }

    private static void OnItemsSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not CompactProcessView view) return;
        if (e.OldValue is INotifyCollectionChanged oldCollection)
            oldCollection.CollectionChanged -= view.OnSourceCollectionChanged;
        if (e.NewValue is INotifyCollectionChanged newCollection)
            newCollection.CollectionChanged += view.OnSourceCollectionChanged;
        view.QueueListFit();
    }

    private void OnSourceCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        QueueListFit();

    private void QueueListFit()
    {
        if (!IsLoaded || !IsVisible || _listFitQueued) return;
        _listFitQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            _listFitQueued = false;
            if (IsLoaded && IsVisible) UpdateListFit();
        }));
    }

    private void CompactGrid_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateListFit();

    /// <summary>
    /// Keeps the compact list from hugging the top of the window when it holds fewer rows
    /// than fit: with few processes (a quiet system or an active filter) the rows used to
    /// sit at the very top and leave an empty void below them, which read as broken layout.
    /// When the content is shorter than the available height the grid shrinks to its rows
    /// and centers itself vertically; otherwise it stretches and scrolls as usual.
    /// </summary>
    private void UpdateListFit()
    {
        if (!IsLoaded || !IsVisible) return;
        ListFitUpdateCount++;

        int rows = CompactGrid.Items?.Count ?? 0;
        // Measure the list slot, never the grid itself: once the grid shrinks to its rows, its
        // own height would read as "not fitting" on the next pass and stretch it again, which
        // oscillated with every layout pass. The host row keeps the full available height.
        if (CompactGrid.Parent is not FrameworkElement slot || slot.ActualHeight <= 0) return;
        double available = slot.ActualHeight;
        if (rows == 0) return;

        // 26 matches the DataGridRow Height setter in this view's row style.
        double content = CompactGrid.ColumnHeaderHeight + (rows * CompactRowHeight) + 2;
        bool fits = available > content + 8;
        if (!fits)
        {
            if (double.IsNaN(CompactGrid.Height) && CompactGrid.VerticalAlignment == VerticalAlignment.Stretch) return;
            CompactGrid.Height = double.NaN;
            CompactGrid.VerticalAlignment = VerticalAlignment.Stretch;
            return;
        }
        if (Math.Abs(CompactGrid.Height - content) < 0.01 && CompactGrid.VerticalAlignment == VerticalAlignment.Center) return;
        CompactGrid.Height = content;
        CompactGrid.VerticalAlignment = VerticalAlignment.Center;
    }

    private const double CompactRowHeight = 26;

    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public object? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    public double RowFontSize
    {
        get => (double)GetValue(RowFontSizeProperty);
        set => SetValue(RowFontSizeProperty, value);
    }

    private static void OnRowFontSizeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CompactProcessView view) view.ApplyRowFontSizeLayout();
    }

    /// <summary>
    /// Mirrors the row text size into the compact zoom slider and px readout and scales the
    /// fixed-width numeric columns so they keep fitting the text across the 11-17px range.
    /// The total columns can be widened but never narrowed below what their header shows.
    /// </summary>
    private void ApplyRowFontSizeLayout()
    {
        var size = Math.Clamp(RowFontSize, MinRowFontSize, MaxRowFontSize);
        _syncingRowFontSize = true;
        try
        {
            if (CompactFontSizeSlider is not null && Math.Abs(CompactFontSizeSlider.Value - size) > 0.01)
                CompactFontSizeSlider.Value = size;
            if (CompactFontSizeLabel is not null)
                CompactFontSizeLabel.Text = $"{size:F0}px";
        }
        finally
        {
            _syncingRowFontSize = false;
        }

        if (CpuHeader is not null)
        {
            var totalSize = size + 1;
            CpuHeader.TotalFontSize = totalSize;
            RamHeader.TotalFontSize = totalSize;
            DiskHeader.TotalFontSize = totalSize;
            if (CompactGrid is not null)
                CompactGrid.ColumnHeaderHeight = CurrentHeaderHeight(totalSize);
        }

        if (CompactGrid is not null)
        {
            var scale = size / BaseRowFontSize;
            foreach (var column in CompactGrid.Columns)
            {
                double? baseWidth = column.SortMemberPath switch
                {
                    "Pid" => BasePidColumnWidth,
                    "CpuPercent" => BaseCpuColumnWidth,
                    "WorkingSetBytes" => BaseMemoryColumnWidth,
                    "DiskBytesPerSecond" => BaseDiskColumnWidth,
                    _ => null
                };
                if (baseWidth is not double width) continue;
                var minWidth = column.SortMemberPath switch
                {
                    "CpuPercent" => MinCpuColumnWidth,
                    "DiskBytesPerSecond" => MinDiskColumnWidth,
                    _ => 0
                };
                // Keep the declared width at or above the minimum the header needs; leaving
                // Width below MinWidth makes the first resize gesture jump to the coerced value.
                var target = Math.Max(Math.Round(width * scale), minWidth);
                if (double.IsNaN(column.Width.Value) || Math.Abs(column.Width.Value - target) > 0.01)
                    column.Width = new DataGridLength(target);
                if (IsTotalColumn(column) || minWidth > 0)
                    column.MinWidth = target;
            }
        }
    }

    /// <summary>
    /// Two stacked lines (11.5px label over the total) need more room as the total grows; the
    /// 36 DIP base stays for the default sizes and the band grows only at the upper zoom steps.
    /// The Disk header adds one small line while it shows the active sort mode.
    /// </summary>
    private static double HeaderHeightFor(double totalFontSize) =>
        Math.Max(36, Math.Ceiling((11.5 + totalFontSize) * 1.34 + 2.5));

    private double CurrentHeaderHeight(double totalFontSize) =>
        HeaderHeightFor(totalFontSize) + (DiskHeader.IsSortModeVisible ? DiskHeaderContent.SortModeLineHeight : 0);

    private void CompactFontSizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncingRowFontSize || CompactFontSizeLabel is null) return;
        var size = Math.Clamp(Math.Round(e.NewValue), MinRowFontSize, MaxRowFontSize);
        if (Math.Abs(RowFontSize - size) > 0.01)
            RowFontSize = size;
        else
            CompactFontSizeLabel.Text = $"{size:F0}px";
        RowFontSizeChanged?.Invoke(this, size);
    }

    public DataGrid ProcessGrid => CompactGrid;

    public string SearchText => SearchBox.Text;

    /// <summary>The search box as a <see cref="FrameworkElement"/> for focus placement by the host.</summary>
    internal FrameworkElement SearchBoxElement => SearchBox;

    public bool IsSearchFocused => SearchBox.IsFocused;

    public bool IsHeavyFilterEnabled => HeavyFilterToggle.IsChecked == true;

    public bool IsSearchBarSource(DependencyObject? source) =>
        IsDescendantOf(source, CompactSearchBar);

    public event EventHandler? SearchChanged;
    public event EventHandler? SearchSubmitted;
    public event EventHandler? SearchHistoryRequested;

    /// <summary>Host claims Down from the search box (walks into the open history panel). True when handled.</summary>
    public event Func<bool>? SearchHistoryDownRequested;

    /// <summary>Host claims Escape from the search box (dismisses the open history panel). True when handled.</summary>
    public event Func<bool>? SearchHistoryDismissRequested;

    /// <summary>The compact search box lost keyboard focus; the host closes its history panel if focus left the box and panel.</summary>
    public event EventHandler? SearchFocusLost;
    public event EventHandler? HeavyFilterChanged;
    public event EventHandler<ProcessCategoryFilter>? CategoryFilterChanged;
    public event RoutedEventHandler? ToggleRequested;
    public event RoutedEventHandler? EndTaskRequested;
    public event RoutedEventHandler? RestartRequested;
    public event RoutedEventHandler? NewTaskRequested;
    public event RoutedEventHandler? RefreshRequested;
    public event EventHandler<bool>? GroupByAppChanged;
    public event EventHandler<bool>? HideSystemProcessesChanged;
    public event EventHandler<double>? RowFontSizeChanged;
    public event RoutedEventHandler? WidgetToggleRequested;
    public event RoutedEventHandler? PauseDetectionRequested;
    public event RoutedEventHandler? PinRequested;
    public event RoutedEventHandler? SettingsRequested;
    public event RoutedEventHandler? MoreRequested;
    public event RoutedEventHandler? AboutRequested;
    public event RoutedEventHandler? MinimizeRequested;
    public event RoutedEventHandler? CloseRequested;
    public event RoutedEventHandler? DragRequested;
    public event RoutedEventHandler? MaximizeRequested;
    public event RoutedEventHandler? ClearSelectionRequested;

    /// <summary>Host-owned sort column, used to check the active item in the Disk header menu.</summary>
    public string ActiveSortColumn
    {
        get => _activeSortColumn;
        set
        {
            var next = value ?? string.Empty;
            if (string.Equals(_activeSortColumn, next, StringComparison.Ordinal)) return;
            _activeSortColumn = next;
            UpdateDiskSortPresentation();
        }
    }

    /// <summary>Mirrors the active Disk sort mode into the header, tooltip and accessible state.</summary>
    private void UpdateDiskSortPresentation()
    {
        DiskHeader.SetSortState(_activeSortColumn);
        if (CompactGrid is not null)
        {
            var totalSize = Math.Clamp(RowFontSize, MinRowFontSize, MaxRowFontSize) + 1;
            CompactGrid.ColumnHeaderHeight = CurrentHeaderHeight(totalSize);
        }
        var state = DiskHeaderMenu.SortStateText(_activeSortColumn);
        if (_diskHeader is not null)
        {
            AutomationProperties.SetName(_diskHeader, DiskHeader.Label);
            AutomationProperties.SetItemStatus(_diskHeader, state);
            AutomationProperties.SetHelpText(_diskHeader, DiskHeaderMenu.HeaderMenuHint);
        }
        UpdateMetricToolTips();
    }

    public event EventHandler? DiskPerformanceRequested;
    public event EventHandler<string>? SortColumnRequested;

    /// <summary>Raised after the user toggles a compact column, so the host can persist the layout.</summary>
    public event EventHandler? ColumnVisibilityChanged;

    /// <summary>Comma-separated paths of the compact columns currently hidden.</summary>
    internal string HiddenColumns => string.Join(",",
        CompactGrid.Columns
            .Where(column => column.Visibility != Visibility.Visible)
            .Select(column => column.SortMemberPath)
            .Where(path => !string.IsNullOrWhiteSpace(path)));

    /// <summary>
    /// Applies a persisted column layout. Unlike the full grid, compact mode allows every
    /// column to be hidden; the empty header strip and More > Columns restore them.
    /// </summary>
    internal void ApplyHiddenColumns(string? hiddenColumns)
    {
        var hidden = (hiddenColumns ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var column in CompactGrid.Columns)
        {
            if (string.IsNullOrWhiteSpace(column.SortMemberPath)) continue;
            column.Visibility = hidden.Contains(column.SortMemberPath)
                ? Visibility.Collapsed
                : Visibility.Visible;
        }
    }

    /// <summary>Raised when the update pill is activated. The host owns the confirm/download flow.</summary>
    public event EventHandler? UpdateRequested;

    public void ApplyLanguage()
    {
        NewTaskButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("RunNewTask"), KeyboardShortcuts.RunNewTask);
        AutomationProperties.SetName(NewTaskButton, Strings.T("RunNewTask"));
        AutomationProperties.SetAcceleratorKey(NewTaskButton, KeyboardShortcuts.RunNewTask);
        EndTaskButton.ToolTip = HotkeyToolTipContent.WithShortcut(
            Strings.T("EndTaskTooltip"),
            Strings.T("DeleteKey"));
        RestartButton.ToolTip = HotkeyToolTipContent.WithShortcut(
            Strings.T("Restart"),
            KeyboardShortcuts.RestartProcess);
        AutomationProperties.SetName(RestartButton, Strings.T("Restart"));
        ToolTipService.SetShowOnDisabled(RestartButton, true);
        PauseDetectionButton.ToolTip = HotkeyToolTipContent.WithShortcut(
            Strings.T("PauseDetection"),
            KeyboardShortcuts.PauseDetection);
        AutomationProperties.SetName(PauseDetectionButton, Strings.T("PauseDetection"));
        RefreshButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("Refresh"), KeyboardShortcuts.Refresh);
        AutomationProperties.SetName(RefreshButton, Strings.T("Refresh"));
        GroupToggleButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("GroupByApp"), KeyboardShortcuts.GroupByApp);
        AutomationProperties.SetName(GroupToggleButton, Strings.T("GroupByApp"));
        SystemFilterToggleButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("HideSystemProcesses"), KeyboardShortcuts.HideSystemProcesses);
        AutomationProperties.SetName(SystemFilterToggleButton, Strings.T("HideSystemProcesses"));
        ApplyWidgetToggleHint();
        PinButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("CompactPinHint"), KeyboardShortcuts.TogglePin);
        UpdateHeaderFit();
        UpdateMetricToolTips();
        ModeButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("FullMode"), KeyboardShortcuts.ToggleCompact);
        AutomationProperties.SetName(ModeButton, Strings.T("FullMode"));
        BrandingPanel.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("About"), KeyboardShortcuts.About);
        AutomationProperties.SetName(BrandingPanel, Strings.T("About"));
        UpdatePill.ApplyLanguage();
        SettingsButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("Settings"), KeyboardShortcuts.SettingsTooltip);
        MoreButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("MoreOptions"), KeyboardShortcuts.More);
        CloseButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("Close"), KeyboardShortcuts.Close);
        SearchHint.Text = Strings.T("SearchPlaceholder");
        ClearSearchButton.ToolTip = Strings.T("Clear");
        HeavyFilterToggle.ToolTip = Strings.T("ShowHeavyProcesses");
        UpdateCategoryFilterToolTip();
        AutomationProperties.SetName(PinButton, Strings.T("AlwaysOnTop"));
        AutomationProperties.SetName(SettingsButton, Strings.T("Settings"));
        AutomationProperties.SetName(MoreButton, Strings.T("MoreOptions"));
        MinimizeButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("Minimize"), KeyboardShortcuts.Minimize);
        AutomationProperties.SetName(MinimizeButton, Strings.T("Minimize"));
        AutomationProperties.SetName(CloseButton, Strings.T("Close"));
        AutomationProperties.SetName(SearchBox, Strings.T("SearchProcesses"));
        AutomationProperties.SetName(ClearSearchButton, Strings.T("Clear"));
        AutomationProperties.SetName(HeavyFilterToggle, Strings.T("ShowHeavyProcesses"));
        AutomationProperties.SetName(EndTaskButton, Strings.T("Kill"));
        AutomationProperties.SetName(CompactGrid, Strings.T("Processes"));
        EmptyStateText.Text = Strings.T("NoProcesses");
        LoaderOverlay.RefreshLocalization();
        // Localize by sort key instead of column index, so hiding or reordering columns
        // never mislabels a header.
        LocalizeColumn("Name", "Process");
        LocalizeColumn("Pid", "Pid");
        // The compact disk header reuses the short "DISK" caption: it is the only disk wording
        // that fits the column in every locale, and its total and lamp sit under and beside it.
        DiskHeader.Label = Strings.T("DiskLedLabel");
        DiskHeader.SetOpenPerformanceText(
            Strings.T("OpenDiskPerformance"),
            HotkeyToolTipContent.WithShortcut(Strings.T("OpenDiskPerformance"), KeyboardShortcuts.Disks));
        UpdateDiskSortPresentation();
        // The compact memory column is labelled RAM, like the total above it: the key reads
        // "RAM" in every shipped locale, while the full grid's "Memory" label (German
        // "Arbeitsspeicher") is wider than this column.
        CpuHeader.Label = Strings.T("Cpu");
        RamHeader.Label = Strings.T("Ram");
    }

    private void LocalizeColumn(string sortMemberPath, string stringKey)
    {
        var column = CompactGrid.Columns.FirstOrDefault(c =>
            string.Equals(c.SortMemberPath, sortMemberPath, StringComparison.Ordinal));
        if (column is not null) column.Header = Strings.T(stringKey);
    }

    public void SetSearchText(string value)
    {
        if (string.Equals(SearchBox.Text, value, StringComparison.Ordinal))
        {
            UpdateSearchVisuals();
            return;
        }

        _syncingSearch = true;
        try
        {
            SearchBox.Text = value;
            SearchBox.CaretIndex = SearchBox.Text.Length;
        }
        finally
        {
            _syncingSearch = false;
        }

        UpdateSearchVisuals();
    }

    public void SetStatus(string value) { StatusText.Text = value; }
    public void SetStatusToolTip(string? value) => StatusText.ToolTip = value;

    public void UpdateDiskMetrics(DiskTelemetrySnapshot snapshot)
    {
        _diskSnapshot = snapshot;
        var ready = snapshot.Status == DiskMetricsStatus.Ready;
        var active = ready ? Math.Clamp(snapshot.Combined.ActivePercent, 0, 100) : 0;
        DiskHeader.Total = ready ? $"{active:F1}%" : "—";
        DiskHeader.TotalBrush = DiskTotalBrush(active);
        UpdateMetricToolTips();
    }

    /// <summary>Feeds one disk activity probe to the header lamp.</summary>
    public void SetDiskActivity(DiskActivityReading reading) => DiskHeader.SetActivity(reading);

    private static SolidColorBrush DiskTotalBrush(double active) =>
        UsageHeat.Solid(active, UsageHeat.FromResource("DiskColor", DiskFallback));

    public void SetSystemMetrics(double cpuPercent, double ramPercent, double usedRamGb, string? cpuModelName, double totalRamGb)
    {
        _cpuPercent = cpuPercent;
        _ramPercent = ramPercent;
        _usedRamGb = usedRamGb;
        _cpuModelName = cpuModelName?.Trim() ?? "";
        _totalRamGb = totalRamGb;

        // Totals sit under their column label in the metric's colour and turn red once usage
        // is critical, the same ramp the full window's metric values use.
        CpuHeader.Total = $"{cpuPercent:F1}%";
        RamHeader.Total = $"{ramPercent:F1}%";
        CpuHeader.TotalBrush = UsageHeat.Solid(cpuPercent, UsageHeat.FromResource("CpuColor", CpuFallback));
        RamHeader.TotalBrush = UsageHeat.Solid(ramPercent, UsageHeat.FromResource("RamColor", RamFallback));

        UpdateMetricToolTips();
    }

    private void UpdateMetricToolTips()
    {
        var cpuModel = string.IsNullOrWhiteSpace(_cpuModelName) ? Strings.T("Unknown") : _cpuModelName;
        _cpuTip?.SetContent(
            Strings.T("Cpu"),
            $"{_cpuPercent:F1}%",
            UsageHeat.Solid(_cpuPercent, UsageHeat.FromResource("CpuColor", CpuFallback)),
            $"{Strings.T("CpuModel")}: {cpuModel}");
        _ramTip?.SetContent(
            Strings.T("Ram"),
            $"{_ramPercent:F1}%",
            UsageHeat.Solid(_ramPercent, UsageHeat.FromResource("RamColor", RamFallback)),
            $"{Strings.T("TotalRam", _totalRamGb)}\n{Strings.T("MemTotal", _usedRamGb)}");
        var diskReady = _diskSnapshot.Status == DiskMetricsStatus.Ready;
        var disk = _diskSnapshot.Combined;
        var active = Math.Clamp(disk.ActivePercent, 0, 100);
        var diskDetail = diskReady
            ? Strings.T("DiskMetricSummary", DiskMetricFormatting.Rate(disk.ReadBytesPerSecond), DiskMetricFormatting.Rate(disk.WriteBytesPerSecond))
              + "\n" + Strings.T(DiskActivityLed.StateLabelKey(DiskHeader.ActivityState))
            : Strings.T(_diskSnapshot.Status == DiskMetricsStatus.WarmingUp ? "DiskWarmingUp" : "DiskUnavailable");
        var sortState = DiskHeaderMenu.SortStateText(_activeSortColumn);
        _diskTip?.SetContent(
            Strings.T("DiskActivity"),
            diskReady ? $"{active:F1}%" : "—",
            DiskTotalBrush(active),
            diskDetail,
            string.IsNullOrEmpty(sortState) ? null : sortState);
    }

    private DataGridColumn? ColumnBySort(string sortMemberPath) =>
        CompactGrid.Columns.FirstOrDefault(c => string.Equals(c.SortMemberPath, sortMemberPath, StringComparison.Ordinal));

    // A total column keeps its header minimum while scaling so the total above the row values
    // never clips. Visibility is independent: compact mode allows hiding every column.
    private static bool IsTotalColumn(DataGridColumn column) =>
        column.SortMemberPath is "CpuPercent" or "WorkingSetBytes" or "DiskBytesPerSecond";

    public void SetEmptyState(bool empty, string? message = null)
    {
        EmptyStateText.Text = message ?? Strings.T("NoProcesses");
        CompactGrid.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        EmptyStateText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// Shows or hides the loading overlay. The main window drives this together with the full
    /// view's overlay, so both modes always agree on whether the list is still loading.
    /// </summary>
    public void SetLoading(bool loading) =>
        LoaderOverlay.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;

    public void SetEndTaskEnabled(bool enabled) => EndTaskButton.IsEnabled = enabled;

    /// <summary>
    /// Reflects the current multi-selection on the compact action bar: a badge with the selected
    /// row count, and an "End Task" button whose tooltip advertises the batch size. The compact
    /// bar is narrow, so it shows the row count only.
    /// </summary>
    public void SetSelectionSummary(int count)
    {
        SelectionBadge.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
        SelectionCountText.Text = count > 1 ? Strings.T("SelectionCountShort", count) : string.Empty;
        EndTaskButton.ToolTip = count > 1
            ? Strings.T("EndSelectedTooltip", count)
            : HotkeyToolTipContent.WithShortcut(Strings.T("EndTaskTooltip"), Strings.T("DeleteKey"));
        AutomationProperties.SetName(
            EndTaskButton,
            count > 1 ? Strings.T("EndSelected", count) : Strings.T("EndTask"));
        // The badge text itself is not exposed to UI Automation (TextBlocks share their parent's
        // peer), so the count is also published through the clear button, which owns a peer.
        AutomationProperties.SetName(ClearSelectionButton, Strings.T("SelectionCountShort", count));
    }

    public void SetRestartEnabled(bool enabled) => RestartButton.IsEnabled = enabled;

    /// <summary>
    /// Enables or disables the restart button and sets its tooltip. When the reason is
    /// <c>null</c> the plain informative tooltip (name + shortcut) is shown, which covers the
    /// "nothing selected" case. A disabled control keeps its tooltip visible only when
    /// <c>ToolTipService.ShowOnDisabled</c> is set, which <see cref="ApplyLanguage"/> handles.
    /// </summary>
    public void SetRestartState(bool enabled, string? unavailableReason)
    {
        RestartButton.IsEnabled = enabled;
        RestartButton.ToolTip = string.IsNullOrWhiteSpace(unavailableReason)
            ? HotkeyToolTipContent.WithShortcut(Strings.T("Restart"), KeyboardShortcuts.RestartProcess)
            : unavailableReason;
    }

    /// <summary>
    /// Reflects the freeze state on the compact pause button: a play icon while frozen and a
    /// pause icon while running, plus the matching tooltip.
    /// </summary>
    public void SetDetectionPaused(bool paused)
    {
        PauseDetectionButton.IsChecked = paused;
        PauseDetectionIcon.Data = Geometry.Parse(paused
            ? "M 5,3 L 19,12 L 5,21 Z"
            : "M 5,3 H 9 V 21 H 5 Z M 15,3 H 19 V 21 H 15 Z");

        PauseDetectionButton.ToolTip = paused
            ? HotkeyToolTipContent.WithShortcut(Strings.T("ResumeDetection"), KeyboardShortcuts.PauseDetection)
            : HotkeyToolTipContent.WithShortcut(Strings.T("PauseDetection"), KeyboardShortcuts.PauseDetection);
        AutomationProperties.SetName(PauseDetectionButton, paused
            ? Strings.T("ResumeDetection")
            : Strings.T("PauseDetection"));
    }

    public void SetHeavyFilter(bool enabled)
    {
        if (IsHeavyFilterEnabled == enabled) return;

        _syncingHeavyFilter = true;
        try
        {
            HeavyFilterToggle.IsChecked = enabled;
        }
        finally
        {
            _syncingHeavyFilter = false;
        }
    }

    /// <summary>Reflects the floating widget visibility on the titlebar toggle.</summary>
    public void SetWidgetVisible(bool visible) => WidgetToggleButton.IsChecked = visible;

    /// <summary>
    /// Sets the widget toggle's label and shortcut hint. The host owns the widget shortcut, so
    /// the hint comes from there; both titlebars show the same button and the same hint.
    /// </summary>
    public void SetWidgetToggleHint(string label, string? shortcut)
    {
        _widgetToggleLabel = label;
        _widgetToggleShortcut = shortcut;
        ApplyWidgetToggleHint();
    }

    private void ApplyWidgetToggleHint()
    {
        var label = _widgetToggleLabel ?? Strings.T("FloatingWidget");
        WidgetToggleButton.ToolTip = string.IsNullOrEmpty(_widgetToggleShortcut)
            ? label
            : HotkeyToolTipContent.WithShortcut(label, _widgetToggleShortcut);
        AutomationProperties.SetName(WidgetToggleButton, label);
    }

    /// <summary>Reflects the group-by-application setting on the compact action bar.</summary>
    public void SetGroupByApp(bool enabled)
    {
        if (GroupToggleButton.IsChecked == enabled) return;

        _syncingGroupToggle = true;
        try
        {
            GroupToggleButton.IsChecked = enabled;
        }
        finally
        {
            _syncingGroupToggle = false;
        }
    }

    /// <summary>Reflects the hide-system-processes setting on the compact action bar.</summary>
    public void SetHideSystemProcesses(bool enabled)
    {
        if (SystemFilterToggleButton.IsChecked == enabled) return;

        _syncingSystemFilter = true;
        try
        {
            SystemFilterToggleButton.IsChecked = enabled;
        }
        finally
        {
            _syncingSystemFilter = false;
        }
    }

    private int _cachedTotalCount;
    private int _cachedAppsCount;
    private int _cachedBgCount;
    private ProcessCategoryFilter _currentCategoryFilter = ProcessCategoryFilter.All;
    private DateTime _categoryFilterMenuDismissedAtUtc = DateTime.MinValue;
    private static readonly TimeSpan CategoryMenuReopenGuard = TimeSpan.FromMilliseconds(400);

    public void UpdateCategoryFilterState(ProcessCategoryFilter filter, int totalCount, int appsCount, int bgCount)
    {
        _currentCategoryFilter = filter;
        _cachedTotalCount = totalCount;
        _cachedAppsCount = appsCount;
        _cachedBgCount = bgCount;

        if (CategoryFilterButton != null)
        {
            CategoryFilterButton.Tag = filter != ProcessCategoryFilter.All ? "Active" : null;
        }

        UpdateCategoryFilterToolTip();
    }

    private void UpdateCategoryFilterToolTip()
    {
        if (CategoryFilterButton == null) return;

        string tipText = _currentCategoryFilter switch
        {
            ProcessCategoryFilter.Applications => $"{Strings.T("CategoryApps")} ({_cachedAppsCount})",
            ProcessCategoryFilter.Background => $"{Strings.T("CategoryBackground")} ({_cachedBgCount})",
            _ => $"{Strings.T("CategoryAll")} ({_cachedTotalCount})"
        };
        CategoryFilterButton.ToolTip = $"{Strings.T("CategoryFilter")}: {tipText}";
        AutomationProperties.SetName(CategoryFilterButton, $"{Strings.T("CategoryFilter")}: {tipText}");
    }

    private void CategoryFilterContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        _categoryFilterMenuDismissedAtUtc = DateTime.MinValue;
        if (sender is not ContextMenu menu) return;

        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (!menu.IsOpen) return;
            var firstItem = menu.Items.OfType<MenuItem>()
                .FirstOrDefault(item => item.IsEnabled && item.Visibility == Visibility.Visible);
            if (firstItem is not null) Keyboard.Focus(firstItem);
        }));
    }

    private void CategoryFilterContextMenu_Closed(object sender, RoutedEventArgs e)
    {
        if (Mouse.LeftButton == MouseButtonState.Pressed)
        {
            _categoryFilterMenuDismissedAtUtc = DateTime.UtcNow;
        }
    }

    private void CategoryFilterButton_Click(object sender, RoutedEventArgs e)
    {
        if (CategoryFilterContextMenu == null) return;

        if (CategoryFilterContextMenu.IsOpen || DateTime.UtcNow - _categoryFilterMenuDismissedAtUtc < CategoryMenuReopenGuard)
        {
            _categoryFilterMenuDismissedAtUtc = DateTime.MinValue;
            CategoryFilterContextMenu.IsOpen = false;
            return;
        }

        PopulateCategoryFilterMenu();
        CategoryFilterContextMenu.PlacementTarget = CategoryFilterButton;
        CategoryFilterContextMenu.Placement = PlacementMode.Bottom;
        CategoryFilterContextMenu.IsOpen = true;
    }

    private void PopulateCategoryFilterMenu()
    {
        CategoryFilterContextMenu.Items.Clear();

        var allItem = new MenuItem
        {
            Header = Strings.T("CategoryAllCount", _cachedTotalCount),
            IsCheckable = true,
            IsChecked = _currentCategoryFilter == ProcessCategoryFilter.All,
            Style = TryFindResource("ModernMenuItem") as Style
        };
        allItem.Click += (_, _) => CategoryFilterChanged?.Invoke(this, ProcessCategoryFilter.All);
        CategoryFilterContextMenu.Items.Add(allItem);

        var appsItem = new MenuItem
        {
            Header = Strings.T("CategoryAppsCount", _cachedAppsCount),
            IsCheckable = true,
            IsChecked = _currentCategoryFilter == ProcessCategoryFilter.Applications,
            Style = TryFindResource("ModernMenuItem") as Style
        };
        appsItem.Click += (_, _) => CategoryFilterChanged?.Invoke(this, ProcessCategoryFilter.Applications);
        CategoryFilterContextMenu.Items.Add(appsItem);

        var bgItem = new MenuItem
        {
            Header = Strings.T("CategoryBgCount", _cachedBgCount),
            IsCheckable = true,
            IsChecked = _currentCategoryFilter == ProcessCategoryFilter.Background,
            Style = TryFindResource("ModernMenuItem") as Style
        };
        bgItem.Click += (_, _) => CategoryFilterChanged?.Invoke(this, ProcessCategoryFilter.Background);
        CategoryFilterContextMenu.Items.Add(bgItem);
    }

    public void SetPinned(bool pinned)
    {
        // The active plate comes from the shared icon-button style, so both pin buttons
        // read the same way: tinted plate and accent glyph when pinned, dim grey when not.
        PinButton.Tag = pinned ? "Active" : null;
        PinButton.Opacity = pinned ? 1.0 : 0.65;
        PinButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("CompactPinHint"), KeyboardShortcuts.TogglePin);
        // Keep the current pin state available to assistive technology.
        var state = pinned ? Strings.T("WidgetPinned") : Strings.T("WidgetUnpinned");
        AutomationProperties.SetName(PinButton, $"{Strings.T("AlwaysOnTop")} ({state})");
    }

    public void FocusSearchBox(bool requestHistory = true)
    {
        if (requestHistory) SearchHistoryInput.FocusFromUser(SearchBox);
        else SearchHistoryInput.RestoreFocus(SearchBox);
        SearchBox.SelectAll();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateSearchVisuals();
        if (!_syncingSearch) SearchChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateSearchVisuals()
    {
        var isEmpty = string.IsNullOrEmpty(SearchBox.Text);
        ClearSearchButton.Visibility = isEmpty
            ? Visibility.Collapsed
            : Visibility.Visible;
        SearchHint.Visibility = isEmpty
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void SearchBox_LostKeyboardFocus(object sender, RoutedEventArgs e) =>
        SearchFocusLost?.Invoke(this, EventArgs.Empty);

    private void HeavyFilterToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (!_syncingHeavyFilter) HeavyFilterChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // The host owns the history popup: let it claim Escape (dismiss) and
        // Down (walk into the panel) before they fall through to the grid.
        if (e.Key == Key.Escape && SearchHistoryDismissRequested?.Invoke() == true)
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Down && SearchHistoryDownRequested?.Invoke() == true)
        {
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Down or Key.Enter)
        {
            if (e.Key == Key.Enter)
            {
                SearchSubmitted?.Invoke(this, EventArgs.Empty);
            }

            if (CompactGrid.Items.Count > 0)
            {
                e.Handled = true;
                if (CompactGrid.SelectedIndex < 0) CompactGrid.SelectedIndex = 0;
                CompactGrid.Focus();
                var item = CompactGrid.SelectedItem;
                if (item != null)
                {
                    CompactGrid.ScrollIntoView(item);
                    CompactGrid.UpdateLayout();
                    if (CompactGrid.ItemContainerGenerator.ContainerFromItem(item) is DataGridRow row)
                    {
                        row.Focus();
                    }
                }
            }

            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Clear();
            }
            else
            {
                CompactGrid.Focus();
            }
        }
    }

    private void MoreDetailsButton_Click(object sender, RoutedEventArgs e) =>
        ToggleRequested?.Invoke(sender, e);

    internal void SetPendingUpdate(string? version) => UpdatePill.SetUpdate(version);

    private void UpdatePill_UpdateRequested(object? sender, EventArgs e) =>
        UpdateRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Attaches an empty, per-header context menu as soon as a header is realized. WPF resolves
    /// which ContextMenu to open before it raises <c>ContextMenuOpening</c>, so the header must
    /// already own one. Each header needs its own instance because a ContextMenu can only have a
    /// single logical parent.
    /// </summary>
    private void ColumnHeader_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not DataGridColumnHeader header || header.Column is null) return;
        if (!CompactGrid.Columns.Contains(header.Column)) return;
        AttachMetricToolTip(header);
        HookResizeGrippers(header);
        if (header.ContextMenu is not null) return;

        header.ContextMenu = CreateHeaderMenu(header);
    }

    /// <summary>
    /// Prepares the template grippers when a resize drag starts so resizing a column matches
    /// full mode. The Process column is star-sized to fill the compact list; leaving it as a
    /// star lets WPF redistribute its weight by squeezing the fixed columns while dragging.
    /// Freezing every star column to its current pixel width as the drag starts keeps the other
    /// columns put, and the horizontal scrollbar (Auto, like full mode) takes over on overflow.
    /// The handler is attached to the gripper so it runs before the header processes the drag.
    /// </summary>
    private void HookResizeGrippers(DataGridColumnHeader header)
    {
        header.ApplyTemplate();
        foreach (var name in new[] { "PART_LeftHeaderGripper", "PART_RightHeaderGripper" })
        {
            if (header.Template?.FindName(name, header) is not Thumb gripper) continue;
            gripper.RemoveHandler(Thumb.DragStartedEvent, new DragStartedEventHandler(HeaderGripper_DragStarted));
            gripper.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler(HeaderGripper_DragStarted), handledEventsToo: true);
        }
    }

    private void HeaderGripper_DragStarted(object sender, DragStartedEventArgs e) => FreezeFlexibleColumns();

    /// <summary>Converts star columns to their current pixel width before a resize drag begins.</summary>
    internal void FreezeFlexibleColumns()
    {
        foreach (var column in CompactGrid.Columns)
        {
            if (!column.Width.IsStar) continue;
            var width = double.IsFinite(column.ActualWidth) && column.ActualWidth > 0
                ? column.ActualWidth
                : column.Width.DisplayValue;
            if (width > 0) column.Width = new DataGridLength(width);
        }
    }

    /// <summary>
    /// Gives the CPU, RAM and Disk headers their detail tooltips (processor model, memory in use
    /// and total, disk rates and activity state). The content is created per header because a
    /// tooltip has a single logical parent, and a header recycled for another column drops it.
    /// </summary>
    private void AttachMetricToolTip(DataGridColumnHeader header)
    {
        var showCpu = header.Column?.SortMemberPath == "CpuPercent";
        var showRam = header.Column?.SortMemberPath == "WorkingSetBytes";
        var showDisk = header.Column?.SortMemberPath == "DiskBytesPerSecond";
        if (!showDisk && ReferenceEquals(_diskHeader, header))
        {
            _diskHeader = null;
            AutomationProperties.SetItemStatus(header, string.Empty);
            AutomationProperties.SetHelpText(header, string.Empty);
        }
        if (header.ToolTip is ToolTip { Content: MetricToolTipContent } tooltip &&
            (tooltip.Content == _cpuTip || tooltip.Content == _ramTip || tooltip.Content == _diskTip))
        {
            if (showCpu || showRam || showDisk)
            {
                if (showDisk) ApplyDiskHeaderAccessibility(header);
                UpdateMetricToolTips();
                return;
            }
            header.ToolTip = null;
        }
        if (!showDisk && ReferenceEquals(_diskHeader, header)) _diskHeader = null;
        if (!showCpu && !showRam && !showDisk) return;

        header.ToolTip = MetricToolTipContent.Create(out var content);
        if (showCpu) _cpuTip = content;
        else if (showRam) _ramTip = content;
        else
        {
            _diskTip = content;
            ApplyDiskHeaderAccessibility(header);
        }
        ToolTipService.SetInitialShowDelay(header, MetricToolTipContent.ShowDelayMs);
        ToolTipService.SetBetweenShowDelay(header, MetricToolTipContent.ShowDelayMs);
        ToolTipService.SetShowDuration(header, 20000);
        UpdateMetricToolTips();
    }

    private void ApplyDiskHeaderAccessibility(DataGridColumnHeader header)
    {
        _diskHeader = header;
        AutomationProperties.SetName(header, DiskHeader.Label);
        AutomationProperties.SetItemStatus(header, DiskHeaderMenu.SortStateText(_activeSortColumn));
        AutomationProperties.SetHelpText(header, DiskHeaderMenu.HeaderMenuHint);
    }

    /// <summary>Keyboard menu gesture on a focused compact column header.</summary>
    private void ColumnHeader_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not DataGridColumnHeader header || header.Column is null) return;
        if (!CompactGrid.Columns.Contains(header.Column)) return;
        if (HeaderContextMenu.TryNavigate(CompactGrid, header, e))
        {
            e.Handled = true;
            return;
        }
        if (!HeaderContextMenu.IsMenuGesture(e)) return;
        e.Handled = true;
        OpenHeaderMenuFromKeyboard(header);
    }

    /// <summary>Opens the header menu as a keyboard user, focusing its first checkable entry.</summary>
    internal void OpenHeaderMenuFromKeyboard(DataGridColumnHeader header)
    {
        if (header.Column is null || !CompactGrid.Columns.Contains(header.Column)) return;
        var menu = header.ContextMenu ??= CreateHeaderMenu(header);
        PopulateHeaderMenu(menu, header.Column);
        HeaderContextMenu.Open(menu, header, focusFirstItem: true);
    }

    private ContextMenu CreateHeaderMenu(DataGridColumnHeader header) => new()
    {
        PlacementTarget = header,
        Style = TryFindResource("ModernContextMenu") as Style
    };

    /// <summary>
    /// Rebuilds the column visibility menu of the compact grid header that was clicked.
    /// </summary>
    private void ColumnHeader_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not DataGridColumnHeader header || header.Column is null) return;
        if (!CompactGrid.Columns.Contains(header.Column)) return;

        var menu = header.ContextMenu ??= CreateHeaderMenu(header);

        PopulateHeaderMenu(menu, header.Column);
    }

    /// <summary>
    /// Fills a compact header menu: column visibility, plus the Disk sort modes and the
    /// Performance -> Disks shortcut when the clicked column is Disk.
    /// </summary>
    internal void PopulateHeaderMenu(ContextMenu menu, DataGridColumn column)
    {
        PopulateColumnVisibilityMenu(menu);
        if (!string.Equals(column.SortMemberPath, DiskHeaderMenu.CombinedSortColumn, StringComparison.Ordinal))
            return;

        DiskHeaderMenu.Populate(
            menu,
            ActiveSortColumn,
            key => SortColumnRequested?.Invoke(this, key),
            () => DiskPerformanceRequested?.Invoke(this, EventArgs.Empty),
            TryFindResource("ModernMenuItem") as Style,
            TryFindResource("ModernMenuSeparator") as Style);
    }

    /// <summary>
    /// Opens the column visibility menu when the pointer landed on the empty strip of the header
    /// row, where no column header exists to raise a menu by itself. Returns true when it handled
    /// the hit. The strip is not covered by the headers presenter, so the pointer is compared
    /// against the presenter bounds instead of relying on the hit element.
    /// </summary>
    public bool TryOpenColumnMenuForStrip(DependencyObject? source, Point positionInGrid)
    {
        if (source is null) return false;
        if (FindVisualParent<DataGridRow>(source) != null) return false;
        if (FindVisualParent<DataGridColumnHeader>(source) != null) return false;

        var presenter = FindVisualChild<DataGridColumnHeadersPresenter>(CompactGrid);
        if (presenter is null || !presenter.IsVisible) return false;

        var origin = presenter.TransformToAncestor(CompactGrid).Transform(new Point(0, 0));
        var headerHeight = Math.Max(CompactGrid.ColumnHeaderHeight, presenter.RenderSize.Height);
        var bounds = new Rect(0, origin.Y, Math.Max(1, CompactGrid.ActualWidth), headerHeight);

        // The presenter spans the whole grid width; the columns only cover its left part. The blank
        // area to the right of the last column is the dead strip. Any pointer inside the header row
        // band that is not on a header counts as the strip. When every column is hidden the whole
        // header band belongs to this fallback, so the menu remains reachable.
        if (positionInGrid.Y < bounds.Top - 2 || positionInGrid.Y > bounds.Bottom + 2) return false;
        if (GetLastVisibleHeaderRight() > 0 && positionInGrid.X <= GetLastVisibleHeaderRight()) return false;

        var menu = new ContextMenu
        {
            PlacementTarget = CompactGrid,
            Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint,
            Style = TryFindResource("ModernContextMenu") as Style
        };

        PopulateColumnVisibilityMenu(menu);
        menu.IsOpen = true;
        return true;
    }

    private double GetLastVisibleHeaderRight() =>
        HeaderContextMenu.LastVisibleHeaderRight(CompactGrid, CompactGrid);

    /// <summary>
    /// Fills a context menu with one checkable item per compact grid column. Unlike the full grid,
    /// compact mode lets every column be hidden; More > Columns and the empty header strip provide
    /// the way back when the last one is turned off.
    /// </summary>
    internal void PopulateColumnVisibilityMenu(ContextMenu menu)
    {
        ColumnVisibilityMenu.Populate(
            menu.Items,
            CompactGrid,
            ToggleColumnVisibility,
            TryFindResource("ModernMenuItem") as Style,
            allowHideAll: true,
            keepOpenOnClick: false);
    }

    /// <summary>Adds the compact column list to the shared More menu submenu.</summary>
    internal void PopulateMoreColumnItems(System.Windows.Controls.ItemCollection items)
    {
        ColumnVisibilityMenu.Populate(
            items,
            CompactGrid,
            ToggleColumnVisibility,
            TryFindResource("ModernMenuItem") as Style,
            allowHideAll: true,
            keepOpenOnClick: true);
    }

    internal void ToggleColumnVisibility(DataGridColumn column)
    {
        column.Visibility = column.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
        ColumnVisibilityChanged?.Invoke(this, EventArgs.Empty);
    }

    private void EndTaskButton_Click(object sender, RoutedEventArgs e) =>
        EndTaskRequested?.Invoke(sender, e);

    private void NewTaskButton_Click(object sender, RoutedEventArgs e) => NewTaskRequested?.Invoke(sender, e);

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke(sender, e);

    private void GroupToggleButton_Changed(object sender, RoutedEventArgs e)
    {
        if (!_syncingGroupToggle) GroupByAppChanged?.Invoke(this, GroupToggleButton.IsChecked == true);
    }

    private void SystemFilterToggleButton_Changed(object sender, RoutedEventArgs e)
    {
        if (!_syncingSystemFilter) HideSystemProcessesChanged?.Invoke(this, SystemFilterToggleButton.IsChecked == true);
    }

    private void WidgetToggleButton_Click(object sender, RoutedEventArgs e) => WidgetToggleRequested?.Invoke(sender, e);

    private void ClearSelectionButton_Click(object sender, RoutedEventArgs e) =>
        ClearSelectionRequested?.Invoke(sender, e);

    private void RestartButton_Click(object sender, RoutedEventArgs e) =>
        RestartRequested?.Invoke(sender, e);

    private void PauseDetectionButton_Click(object sender, RoutedEventArgs e) =>
        PauseDetectionRequested?.Invoke(sender, e);

    private void PinButton_Click(object sender, RoutedEventArgs e) =>
        PinRequested?.Invoke(sender, e);

    private void SettingsButton_Click(object sender, RoutedEventArgs e) =>
        SettingsRequested?.Invoke(sender, e);

    private void MoreButton_Click(object sender, RoutedEventArgs e) =>
        MoreRequested?.Invoke(sender, e);

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) =>
        MinimizeRequested?.Invoke(sender, e);

    private void CloseButton_Click(object sender, RoutedEventArgs e) =>
        CloseRequested?.Invoke(sender, e);

    private void InteractiveControl_MouseEnter(object sender, MouseEventArgs e) =>
        AnimateInteraction(sender, 1.05);

    private void InteractiveControl_MouseLeave(object sender, MouseEventArgs e) =>
        AnimateInteraction(sender, 1.0);

    private static void AnimateInteraction(object sender, double scale)
    {
        if (sender is not UIElement element) return;

        element.RenderTransformOrigin = new Point(0.5, 0.5);
        if (element.RenderTransform is not ScaleTransform transform)
        {
            transform = new ScaleTransform(1, 1);
            element.RenderTransform = transform;
        }

        if (!SystemParameters.ClientAreaAnimation)
        {
            transform.ScaleX = scale;
            transform.ScaleY = scale;
            return;
        }

        var duration = new Duration(TimeSpan.FromMilliseconds(130));
        var easing = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(scale, duration)
        {
            EasingFunction = easing
        });
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(scale, duration)
        {
            EasingFunction = easing
        });
    }

    private void CompactRoot_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        // Only the empty frame around the content reaches the root border; clicks on children
        // keep their own handlers. Without this the 6px padding strip along the top edge (the
        // natural grab area of a window) was dead: the host yields the whole compact surface to
        // this control and the 30px title bar does not cover the padding.
        if (!ReferenceEquals(e.OriginalSource, sender)) return;

        _brandingPressed = false;
        if (e.ClickCount == 2)
        {
            e.Handled = true;
            MaximizeRequested?.Invoke(this, e);
            return;
        }

        e.Handled = true;
        DragRequested?.Invoke(this, e);
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        var source = e.OriginalSource as DependencyObject;
        if (IsDescendantOf(source, BrandingPanel))
        {
            // Defer the decision to the matching mouse-up: a plain click opens About, while a
            // drag moves the window. Opening About here would make the branding undraggable.
            e.Handled = true;
            BeginBrandingPress(e.GetPosition(this));
            return;
        }

        _brandingPressed = false;
        if (!IsTitleBarDragSource(source)) return;

        // Match the full title bar: double click maximizes/restores this mode.
        if (e.ClickCount == 2)
        {
            e.Handled = true;
            MaximizeRequested?.Invoke(this, e);
            return;
        }

        e.Handled = true;
        DragRequested?.Invoke(this, e);
    }

    internal bool IsBrandingPressPending => _brandingPressed;

    internal void BeginBrandingPress(Point pointerInView)
    {
        _brandingPressed = true;
        _brandingPressPoint = pointerInView;
        // Capture the pointer: the compact title bar is only 30px tall, so a quick drag leaves
        // it before the first move event. Without capture that move never reached this handler
        // and the gesture died, which is why dragging by the logo took several attempts.
        CompactTitleBar.CaptureMouse();
    }

    /// <summary>
    /// Advances a pending branding press. Returns true when the pointer moved past the click
    /// threshold and the gesture became a window drag; the caller then raises DragRequested.
    /// </summary>
    internal bool TryStartBrandingDrag(Point pointerInView)
    {
        if (!_brandingPressed) return false;

        var delta = pointerInView - _brandingPressPoint;
        if (Math.Abs(delta.X) < BrandingClickThreshold && Math.Abs(delta.Y) < BrandingClickThreshold)
        {
            return false;
        }

        _brandingPressed = false;
        if (CompactTitleBar.IsMouseCaptured) CompactTitleBar.ReleaseMouseCapture();

        // Catch up with the movement made before the native loop starts, so the window stays
        // under the pointer instead of lagging behind by the threshold distance.
        if (Window.GetWindow(this) is { WindowState: WindowState.Normal } window &&
            !WorkAreaMaximize.IsFilled(window))
        {
            window.Left += delta.X;
            window.Top += delta.Y;
        }

        return true;
    }

    /// <summary>Finishes a pending branding press. Returns true when it was a click (About).</summary>
    internal bool CompleteBrandingPress(Point pointerInView)
    {
        if (!_brandingPressed) return false;

        _brandingPressed = false;
        if (CompactTitleBar.IsMouseCaptured) CompactTitleBar.ReleaseMouseCapture();

        // A press that released without moving is a click; anything else was a drag attempt.
        var delta = pointerInView - _brandingPressPoint;
        return Math.Abs(delta.X) < BrandingClickThreshold && Math.Abs(delta.Y) < BrandingClickThreshold;
    }

    private void TitleBar_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || !_brandingPressed) return;
        e.Handled = true;
        if (CompleteBrandingPress(e.GetPosition(this)))
        {
            AboutRequested?.Invoke(this, e);
        }
    }

    // Keyboard parity with the mouse click: Enter/Space on the focused branding
    // panel opens About exactly like a press that released without moving.
    private void BrandingPanel_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space)) return;
        AboutRequested?.Invoke(this, e);
        e.Handled = true;
    }

    private void TitleBar_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_brandingPressed || e.LeftButton != MouseButtonState.Pressed) return;
        if (!TryStartBrandingDrag(e.GetPosition(this))) return;

        // Past the threshold the gesture is a drag: hand it to the host so the move feels native.
        e.Handled = true;
        DragRequested?.Invoke(this, e);
    }

    private void TitleBar_LostMouseCapture(object sender, MouseEventArgs e)
    {
        // An interrupted gesture (window deactivated, capture stolen) must not leave a stale
        // press that a later mouse-up could read as a click on the branding.
        if (!CompactTitleBar.IsMouseCaptured) _brandingPressed = false;
    }

    private bool IsTitleBarDragSource(DependencyObject? source) =>
        IsDescendantOf(source, CompactTitleBar) &&
        FindVisualParent<ButtonBase>(source) == null &&
        FindVisualParent<TextBox>(source) == null &&
        FindVisualParent<Border>(source)?.Name is not (nameof(PinButtonHost) or nameof(ModeButtonHost));

    private static bool IsDescendantOf(DependencyObject? source, DependencyObject ancestor)
    {
        while (source != null)
        {
            if (ReferenceEquals(source, ancestor)) return true;
            source = VisualTreeWalk.GetParent(source);
        }

        return false;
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

}
