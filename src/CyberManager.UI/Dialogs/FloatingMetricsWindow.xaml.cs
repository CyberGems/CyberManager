using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using CyberManager.Common.I18n;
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
    Exit
}

/// <summary>
/// Small always-on-top companion window that mirrors the CPU and memory sparklines of the main
/// window so the metrics stay visible while the main window is hidden in the tray.
/// It is a passive view: the main window owns the sampling and pushes values in through
/// <see cref="UpdateMetrics"/>, which keeps the shared history ring buffer advancing once.
/// </summary>
public partial class FloatingMetricsWindow : Window
{
    private const int WM_DISPLAYCHANGE = 0x007E;

    /// <summary>Gap kept from the work area edge when the widget is placed for the first time.</summary>
    private const double DefaultEdgeMargin = 24;

    /// <summary>Width of the sparkline layout. The XAML declares the same value.</summary>
    private const double ExpandedWidth = 330;

    /// <summary>Width of the ring layout: the two rings and the header buttons, nothing else.</summary>
    private const double CompactWidth = 244;

    private static readonly Color CpuFallback = Color.FromRgb(0x10, 0xB9, 0x81);
    private static readonly Color RamFallback = Color.FromRgb(0x24, 0xA6, 0xB5);

    private readonly MetricToolTipContent _cpuTip;
    private readonly MetricToolTipContent _ramTip;
    // The compact layout shows its own cards: a ToolTip can belong to one element at a time,
    // so sharing the expanded rows' tips between layouts would steal them back and forth.
    private readonly MetricToolTipContent _cpuRingTip;
    private readonly MetricToolTipContent _ramRingTip;
    private bool _positionApplied;
    private bool _hasMetricSample;
    private bool _compactMode;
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
    /// Raised when the user switches the compact layout, with the monitor the choice was made on
    /// and its resolution. The host persists both keys.
    /// </summary>
    public event Action<bool, string?, string?>? CompactModeChanged;

    /// <summary>Raised when the widget is moved, with its new screen position.</summary>
    public event Action<double, double>? PositionChanged;

    /// <summary>Raised when the user picks an entry from the widget context menu.</summary>
    public event Action<WidgetMenuAction>? MenuActionRequested;

