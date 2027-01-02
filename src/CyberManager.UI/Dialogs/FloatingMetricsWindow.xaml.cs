using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;

namespace CyberManager.UI.Dialogs;

/// <summary>Actions the widget context menu asks the host window to perform.</summary>
public enum WidgetMenuAction
{
    ShowMainWindow,
    SystemInformation,
    DiskPerformance,
    Settings,
    About,
    Exit,
    CpuPerformance,
    MemoryPerformance,
    GpuPerformance
}

/// <summary>
/// Small always-on-top companion window that mirrors the CPU, memory and disk readings of the main
/// window so the metrics stay visible while the main window is hidden in the tray.
/// It is a passive view: the main window owns the sampling and pushes values in through
/// <see cref="UpdateMetrics"/>, which keeps the shared history ring buffer advancing once.
/// </summary>
public partial class FloatingMetricsWindow : Window
{
    private readonly AppSettings _settings;
    private const int WM_DISPLAYCHANGE = 0x007E;

    /// <summary>Gap kept from the work area edge when the widget is placed for the first time.</summary>
    private const double DefaultEdgeMargin = 24;

    /// <summary>Width of the sparkline layout. The XAML declares the same value.</summary>
    private const double ExpandedWidth = 330;

    /// <summary>Width of the ring layout: the rings and the header buttons, nothing else.</summary>
    private const double CompactWidth = 244;
    private const double CompactChromeWidth = 48;
    private const double RingWidth = 98;
    private const double MinimalWidth = 144;
    private const double BarWidth = 36;

    private static readonly Color CpuFallback = Color.FromRgb(0x10, 0xB9, 0x81);
    private static readonly Color RamFallback = Color.FromRgb(0x24, 0xA6, 0xB5);
    private static readonly Color GpuFallback = Color.FromRgb(0xF4, 0x72, 0xB6);

    private const int GpuHistoryCapacity = 60;

    private readonly MetricToolTipContent _cpuTip;
    private readonly MetricToolTipContent _ramTip;
    private readonly MetricToolTipContent _gpuTip;
    // The compact layout shows its own cards: a ToolTip can belong to one element at a time,
    // so sharing the expanded rows' tips between layouts would steal them back and forth.
    private readonly MetricToolTipContent _cpuRingTip;
    private readonly MetricToolTipContent _ramRingTip;
    private readonly MetricToolTipContent _gpuRingTip;
    private readonly List<float> _gpuHistory = new();
    private readonly object _gpuResetSample = new();
    private GpuTelemetrySnapshot? _gpuSnapshot;
    private GpuTelemetrySnapshot? _gpuHistorySnapshot;
    private bool _gpuPaused;
    private bool _gpuAvailable;
    private double _gpuPercent;
    private string _gpuStatusKey = "GpuWarmingUp";
    private bool _positionApplied;
    private bool _hasMetricSample;
    private WidgetLayout _layoutMode;
    private bool _compactMode => _layoutMode == WidgetLayout.Compact;
    private int VisibleRingCount =>
        (_settings.WidgetShowCpu ? 1 : 0) + (_settings.WidgetShowRam ? 1 : 0) + (_settings.WidgetShowGpu ? 1 : 0);
    private int VisibleBarCount =>
        (_settings.WidgetShowCpu ? 1 : 0) + (_settings.WidgetShowRam ? 1 : 0) + (_settings.WidgetShowGpu ? 1 : 0) + (_settings.WidgetShowDisk ? 1 : 0);
    private double LayoutWidth => _layoutMode == WidgetLayout.Minimal
        ? Math.Max(MinimalWidth, BarWidth + VisibleBarCount * BarWidth)
        : _compactMode ? Math.Max(CompactWidth, CompactChromeWidth + VisibleRingCount * RingWidth) : ExpandedWidth;
    private bool _draggingBrand;
    private bool _brandMoved;
    private bool _dismissedByMorePress;
    private DiskTelemetrySnapshot _diskSnapshot = new();
    private bool _layoutTransitionActive;
    private int _layoutTransitionVersion;

    /// <summary>Display the widget currently sits on, used to look up and store its layout.</summary>
    private string? _monitorName;

    /// <summary>Resolution of that display, the fallback key for per-size layouts.</summary>
    private string? _monitorSize;
    private double _cpuPercent;
    private double _cpuUserPercent;
    private double _cpuKernelPercent;
    private double _ramPercent;
    private double _usedRamGb;
    private double _availableRamGb;
    private double _totalRamGb;
    private string _cpuModelName = string.Empty;
    private int _historySampleCount;

    /// <summary>Keeps the pinned widget in the topmost band for the whole session.</summary>
    private readonly TopmostGuard _topmostGuard;

    /// <summary>Raised when the user asks to close the widget.</summary>
    public event Action? CloseRequested;

    /// <summary>Raised when the user toggles always-on-top, from the pin or the context menu.</summary>
    public event Action<bool>? AlwaysOnTopChanged;

    /// <summary>
    /// Raised when the user switches the layout, with the monitor the choice was made on
    /// and its resolution. The host persists both keys.
    /// </summary>
    public event Action<WidgetLayout, string?, string?>? LayoutModeChanged;

    /// <summary>Raised when the user shows or hides one widget meter from the context menu.</summary>
    public event Action<WidgetMetric, bool>? MetricVisibilityChanged;

    /// <summary>Raised when the widget is moved, with its new screen position.</summary>
    public event Action<double, double>? PositionChanged;

    /// <summary>Raised when the user picks an entry from the widget context menu.</summary>
    public event Action<WidgetMenuAction>? MenuActionRequested;