    public FloatingMetricsWindow()
    {
        InitializeComponent();
        _topmostGuard = new TopmostGuard(this);
        CpuRow.ToolTip = MetricToolTipContent.Create(out _cpuTip);
        RamRow.ToolTip = MetricToolTipContent.Create(out _ramTip);
        CpuRingColumn.ToolTip = MetricToolTipContent.Create(out _cpuRingTip);
        RamRingColumn.ToolTip = MetricToolTipContent.Create(out _ramRingTip);
        CyberManagerWindowChrome.Apply(this, 12);
        _compactMode = App.Settings.WidgetCompactMode;
        ApplyCompactLayout();
        ApplyLocalization();
        ApplyAlwaysOnTop(App.Settings.WidgetAlwaysOnTop);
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
    /// Switches between the sparkline layout and the compact ring layout, and keeps the
    /// compact row in the context menu in step with it.
    /// </summary>
    public void SetCompactMode(bool compact)
    {
        if (_compactMode == compact && WidgetCompactItem.IsChecked == compact) return;

        var animate = IsVisible && _positionApplied && SystemParameters.ClientAreaAnimation;
        var previousWidth = ActualWidth;
        var previousHeight = ActualHeight;
        var previousLeft = Left;
        var previousTop = Top;
        StopLayoutTransition(preserveCurrentBounds: animate);
        _compactMode = compact;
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
        var targetWidth = _compactMode ? CompactWidth : ExpandedWidth;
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
            _compactMode ? CompactPanel : ExpandedPanel,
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
        if (!preserveCurrentBounds)
        {
            // Keep resize callbacks suspended until every clock has released its property.
            SizeToContent = SizeToContent.Height;
            _layoutTransitionActive = false;
        }
    }

    private void ApplyCompactLayout(bool resizeWindow = true)
    {
        ExpandedPanel.Visibility = _compactMode ? Visibility.Collapsed : Visibility.Visible;
        CompactPanel.Visibility = _compactMode ? Visibility.Visible : Visibility.Collapsed;
        WidgetCompactItem.IsChecked = _compactMode;

        // The rings need far less room than a sparkline row, so the whole widget narrows with
        // the layout instead of leaving empty card on both sides.
        if (resizeWindow) ResizeWidth(_compactMode ? CompactWidth : ExpandedWidth);

        if (_hasMetricSample)
        {
            UpdateRingValues();
            UpdateMetricToolTips();
        }
    }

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
        DiskActivityLed.RefreshLocalization();
        CpuLabel.Text = Strings.T("Cpu");
        RamLabel.Text = Strings.T("Ram");
        CpuRingLabel.Text = Strings.T("Cpu");
        RamRingLabel.Text = Strings.T("Ram");
        CloseButton.ToolTip = HotkeyToolTipContent.WithShortcut(Strings.T("CloseWidget"), KeyboardShortcuts.Close);
        AutomationProperties.SetName(CloseButton, Strings.T("CloseWidget"));
        MoreButton.ToolTip = Strings.T("MoreOptions");
        AutomationProperties.SetName(MoreButton, Strings.T("MoreOptions"));
        UpdatePinAutomationName();
        UpdatePinToolTip();

        WidgetPinItem.Header = Strings.T("AlwaysOnTop");
        WidgetCompactItem.Header = Strings.T("CompactMode");
        WidgetShowItem.Header = Strings.T("ShowMainWindow");
        WidgetShowItem.InputGestureText = App.Settings.GlobalHotkey;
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
        var hasSavedPosition = App.Settings.WidgetBoundsSaved;
        string? destinationName = null;
        string? destinationSize = null;

        if (hasSavedPosition)
        {
            MoveOnScreen(App.Settings.WidgetLeft, App.Settings.WidgetTop);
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
        SetCompactMode(App.Settings.ResolveWidgetCompactMode(_monitorName, _monitorSize));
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
        if (!IsVisible) StopLayoutTransition();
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

    private void Window_LocationChanged(object sender, EventArgs e) => PositionChanged?.Invoke(Left, Top);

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
        SetCompactMode(App.Settings.ResolveWidgetCompactMode(_monitorName, _monitorSize));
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

    public void UpdateDiskMetrics(DiskTelemetrySnapshot snapshot) => DiskActivityLed.UpdateMetrics(snapshot);
    private void DiskActivity_Click(object sender, RoutedEventArgs e) => MenuActionRequested?.Invoke(WidgetMenuAction.DiskPerformance);

    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;

        // Pressing a header button (more, pin, close, disk LED) must activate it instead of
        // starting a window drag: the drag loop swallows the click.
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;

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
            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    private void MoreButton_Click(object sender, RoutedEventArgs e) =>
        MenuButtonToggle.Toggle(MoreButton, WidgetMenu);

    private void WidgetMenu_Opened(object sender, RoutedEventArgs e)
    {
        MenuButtonToggle.MarkOpened(WidgetMenu);

        // MenuGlassEffect needs the popup HWND, which only exists once the menu is open, so
        // the widget applies the same acrylic surface the other app menus use.
        if (PresentationSource.FromVisual(WidgetMenu) is HwndSource source && source.Handle != IntPtr.Zero)
        {
            MenuGlassEffect.ApplyBlur(source.Handle, ThemeManager.IsDarkTheme);
        }
    }

    private void WidgetMenu_Closed(object sender, RoutedEventArgs e) =>
        MenuButtonToggle.TrackDismissal(WidgetMenu);

    private void WidgetCompactItem_Click(object sender, RoutedEventArgs e)
    {
        // The row itself is the source of truth here: WPF already flipped its check state.
        SetCompactModeFromUser(WidgetCompactItem.IsChecked == true);
    }

    /// <summary>Flips the layout; a double click on the widget body lands here.</summary>
    private void ToggleCompactMode() => SetCompactModeFromUser(!_compactMode);

    /// <summary>
    /// Applies a layout the user picked and records it for the display it was picked on. Both
    /// entry points (the More row and the double click) go through here so they cannot drift.
    /// </summary>
    private void SetCompactModeFromUser(bool compact)
    {
        SetCompactMode(compact);
        CompactModeChanged?.Invoke(
            compact,
            MonitorPlacement.GetMonitorName(this) ?? _monitorName,
            MonitorPlacement.GetMonitorSize(this) ?? _monitorSize);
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