    public FloatingMetricsWindow() : this(App.Settings) { }

    internal FloatingMetricsWindow(AppSettings settings, ResourceDictionary? resources = null)
    {
        _settings = settings;
        if (resources != null) Resources.MergedDictionaries.Add(resources);
        InitializeComponent();
        var metricStyle = (Style)FindResource("WidgetMetricButton");
        DiskGraph.ApplyInteractionStyle(metricStyle);
        DiskActivityLed.ApplyInteractionStyle(metricStyle);
        foreach (var button in new[] { CpuMetricButton, RamMetricButton, GpuMetricButton, CpuRingButton, RamRingButton, GpuRingButton,
            CpuBarButton, RamBarButton, GpuBarButton, DiskBarButton, DiskGraph.InteractionButton, DiskActivityLed.InteractionButton })
            button.EnableWindowDrag(StopWidgetAnimationBeforeDrag, SyncLayoutToCurrentMonitor);
        _topmostGuard = new TopmostGuard(this);
        Mouse.AddPreviewMouseDownOutsideCapturedElementHandler(WidgetMenu, (_, e) =>
        {
            var point = e.GetPosition(MoreButton);
            if (e.ChangedButton == MouseButton.Left && point.X >= 0 && point.X <= MoreButton.ActualWidth && point.Y >= 0 && point.Y <= MoreButton.ActualHeight)
                _dismissedByMorePress = true;
        });
        CpuRow.ToolTip = MetricToolTipContent.Create(out _cpuTip);
        RamRow.ToolTip = MetricToolTipContent.Create(out _ramTip);
        GpuRow.ToolTip = MetricToolTipContent.Create(out _gpuTip);
        CpuRingColumn.ToolTip = MetricToolTipContent.Create(out _cpuRingTip);
        RamRingColumn.ToolTip = MetricToolTipContent.Create(out _ramRingTip);
        GpuRingColumn.ToolTip = MetricToolTipContent.Create(out _gpuRingTip);
        CyberManagerWindowChrome.Apply(this, 12);
        _layoutMode = _settings.ResolveWidgetLayout(null);
        ApplyCompactLayout();
        ApplyLocalization();
        ApplyAlwaysOnTop(_settings.WidgetAlwaysOnTop);
        Brand.Click += (_, _) => MenuActionRequested?.Invoke(WidgetMenuAction.About);
        Loaded += (_, _) => ApplyInitialPosition();
        IsVisibleChanged += Window_IsVisibleChanged;
        Closed += (_, _) => StopLayoutTransition();
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.D4 || e.Key == Key.NumPad4))
            {
                e.Handled = true;
                MenuActionRequested?.Invoke(WidgetMenuAction.DiskPerformance);
            }
        };
    }

    /// <summary>True while the widget shows the rings instead of the sparklines.</summary>
    public bool IsCompactMode => _compactMode;

    /// <summary>
    /// Compatibility entry point for callers that only distinguish the two original layouts.
    /// </summary>
    public void SetCompactMode(bool compact) => SetLayoutMode(compact ? WidgetLayout.Compact : WidgetLayout.Expanded);

    public WidgetLayout LayoutMode => _layoutMode;
    public void SetLayoutMode(WidgetLayout layout)
    {
        if (!Enum.IsDefined(layout)) layout = WidgetLayout.Expanded;
        if (_layoutMode == layout && WidgetLargeItem.IsChecked == (layout == WidgetLayout.Expanded) && WidgetSmallItem.IsChecked == (layout == WidgetLayout.Minimal)) return;

        var animate = IsVisible && _positionApplied && SystemParameters.ClientAreaAnimation;
        var previousWidth = ActualWidth;
        var previousHeight = ActualHeight;
        var previousLeft = Left;
        var previousTop = Top;
        StopLayoutTransition(preserveCurrentBounds: animate);
        _layoutMode = layout;
        ApplyCompactLayout(resizeWindow: !animate);

        if (animate)
        {
            AnimateLayoutChange(previousWidth, previousHeight, previousLeft, previousTop);
        }
        else
        {
            UpdateLayout();
            if (_positionApplied) MoveOnScreen(Left, Top);
        }
    }

    /// <summary>
    /// Resizes the opaque card and reveals the new readings on the same easing curve. Measure
    /// the destination first so translated text and DPI determine the height, not a constant.
    /// </summary>
    private void AnimateLayoutChange(double width, double height, double left, double top)
    {
        var targetWidth = LayoutWidth;
        // Measure the card without resizing the HWND. Applying the destination to the window
        // before starting the animation makes its children jump there and then back again.
        WidgetCard.Measure(new Size(targetWidth, double.PositiveInfinity));
        var dpi = VisualTreeHelper.GetDpi(this);
        var targetHeight = Math.Ceiling(WidgetCard.DesiredSize.Height * dpi.DpiScaleY) / dpi.DpiScaleY;
        var area = MonitorPlacement.GetNearestWorkArea(this);
        var targetLeft = Math.Clamp(left, area.Left, Math.Max(area.Left, area.Right - targetWidth));
        var targetTop = Math.Clamp(top, area.Top, Math.Max(area.Top, area.Bottom - targetHeight));
        _layoutTransitionActive = true;
        var version = ++_layoutTransitionVersion;

        DoubleAnimation Motion(double from, double to) => new(from, to, LayoutChangeFlash.Duration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.HoldEnd
        };

        var heightAnimation = Motion(height, targetHeight);
        heightAnimation.Completed += (_, _) =>
        {
            if (version != _layoutTransitionVersion) return;
            StopLayoutTransition();
            UpdateLayout();
            MoveOnScreen(Left, Top);
        };
        BeginAnimation(WidthProperty, Motion(width, targetWidth));
        BeginAnimation(LeftProperty, Motion(left, targetLeft));
        BeginAnimation(TopProperty, Motion(top, targetTop));
        BeginAnimation(HeightProperty, heightAnimation);
        // Install clocks first, then their base values: changing the base width first would
        // synchronously resize the native window before the first animation frame.
        Width = targetWidth;
        Height = targetHeight;
        Left = targetLeft;
        Top = targetTop;
        LayoutChangeFlash.Play(
            _layoutMode == WidgetLayout.Minimal ? MinimalPanel : _compactMode ? CompactPanel : ExpandedPanel,
            animationsEnabled: true);
    }

    private void StopLayoutTransition(bool preserveCurrentBounds = false)
    {
        ++_layoutTransitionVersion;
        if (preserveCurrentBounds)
        {
            var width = ActualWidth;
            var height = ActualHeight;
            var left = Left;
            var top = Top;
            _layoutTransitionActive = true;
            SizeToContent = SizeToContent.Manual;
            Width = width;
            Height = height;
            Left = left;
            Top = top;
        }
        BeginAnimation(WidthProperty, null);
        BeginAnimation(HeightProperty, null);
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);
        LayoutChangeFlash.Play(ExpandedPanel, animationsEnabled: false);
        LayoutChangeFlash.Play(CompactPanel, animationsEnabled: false);
        LayoutChangeFlash.Play(MinimalPanel, animationsEnabled: false);
        if (!preserveCurrentBounds)
        {
            // Keep resize callbacks suspended until every clock has released its property.
            SizeToContent = SizeToContent.Height;
            _layoutTransitionActive = false;
        }
    }

    private void ApplyCompactLayout(bool resizeWindow = true)
    {
        ExpandedPanel.Visibility = _layoutMode == WidgetLayout.Expanded ? Visibility.Visible : Visibility.Collapsed;
        CompactPanel.Visibility = _compactMode ? Visibility.Visible : Visibility.Collapsed;
        MinimalPanel.Visibility = _layoutMode == WidgetLayout.Minimal ? Visibility.Visible : Visibility.Collapsed;
        BrandName.Visibility = _layoutMode == WidgetLayout.Expanded ? Visibility.Visible : Visibility.Collapsed;
        WidgetLargeItem.IsChecked = _layoutMode == WidgetLayout.Expanded;
        WidgetMediumItem.IsChecked = _compactMode;
        WidgetSmallItem.IsChecked = _layoutMode == WidgetLayout.Minimal;
        ApplyMetricVisibilityCore();

        // The rings need far less room than a sparkline row, so the whole widget narrows with
        // the layout instead of leaving empty card on both sides.
        if (resizeWindow) ResizeWidth(LayoutWidth);

        if (_hasMetricSample)
        {
            UpdateRingValues();
            UpdateBarValues();
            UpdateMetricToolTips();
        }
        UpdateGpuPresentation();
    }

    /// <summary>
    /// Applies the visible-meter settings to every layout, keeps the menu checks in sync and
    /// enforces the minimum of one visible meter. A corrupt profile is repaired in place.
    /// </summary>
    private void ApplyMetricVisibilityCore()
    {
        _settings.EnsureVisibleWidgetMetric();
        var cpu = _settings.WidgetShowCpu;
        var ram = _settings.WidgetShowRam;
        var gpu = _settings.WidgetShowGpu;
        var disk = _settings.WidgetShowDisk;

        CpuMetricButton.Visibility = Visible(cpu);
        RamMetricButton.Visibility = Visible(ram);
        GpuMetricButton.Visibility = Visible(gpu);
        DiskGraph.Visibility = Visible(disk);
        RamTopSeparator.Visibility = Visible(ram && cpu);
        GpuTopSeparator.Visibility = Visible(gpu && (cpu || ram));
        DiskTopSeparator.Visibility = Visible(disk && (cpu || ram || gpu));
        CpuRingButton.Visibility = Visible(cpu);
        RamRingButton.Visibility = Visible(ram);
        GpuRingButton.Visibility = Visible(gpu);
        CpuBarButton.Visibility = Visible(cpu);
        RamBarButton.Visibility = Visible(ram);
        GpuBarButton.Visibility = Visible(gpu);
        DiskBarButton.Visibility = Visible(disk);
        DiskActivityLed.Visibility = _compactMode && disk ? Visibility.Visible : Visibility.Collapsed;

        WidgetCpuMeterItem.IsChecked = cpu;
        WidgetRamMeterItem.IsChecked = ram;
        WidgetGpuMeterItem.IsChecked = gpu;
        WidgetDiskMeterItem.IsChecked = disk;
        UpdateMeterMenuAvailability();
    }

    /// <summary>Recomputes the width and clamps the widget after meter visibility changes.</summary>
    public void RefreshMetricVisibility()
    {
        ApplyMetricVisibilityCore();
        ResizeWidth(LayoutWidth);
        UpdateLayout();
        if (_positionApplied) MoveOnScreen(Left, Top);
        if (_hasMetricSample)
        {
            UpdateRingValues();
            UpdateBarValues();
            UpdateMetricToolTips();
        }
        UpdateGpuPresentation();
    }

    private void UpdateMeterMenuAvailability()
    {
        var onlyOne = _settings.VisibleWidgetMetricCount <= 1;
        void Apply(MenuItem item, bool visible)
        {
            item.IsEnabled = !(visible && onlyOne);
            var hint = visible && onlyOne ? Strings.T("WidgetKeepOneMetric") : string.Empty;
            item.ToolTip = string.IsNullOrEmpty(hint) ? null : hint;
            AutomationProperties.SetHelpText(item, hint);
        }

        Apply(WidgetCpuMeterItem, _settings.WidgetShowCpu);
        Apply(WidgetRamMeterItem, _settings.WidgetShowRam);
        Apply(WidgetGpuMeterItem, _settings.WidgetShowGpu);
        Apply(WidgetDiskMeterItem, _settings.WidgetShowDisk);
    }

    private static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Changes the window width while <see cref="Window.SizeToContent"/> is <c>Height</c>.
    /// With a WindowChrome attached, WPF keeps the HWND at its measured width in that mode and
    /// ignores a later <see cref="Window.Width"/>; switching to manual sizing for the update
    /// applies the new width, and restoring the height-only mode keeps the card hugging its
    /// content vertically as before.
    /// </summary>
    private void ResizeWidth(double width)
    {
        if (Math.Abs(Width - width) < 0.5) return;

        SizeToContent = SizeToContent.Manual;
        Width = width;
        UpdateLayout();
        SizeToContent = SizeToContent.Height;
    }

    /// <summary>
    /// Pushes the current percentages into the rings and their centred labels. Called from the
    /// sample path only while the compact layout is on screen; switching back to compact
    /// refreshes the rings from the last sample so they are never stale.
    /// </summary>
    private void UpdateRingValues()
    {
        CpuRing.Percent = _cpuPercent;
        CpuRingValueText.Text = $"{_cpuPercent:F1}%";
        RamRing.Percent = _ramPercent;
        RamRingValueText.Text = $"{_ramPercent:F1}%";
        UpdateMetricValueColors();
    }

    public void ApplyLocalization()
    {
        Title = Strings.T("FloatingWidget");
        DiskActivityLed.RefreshLocalization();
        DiskGraph.RefreshLocalization();
        CpuBarLabel.Text = Strings.T("Cpu"); RamBarLabel.Text = Strings.T("Ram"); GpuBarLabel.Text = Strings.T("Gpu"); DiskBarLabel.Text = Strings.T("DiskLedLabel");
        Brand.ToolTip = Strings.T("WidgetBrandHint");
        AutomationProperties.SetName(Brand, Strings.T("AboutCyberManager"));
        foreach (var button in new[] { CpuMetricButton, CpuRingButton, CpuBarButton })
            AutomationProperties.SetName(button, Strings.T("OpenCpuPerformance"));
        foreach (var button in new[] { RamMetricButton, RamRingButton, RamBarButton })
            AutomationProperties.SetName(button, Strings.T("OpenMemoryPerformance"));
        foreach (var button in new[] { GpuMetricButton, GpuRingButton, GpuBarButton })
            AutomationProperties.SetName(button, Strings.T("OpenGpuPerformance"));
        AutomationProperties.SetName(DiskBarButton, Strings.T("OpenDiskPerformance"));
        CpuLabel.Text = Strings.T("Cpu");
        RamLabel.Text = Strings.T("Ram");
        GpuLabel.Text = Strings.T("Gpu");
        CpuRingLabel.Text = Strings.T("Cpu");
        RamRingLabel.Text = Strings.T("Ram");
        GpuRingLabel.Text = Strings.T("Gpu");
        CloseButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("CloseWidget"), KeyboardShortcuts.Close);
        AutomationProperties.SetName(CloseButton, Strings.T("CloseWidget"));
        MoreButton.ToolTip = Strings.T("MoreOptions");
        AutomationProperties.SetName(MoreButton, Strings.T("MoreOptions"));
        UpdatePinAutomationName();
        UpdatePinToolTip();

        WidgetPinItem.Header = Strings.T("AlwaysOnTop");
        WidgetCompactItem.Header = Strings.T("WidgetSize");
        WidgetLargeItem.Header = Strings.T("WidgetLarge");
        WidgetMediumItem.Header = Strings.T("WidgetMedium");
        WidgetSmallItem.Header = Strings.T("WidgetSmall");
        WidgetCpuMeterItem.Header = Strings.T("Cpu");
        WidgetRamMeterItem.Header = Strings.T("Ram");
        WidgetGpuMeterItem.Header = Strings.T("Gpu");
        WidgetDiskMeterItem.Header = Strings.T("DiskLedLabel");
        UpdateMeterMenuAvailability();
        WidgetShowItem.Header = Strings.T("ShowMainWindow");
        WidgetShowItem.InputGestureText = _settings.GlobalHotkey;
        WidgetSysInfoItem.Header = $"{Strings.T("SystemInformation")}...";
        WidgetSettingsItem.Header = $"{Strings.T("Settings")}...";
        WidgetAboutItem.Header = Strings.T("AboutCyberManager");
        WidgetExitItem.Header = Strings.T("Exit");

        // The menu belongs to the window so a right click anywhere on the widget still opens
        // it. The More button opens that same instance manually; assigning it to the button as
        // well would reparent it and break the window's right-click route.

        if (_hasMetricSample)
        {
            UpdateMetricValueColors();
            UpdateMetricToolTips();
        }
        UpdateGpuPresentation();
    }

    /// <summary>
    /// Pushes a GPU sample into the widget. The displayed value is the busiest hardware adapter,
    /// software adapters are excluded, and the history resets whenever sampling stops or the
    /// counters are unavailable so the sparkline never draws stale data.
    /// </summary>
    public void UpdateGpuMetrics(GpuTelemetrySnapshot? snapshot, bool paused = false)
    {
        _gpuSnapshot = snapshot;
        _gpuPaused = paused;
        var fresh = snapshot is not null && Stopwatch.GetElapsedTime(snapshot.Timestamp) <= TimeSpan.FromSeconds(3);
        var admissible = snapshot is not null && fresh && !paused && snapshot.Status == GpuMetricsStatus.Ready
            ? HardwareGpuAdapters(snapshot).Where(adapter => adapter.Usage is not null).ToArray()
            : [];
        _gpuAvailable = admissible.Length > 0;
        _gpuPercent = _gpuAvailable ? admissible.Max(adapter => Math.Clamp(adapter.Usage!.Percent, 0, 100)) : 0;
        _gpuStatusKey = paused ? "GpuPaused"
            : snapshot is null ? "GpuWarmingUp"
            : !fresh ? "GpuUnavailable"
            : snapshot.Status == GpuMetricsStatus.WarmingUp ? "GpuWarmingUp"
            : _gpuAvailable ? "" : "GpuUnavailable";

        UpdateGpuHistory(snapshot);
        UpdateGpuPresentation();
    }

    private static GpuAdapterMeasurement[] HardwareGpuAdapters(GpuTelemetrySnapshot snapshot) =>
        snapshot.Adapters.Where(adapter => adapter.Hardware?.IsSoftware != true).ToArray();

    private void UpdateGpuHistory(GpuTelemetrySnapshot? snapshot)
    {
        if (_gpuAvailable && snapshot is not null)
        {
            if (ReferenceEquals(snapshot, _gpuHistorySnapshot)) return;
            _gpuHistorySnapshot = snapshot;
            _gpuHistory.Add((float)_gpuPercent);
            if (_gpuHistory.Count > GpuHistoryCapacity)
                _gpuHistory.RemoveRange(0, _gpuHistory.Count - GpuHistoryCapacity);
            GpuSparkline.UpdateHistory(_gpuHistory.ToArray(), null, snapshot, GpuMetricsCollector.SampleInterval);
            return;
        }

        if (_gpuHistory.Count == 0 && _gpuHistorySnapshot is null) return;
        _gpuHistory.Clear();
        _gpuHistorySnapshot = null;
        GpuSparkline.UpdateHistory(Array.Empty<float>(), null, _gpuResetSample, GpuMetricsCollector.SampleInterval);
    }

    private void UpdateGpuPresentation()
    {
        var gpuBrush = UsageHeat.Solid(_gpuPercent, UsageHeat.FromResource("GpuColor", GpuFallback));
        var value = _gpuAvailable ? $"{_gpuPercent:F1}%" : "—";
        GpuValueText.Text = value;
        GpuValueText.Foreground = gpuBrush;
        GpuRing.Percent = _gpuAvailable ? _gpuPercent : 0;
        GpuRingValueText.Text = value;
        GpuRingValueText.Foreground = gpuBrush;
        GpuBarFill.Height = _gpuAvailable ? Math.Clamp(_gpuPercent, 0, 100) * 0.64 : 0;
        GpuBarValue.Text = _gpuAvailable ? $"{_gpuPercent:F0}%" : "—";
        GpuBar.ToolTip = _gpuAvailable
            ? Strings.T("Gpu") + $": {_gpuPercent:F1}%"
            : Strings.T(_gpuStatusKey);

        var detail = BuildGpuDetail();
        _gpuTip.SetContent(Strings.T("Gpu"), value, gpuBrush, detail,
            _gpuAvailable ? Strings.T("HistorySamples", _gpuHistory.Count) : null);
        _gpuRingTip.SetContent(Strings.T("Gpu"), value, gpuBrush, detail);
    }

    private string BuildGpuDetail()
    {
        if (_gpuPaused) return Strings.T("GpuPaused");
        if (_gpuSnapshot is null) return Strings.T("GpuWarmingUp");
        if (Stopwatch.GetElapsedTime(_gpuSnapshot.Timestamp) > TimeSpan.FromSeconds(3)) return Strings.T("GpuUnavailable");
        if (_gpuSnapshot.Status == GpuMetricsStatus.WarmingUp) return Strings.T("GpuWarmingUp");
        if (_gpuSnapshot.Status != GpuMetricsStatus.Ready) return Strings.T("GpuUnavailable");

        var adapters = HardwareGpuAdapters(_gpuSnapshot);
        if (adapters.Length == 0) return Strings.T("GpuUnavailable");
        var lines = new List<string>(adapters.Length);
        for (var index = 0; index < adapters.Length; index++)
        {
            var adapter = adapters[index];
            var label = Strings.T("GpuNumber", index);
            if (!string.IsNullOrWhiteSpace(adapter.Hardware?.Model)) label += $" · {adapter.Hardware.Model}";
            var usage = adapter.Usage;
            var line = $"{label}: {(usage is null ? "—" : $"{usage.Percent:F1}%")}";
            if (usage?.BusiestEngine is { } engine) line += $" · {engine.Kind}";
            lines.Add(line);
        }
        return string.Join("\n", lines);
    }

    public void ApplyAlwaysOnTop(bool onTop)
    {
        Topmost = onTop;
        PinButton.IsChecked = onTop;
        WidgetPinItem.IsChecked = onTop;
        UpdatePinToolTip();
        UpdatePinAutomationName();
    }

    public void UpdateMetrics(
        double cpuPercent,
        double cpuUserPercent,
        double cpuKernelPercent,
        float[] cpuHistory,
        float[] cpuKernelHistory,
        double ramPercent,
        float[] ramHistory,
        double usedRamGb,
        double availableRamGb,
        double totalRamGb,
        string? cpuModelName,
        object sample,
        TimeSpan sampleInterval)
    {
        _cpuPercent = cpuPercent;
        _cpuUserPercent = cpuUserPercent;
        _cpuKernelPercent = cpuKernelPercent;
        _ramPercent = ramPercent;
        _usedRamGb = usedRamGb;
        _availableRamGb = availableRamGb;
        _totalRamGb = totalRamGb;
        _cpuModelName = cpuModelName?.Trim() ?? string.Empty;
        _historySampleCount = Math.Max(cpuHistory.Length, ramHistory.Length);
        _hasMetricSample = true;

        CpuValueText.Text = $"{cpuPercent:F1}%";
        UpdateMetricValueColors();
        CpuSparkline.UpdateHistory(cpuHistory, cpuKernelHistory, sample, sampleInterval);

        RamValueText.Text = $"{ramPercent:F1}%";
        RamSparkline.UpdateHistory(ramHistory, null, sample, sampleInterval);

        if (_compactMode) UpdateRingValues();
        if (_layoutMode == WidgetLayout.Minimal) UpdateBarValues();

        UpdateMetricToolTips();
    }

    /// <summary>
    /// Keeps the visible readings on the same usage-sensitive colour ramp as the tooltip values.
    /// Called again after localization/theme changes because the base colours come from the palette.
    /// </summary>
    private void UpdateMetricValueColors()
    {
        var cpuBrush = UsageHeat.Solid(_cpuPercent, UsageHeat.FromResource("CpuColor", CpuFallback));
        var ramBrush = UsageHeat.Solid(_ramPercent, UsageHeat.FromResource("RamColor", RamFallback));
        CpuValueText.Foreground = cpuBrush;
        RamValueText.Foreground = ramBrush;
        CpuRingValueText.Foreground = cpuBrush;
        RamRingValueText.Foreground = ramBrush;
    }

    /// <summary>
    /// Updates the already-open tooltip bodies in place. Replacing ToolTip content on every sample
    /// closes WPF's popup while the pointer is still over the metric row.
    /// </summary>
    private void UpdateMetricToolTips()
    {
        var cpuModel = string.IsNullOrWhiteSpace(_cpuModelName) ? Strings.T("Unknown") : _cpuModelName;
        var historyHint = Strings.T("HistorySamples", _historySampleCount);
        var cpuValue = $"{_cpuPercent:F1}%";
        var cpuBrush = UsageHeat.Solid(_cpuPercent, UsageHeat.FromResource("CpuColor", CpuFallback));
        var cpuDetail = $"{Strings.T("CpuModel")}: {cpuModel}\n{Strings.T("CpuUserLabel")}: {_cpuUserPercent:F1}%\n{Strings.T("CpuKernelLabel")}: {_cpuKernelPercent:F1}%";

        _cpuTip.SetContent(Strings.T("Cpu"), cpuValue, cpuBrush, cpuDetail, historyHint);
        _cpuRingTip.SetContent(Strings.T("Cpu"), cpuValue, cpuBrush, cpuDetail);

        var ramBaseColor = UsageHeat.FromResource("RamColor", RamFallback);
        var ramValue = $"{_totalRamGb:F1} GB";
        var ramDetail = $"{Strings.T("InUseMemory")}: {_usedRamGb:F1} GB ({_ramPercent:F1}%)\n{Strings.T("AvailableMemory")}: {_availableRamGb:F1} GB";

        _ramTip.SetContent(Strings.T("TotalRamLabel"), ramValue, UsageHeat.Solid(0, ramBaseColor), ramDetail, historyHint);
        _ramRingTip.SetContent(Strings.T("TotalRamLabel"), ramValue, UsageHeat.Solid(0, ramBaseColor), ramDetail);
    }

    /// <summary>
    /// Places the widget for the first time, once its measured size is known. A window using
    /// <c>SizeToContent</c> reports NaN as its height before the first layout pass.
    /// </summary>
    private void ApplyInitialPosition()
    {
        if (_positionApplied) return;
        _positionApplied = true;

        // The layout follows the display the widget actually lands on, so a saved position on a
        // small secondary screen opens compact even though the last session ended elsewhere.
        var hasSavedPosition = _settings.WidgetBoundsSaved;
        string? destinationName = null;
        string? destinationSize = null;

        if (hasSavedPosition)
        {
            MoveOnScreen(_settings.WidgetLeft, _settings.WidgetTop);
            destinationName = MonitorPlacement.GetMonitorNameForPoint(this, Left, Top) ?? MonitorPlacement.GetMonitorName(this);
            destinationSize = MonitorPlacement.GetMonitorSizeForPoint(this, Left, Top) ?? MonitorPlacement.GetMonitorSize(this);
        }
        else
        {
            var area = MonitorPlacement.PrimaryWorkArea;
            MoveOnScreen(area.Right - Width - DefaultEdgeMargin, area.Bottom - DefaultEdgeMargin - 160);
            destinationName = MonitorPlacement.GetMonitorName(this);
            destinationSize = MonitorPlacement.GetMonitorSize(this);
        }

        _monitorName = destinationName;
        _monitorSize = destinationSize;
        SetLayoutMode(_settings.ResolveWidgetLayout(_monitorName, _monitorSize));
    }

    /// <summary>
    /// Moves the widget to the requested position, clamped so the whole window stays inside the
    /// work area of the nearest monitor. A position saved on a monitor that is now gone therefore
    /// lands on the closest existing display instead of off screen.
    /// </summary>
    private void MoveOnScreen(double left, double top)
    {
        var (clampedLeft, clampedTop) = MonitorPlacement.ClampToNearestMonitor(this, left, top);
        Left = clampedLeft;
        Top = clampedTop;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        if (PresentationSource.FromVisual(this) is HwndSource source)
        {
            source.AddHook(WindowMessageHook);
        }
    }

    private void Window_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible)
        {
            StopLayoutTransition();
            UpdateGpuMetrics(null);
        }
        // Coming back from a hidden period, the display layout may have changed meanwhile.
        if (IsVisible && _positionApplied) MoveOnScreen(Left, Top);
    }

    private IntPtr WindowMessageHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_DISPLAYCHANGE)
        {
            // A monitor was added, removed or rearranged while the widget is on screen.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_positionApplied) MoveOnScreen(Left, Top);
                _topmostGuard.Ensure();
            }));
        }

        return IntPtr.Zero;
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // SizeToContent means taller content (a longer translation, a different DPI) could push
        // the widget past the bottom edge, so re-clamp once the new size is known.
        if (_positionApplied && !_layoutTransitionActive && (e.HeightChanged || e.WidthChanged))
            MoveOnScreen(Left, Top);
    }

    private void Window_LocationChanged(object sender, EventArgs e)
    {
        if (_draggingBrand) _brandMoved = true;
        PositionChanged?.Invoke(Left, Top);
    }

    /// <summary>
    /// Adopts the layout configured for the display the widget now sits on. Called when the drag
    /// ends, not from LocationChanged: that event fires on every mouse move, and resizing the
    /// card mid-drag would fight the pointer.
    /// </summary>
    private void SyncLayoutToCurrentMonitor()
    {
        if (!_positionApplied) return;

        var name = MonitorPlacement.GetMonitorName(this);
        if (name is null || string.Equals(name, _monitorName, StringComparison.Ordinal)) return;

        _monitorName = name;
        _monitorSize = MonitorPlacement.GetMonitorSize(this);
        SetLayoutMode(_settings.ResolveWidgetLayout(_monitorName, _monitorSize));
    }

    private void UpdatePinToolTip()
    {
        var state = PinButton.IsChecked == true ? Strings.T("WidgetPinned") : Strings.T("WidgetUnpinned");
        PinButton.ToolTip = $"{Strings.T("AlwaysOnTop")} ({state})";
    }

    private void UpdatePinAutomationName()
    {
        // The tooltip is the same in both states; assistive tech needs the state itself.
        var state = PinButton.IsChecked == true ? Strings.T("WidgetPinned") : Strings.T("WidgetUnpinned");
        AutomationProperties.SetName(PinButton, $"{Strings.T("AlwaysOnTop")} ({state})");
    }

    public void UpdateDiskMetrics(DiskTelemetrySnapshot snapshot)
    {
        _diskSnapshot = snapshot;
        DiskActivityLed.UpdateMetrics(snapshot);
        DiskGraph.UpdateMetrics(snapshot);
        if (_layoutMode == WidgetLayout.Minimal) UpdateBarValues();
    }

    /// <summary>Feeds one disk activity probe to the lamps in the expanded and compact layouts.</summary>
    public void SetDiskActivity(DiskActivityReading reading)
    {
        DiskActivityLed.SetActivity(reading);
        DiskGraph.SetActivity(reading);
    }

    /// <summary>
    /// Whether a disk lamp is on screen. The expanded graph and the compact pill carry one;
    /// the minimal bars do not, so the host stops the fast probe while the widget is hidden or
    /// in the minimal layout.
    /// </summary>
    public bool ShowsDiskLamp => IsVisible && _settings.WidgetShowDisk && _layoutMode != WidgetLayout.Minimal;

    /// <summary>Whether the host should sample GPU counters for this widget.</summary>
    public bool ShowsGpu => IsVisible && _settings.WidgetShowGpu;

    private void UpdateBarValues()
    {
        CpuBarFill.Height = Math.Clamp(_cpuPercent, 0, 100) * 0.64;
        RamBarFill.Height = Math.Clamp(_ramPercent, 0, 100) * 0.64;
        var ready = _diskSnapshot.Status == DiskMetricsStatus.Ready;
        DiskBarFill.Height = ready ? Math.Clamp(_diskSnapshot.Combined.ActivePercent, 0, 100) * 0.64 : 0;
        CpuBarValue.Text = $"{_cpuPercent:F0}%"; RamBarValue.Text = $"{_ramPercent:F0}%";
        DiskBarValue.Text = ready ? $"{_diskSnapshot.Combined.ActivePercent:F0}%" : "—";
        DiskBar.ToolTip = ready ? Strings.T("DiskActivity") + $": {_diskSnapshot.Combined.ActivePercent:F1}%" : Strings.T("DiskUnavailable");
        CpuBar.ToolTip = Strings.T("Cpu") + $": {_cpuPercent:F1}%";
        RamBar.ToolTip = Strings.T("Ram") + $": {_ramPercent:F1}%";
    }
    private void CpuActivity_Click(object sender, RoutedEventArgs e) => MenuActionRequested?.Invoke(WidgetMenuAction.CpuPerformance);
    private void RamActivity_Click(object sender, RoutedEventArgs e) => MenuActionRequested?.Invoke(WidgetMenuAction.MemoryPerformance);
    private void GpuActivity_Click(object sender, RoutedEventArgs e) => MenuActionRequested?.Invoke(WidgetMenuAction.GpuPerformance);
    private void DiskActivity_Click(object sender, RoutedEventArgs e) => MenuActionRequested?.Invoke(WidgetMenuAction.DiskPerformance);

    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;

        // Pressing a header button (more, pin, close, disk LED) must activate it instead of
        // starting a window drag: the drag loop swallows the click.
        if (Brand.IsMouseOver || IsInsideButton(e.OriginalSource as DependencyObject)) return;

        // A double click on the body switches the layout, like CyberWall's widget. Checking
        // ClickCount here (not a separate MouseDoubleClick handler) keeps the second press from
        // also entering the drag loop.
        if (e.ClickCount == 2)
        {
            ToggleCompactMode();
            e.Handled = true;
            return;
        }

        try
        {
            StopLayoutTransition();
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // DragMove throws when the button was released between the event and the call.
        }

        // The drag is over, so the widget is where the user left it: adopt that display's layout.
        SyncLayoutToCurrentMonitor();
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source != null)
        {
            if (source is System.Windows.Controls.Primitives.ButtonBase) return true;
            source = VisualTreeWalk.GetParent(source);
        }

        return false;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    private void MoreButton_Click(object sender, RoutedEventArgs e)
    {
        // Remember the owning press, not its duration: a slow release must not reopen the popup.
        if (_dismissedByMorePress) { _dismissedByMorePress = false; WidgetMenu.IsOpen = false; MenuButtonToggle.MarkOpened(WidgetMenu); return; }
        MenuButtonToggle.Toggle(MoreButton, WidgetMenu);
    }

    private void WidgetMenu_Opened(object sender, RoutedEventArgs e)
    {
        _dismissedByMorePress = false;
        MenuButtonToggle.MarkOpened(WidgetMenu);

        // The popup backdrop needs its HWND, which only exists once the menu is open, so
        // the widget preserves the same transparent corners as the other app menus.
        if (PresentationSource.FromVisual(WidgetMenu) is HwndSource source && source.Handle != IntPtr.Zero)
        {
            MenuGlassEffect.UseTransparentBackdrop(source.Handle);
        }
    }

    private void WidgetMenu_Closed(object sender, RoutedEventArgs e) =>
        MenuButtonToggle.TrackDismissal(WidgetMenu);

    private void WidgetMeter_Click(object sender, RoutedEventArgs e)
    {
        var metric = ReferenceEquals(sender, WidgetCpuMeterItem) ? WidgetMetric.Cpu
            : ReferenceEquals(sender, WidgetRamMeterItem) ? WidgetMetric.Ram
            : ReferenceEquals(sender, WidgetGpuMeterItem) ? WidgetMetric.Gpu : WidgetMetric.Disk;
        var item = (MenuItem)sender;
        var visible = item.IsChecked;
        if (!_settings.SetWidgetMetricVisible(metric, visible))
        {
            item.IsChecked = true;
            return;
        }

        RefreshMetricVisibility();
        MetricVisibilityChanged?.Invoke(metric, visible);
    }

    private void WidgetSize_Click(object sender, RoutedEventArgs e)
    {
        var layout = ReferenceEquals(sender, WidgetSmallItem) ? WidgetLayout.Minimal : ReferenceEquals(sender, WidgetMediumItem) ? WidgetLayout.Compact : WidgetLayout.Expanded;
        SetLayoutFromUser(layout);
    }

    private void ToggleCompactMode() => SetLayoutFromUser((WidgetLayout)(((int)_layoutMode + 1) % 3));

    private void SetLayoutFromUser(WidgetLayout layout)
    {
        SetLayoutMode(layout);
        LayoutModeChanged?.Invoke(layout, MonitorPlacement.GetMonitorName(this) ?? _monitorName, MonitorPlacement.GetMonitorSize(this) ?? _monitorSize);
    }

    private void StopWidgetAnimationBeforeDrag() => StopLayoutTransition();

    private void Brand_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;
        e.Handled = true;
        StopLayoutTransition();
        _brandMoved = false;
        _draggingBrand = true;
        try { DragMove(); }
        catch (InvalidOperationException) { return; }
        finally { _draggingBrand = false; }
        SyncLayoutToCurrentMonitor();
        if (!_brandMoved) MenuActionRequested?.Invoke(WidgetMenuAction.About);
    }

    private void PinButton_Click(object sender, RoutedEventArgs e) =>
        AlwaysOnTopChanged?.Invoke(PinButton.IsChecked == true);

    private void WidgetPinItem_Click(object sender, RoutedEventArgs e)
    {
        var onTop = WidgetPinItem.IsChecked;
        ApplyAlwaysOnTop(onTop);
        AlwaysOnTopChanged?.Invoke(onTop);
    }

    private void WidgetShowItem_Click(object sender, RoutedEventArgs e) =>
        MenuActionRequested?.Invoke(WidgetMenuAction.ShowMainWindow);

    private void WidgetSysInfoItem_Click(object sender, RoutedEventArgs e) =>
        MenuActionRequested?.Invoke(WidgetMenuAction.SystemInformation);

    private void WidgetSettingsItem_Click(object sender, RoutedEventArgs e) =>
        MenuActionRequested?.Invoke(WidgetMenuAction.Settings);

    private void WidgetAboutItem_Click(object sender, RoutedEventArgs e) =>
        MenuActionRequested?.Invoke(WidgetMenuAction.About);

    private void WidgetExitItem_Click(object sender, RoutedEventArgs e) =>
        MenuActionRequested?.Invoke(WidgetMenuAction.Exit);
}
