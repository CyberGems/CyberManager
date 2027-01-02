import { execFileSync } from 'node:child_process';
// Minimal deterministic smoke check for CyberManager.
// Verifies that the repo still has its entry points and the core domain vocabulary.
import fs from 'node:fs';
import path from 'node:path';

// Release workflow hardening (SUITE-SECURITY.md section 6): pinned actions,
// build provenance, SBOM and reusable-workflow pins must stay in place.
execFileSync(process.execPath, ['scripts/check-release-workflow.mjs'], { stdio: 'inherit' });

const APP = path.basename(process.cwd());
const CHECKS = {
  "CyberClock": {
    "files": [
      "src-tauri/tauri.conf.json",
      "src"
    ],
    "keywords": [
      "clock",
      "timer",
      "calendar"
    ]
  },
  "CyberFeeds": {
    "files": [
      "package.json",
      "src"
    ],
    "keywords": [
      "rss",
      "feed",
      "youtube"
    ]
  },
  "CyberFiles": {
    "files": [
      "src-tauri/tauri.conf.json",
      "src"
    ],
    "keywords": [
      "dual",
      "pane",
      "file"
    ]
  },
  "CyberGo": {
    "files": [
      "package.json",
      "src"
    ],
    "keywords": [
      "reminder",
      "agenda",
      "task"
    ]
  },
  "CyberLauncher": {
    "files": [
      "package.json",
      "src"
    ],
    "keywords": [
      "hotkey",
      "launcher",
      "terminal"
    ]
  },
  "CyberManager": {
    "files": [
      "Directory.Build.props",
      "src"
    ],
    "keywords": [
      "process",
      "task manager",
      "compact"
    ]
  },
  "CyberNotes": {
    "files": [
      "package.json",
      "src"
    ],
    "keywords": [
      "note",
      "folder",
      "floating"
    ]
  },
  "CyberPaste": {
    "files": [
      "src-tauri/tauri.conf.json",
      "frontend"
    ],
    "keywords": [
      "clipboard",
      "history",
      "local"
    ],
    "walk": [
      "frontend",
      "src-tauri",
      "scripts"
    ]
  },
  "CyberSnap": {
    "files": [
      "Directory.Build.props",
      "tests/CyberSnap.ResultTabs.Smoke"
    ],
    "keywords": [
      "capture",
      "annotation",
      "ocr"
    ]
  },
  "CyberTray": {
    "files": [
      "package.json",
      "src"
    ],
    "keywords": [
      "hotspot",
      "tray",
      "shortcut"
    ]
  },
  "CyberViewer": {
    "files": [
      "package.json",
      "main.js"
    ],
    "keywords": [
      "viewer",
      "video",
      "audio"
    ],
    "walk": [
      "."
    ]
  },
  "CyberWall": {
    "files": [
      "Directory.Build.props",
      "src"
    ],
    "keywords": [
      "firewall",
      "mode",
      "connection"
    ]
  }
};
const cfg = CHECKS[APP];
if (!cfg) {
  console.error(`No smoke config for ${APP}`);
  process.exit(1);
}

const problems = [];
for (const rel of cfg.files) {
  if (!fs.existsSync(path.resolve(rel))) problems.push(`missing: ${rel}`);
}

const skip = new Set(['node_modules', 'dist', 'target', 'bin', 'obj', '.git', 'artifacts']);
const exts = new Set(['.ts', '.tsx', '.js', '.jsx', '.mjs', '.cjs', '.cs', '.rs', '.json', '.html', '.css']);
const chunks = [];
function walk(dir, depth = 0) {
  if (depth > 8 || !fs.existsSync(dir)) return;
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    if (skip.has(entry.name)) continue;
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) walk(full, depth + 1);
    else if (exts.has(path.extname(entry.name))) {
      try { chunks.push(fs.readFileSync(full, 'utf8')); } catch {}
    }
  }
}
for (const dir of cfg.walk ?? ['src', 'tests', 'src-tauri']) walk(dir);
const corpus = chunks.join('\n').toLowerCase();

for (const kw of cfg.keywords) {
  if (!corpus.includes(kw.toLowerCase())) problems.push(`missing keyword: ${kw}`);
}

if (fs.existsSync('package.json')) {
  try {
    const pkg = JSON.parse(fs.readFileSync('package.json', 'utf8'));
    if (!pkg.scripts?.build && !pkg.scripts?.dev && !pkg.scripts?.start) problems.push('package.json has no build/dev/start script');
  } catch (err) {
    problems.push(`invalid package.json: ${err.message}`);
  }
}

if (fs.existsSync('src-tauri/Cargo.toml')) {
  const cargo = fs.readFileSync('src-tauri/Cargo.toml', 'utf8');
  if (!cargo.includes('[package]')) problems.push('src-tauri/Cargo.toml has no [package] section');
}

if (!fs.existsSync('LICENSE')) problems.push('missing: LICENSE');

if (problems.length) {
  console.error(`SMOKE FAIL ${APP}`);
  for (const problem of problems) console.error(` - ${problem}`);
  process.exit(1);
}
console.log(`SMOKE PASS ${APP} (${cfg.files.length} paths, ${cfg.keywords.length} keywords)`);

if (APP === 'CyberManager') {
  const onboardingXaml = path.resolve('src/CyberManager.UI/Dialogs/OnboardingWindow.xaml');
  const onboardingCs = path.resolve('src/CyberManager.UI/Dialogs/OnboardingWindow.xaml.cs');
  if (!fs.existsSync(onboardingXaml) || !fs.existsSync(onboardingCs)) {
    console.error('SMOKE FAIL CyberManager - missing OnboardingWindow dialog files');
    process.exit(1);
  }
  // MainWindow lives across several partial files; the gating check must read the whole
  // class, not just the main file, or a legitimate move breaks the guard.
  const mainWindowDir = path.resolve('src/CyberManager.UI');
  const mainSource = fs.readdirSync(mainWindowDir)
    .filter(name => /^MainWindow.*\.cs$/.test(name))
    .map(name => fs.readFileSync(path.join(mainWindowDir, name), 'utf8'))
    .join('\n');
  if (!mainSource.includes('OnboardingCompleted') || !mainSource.includes('ShowOnboarding') || !mainSource.includes('App.Settings.OnboardingCompleted && !App.Settings.HasSeenTrayPinTip')) {
    console.error('SMOKE FAIL CyberManager - onboarding/tray-pin gating missing in MainWindow');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager onboarding & tray-pin gating');
  const searchInput = fs.readFileSync('src/CyberManager.UI/Services/SearchHistoryInput.cs', 'utf8');
  const compactSearch = fs.readFileSync('src/CyberManager.UI/Controls/CompactProcessView.xaml.cs', 'utf8');
  if (!mainSource.includes('SearchHistoryInput.Attach(FullSearchBar, SearchBox, ClearBtn') ||
      !compactSearch.includes('SearchHistoryInput.Attach(CompactSearchBar, SearchBox, ClearSearchButton') ||
      !mainSource.includes('SearchHistoryInput.ConfigurePopup(popup, target, this)') ||
      !searchInput.includes('popup.StaysOpen = true') ||
      !searchInput.includes('owner.RemoveHandler(Mouse.PreviewMouseDownEvent, ownerOutside)') ||
      !searchInput.includes('InputManager.Current.PreProcessInput -= outside') ||
      !searchInput.includes('DataObject.AddPastingHandler(box') ||
      !searchInput.includes('_suppressFocusOpen = true') ||
      !searchInput.includes('PauseRestoredFocus') ||
      !mainSource.includes('FocusSearchBox(requestHistory: false)') ||
      !searchInput.includes('internal static void RestoreFocus(TextBox box)') ||
      !compactSearch.includes('SearchHistoryInput.FocusFromUser(SearchBox)')) {
    console.error('SMOKE FAIL CyberManager - search history must preserve clear and outside clicks in both modes');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager search history mouse handling');
  if (!mainSource.includes('Topmost = App.Settings.ResolveAlwaysOnTop(_isCompactMode)') ||
      !mainSource.includes('App.Settings.ToggleAlwaysOnTop(_isCompactMode)') ||
      !mainSource.includes('CompactView.SetPinned(App.Settings.CompactAlwaysOnTop)') ||
      mainSource.includes('Topmost = App.Settings.AlwaysOnTop')) {
    console.error('SMOKE FAIL CyberManager - compact and full pin states must remain independent');
    process.exit(1);
  }
  const diskDisplay = fs.readFileSync('src/CyberManager.UI/Controls/DiskMetricDisplay.xaml.cs', 'utf8');
  const fullLayout = fs.readFileSync('src/CyberManager.UI/MainWindow.xaml', 'utf8');
  const compactLayout = fs.readFileSync('src/CyberManager.UI/Controls/CompactProcessView.xaml', 'utf8');
  const widgetLayout = fs.readFileSync('src/CyberManager.UI/Dialogs/FloatingMetricsWindow.xaml', 'utf8');
  if (!fullLayout.includes('x:Name="DiskMetricCard"') || !compactLayout.includes('x:Name="DiskHeader"') ||
      compactLayout.includes('DiskMetricChip') ||
      !mainSource.includes('ResponsiveMetricsToolbar.Arrange') ||
      !diskDisplay.includes('DiskMetricsCollector.SampleInterval') ||
      !diskDisplay.includes('LabelFontSizeProperty') ||
      !widgetLayout.includes('LabelFontSize="11"') ||
      !widgetLayout.includes('LabelFontWeight="SemiBold"') ||
      !widgetLayout.includes('LedSize="8.4"') ||
      !widgetLayout.includes('DiskActivityIndicator') || compactSearch.includes('new RoutedEventArgs()')) {
    console.error('SMOKE FAIL CyberManager - disk card, compact header lamp, widget LED and compact history event must remain wired');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager disk card, compact header lamp and history event');

  // Disk activity lamp: the compact Disk header, the full disk card and the widget share one
  // lamp control fed by a fast probe with its own baseline, gated to the moments a lamp is on
  // screen, and drawn with gradient brushes instead of the bitmap effect that made the old LED costly.
  const pillXaml = fs.readFileSync('src/CyberManager.UI/Controls/DiskActivityIndicator.xaml', 'utf8');
  const chipXaml = fs.readFileSync('src/CyberManager.UI/Controls/DiskMetricDisplay.xaml', 'utf8');
  const collector = fs.readFileSync('src/CyberManager.Core/Engine/DiskMetricsCollector.cs', 'utf8');
  const nativeDisk = fs.readFileSync('src/CyberManager.Core/Engine/NativeDiskPerformanceSource.cs', 'utf8');
  const widgetSource = fs.readFileSync('src/CyberManager.UI/Dialogs/FloatingMetricsWindow.xaml.cs', 'utf8');
  if (!pillXaml.includes('DiskActivityLed') || !chipXaml.includes('x:Name="FullActivityLed"') ||
      chipXaml.indexOf('x:Name="FullLabel"') > chipXaml.indexOf('x:Name="FullActivityLed"') ||
      pillXaml.includes('DropShadowEffect') ||
      !collector.includes('public DiskActivityReading SampleActivity()') ||
      !nativeDisk.includes('public DiskActivityReading ReadActivity()') || !nativeDisk.includes('device.ActivityPrevious') ||
      !mainSource.includes('await Task.Run(_diskCollector.SampleActivity)') ||
      !mainSource.includes('private bool ShouldSampleDiskActivity') || !mainSource.includes('StopDiskActivitySampling();') ||
      !mainSource.includes('DiskMetricCard.SetActivity(reading)') ||
      !widgetSource.includes('public bool ShowsDiskLamp =>') || !widgetSource.includes('DiskGraph.SetActivity(reading)') ||
      !compactSearch.includes('public void SetDiskActivity(DiskActivityReading reading)')) {
    console.error('SMOKE FAIL CyberManager - disk activity lamp, fast probe or its visibility gating missing');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager disk activity lamp and fast probe');

  // Compact per-process Disk column: throughput comes from the IoCounters already present in the
  // NT process snapshot, so the column adds no second syscall per refresh.
  const diskTracker = fs.readFileSync('src/CyberManager.Core/Engine/ProcessDiskTracker.cs', 'utf8');
  const processCollector = fs.readFileSync('src/CyberManager.Core/Engine/ProcessCollector.cs', 'utf8');
  const processInfo = fs.readFileSync('src/CyberManager.Common/Models/ProcessInfo.cs', 'utf8');
  const processListVm = fs.readFileSync('src/CyberManager.UI/ViewModels/ProcessListViewModel.cs', 'utf8');
  const compactSource = fs.readFileSync('src/CyberManager.UI/Controls/CompactProcessView.xaml.cs', 'utf8');
  const diskHeader = fs.readFileSync('src/CyberManager.UI/Controls/MetricHeaderContent.cs', 'utf8');
  const diskHeaderMenu = fs.readFileSync('src/CyberManager.UI/Controls/DiskHeaderMenu.cs', 'utf8');
  const sortableSettings = fs.readFileSync('src/CyberManager.Common/Settings/AppSettings.cs', 'utf8');
  const themeSource = fs.readFileSync('src/CyberManager.UI/Services/ThemeManager.cs', 'utf8');
  if (!compactLayout.includes('SortMemberPath="DiskBytesPerSecond"') ||
      !compactLayout.includes('Binding="{Binding DiskFormatted}"') ||
      !compactLayout.includes('controls:DiskHeaderContent') ||
      !fullLayout.includes('x:Name="DiskColumn"') ||
      !compactSource.includes('"DiskBytesPerSecond" => BaseDiskColumnWidth') ||
      !compactSource.includes('DiskHeader.Label = Strings.T("DiskLedLabel")') ||
      !compactSource.includes('DiskHeader.Total =') ||
      !compactSource.includes('DiskHeader.SetActivity(reading)') ||
      !compactSource.includes('DiskHeader.TotalFontSize = totalSize') ||
      !compactSource.includes('CompactGrid.ColumnHeaderHeight = CurrentHeaderHeight(totalSize)') ||
      !compactSource.includes('DiskHeader.IsSortModeVisible') ||
      !diskHeader.includes('TotalFontSize') ||
      !diskHeader.includes('SortModeElement') ||
      !diskHeader.includes('DiskHeaderMenu.SortModeText') ||
      !diskHeader.includes('OpenPerformanceRequested') ||
      !diskHeader.includes('SetOpenPerformanceText') ||
      !compactSource.includes('SortColumnRequested') ||
      !compactSource.includes('DiskHeaderMenu.Populate(') ||
      !mainSource.includes('CompactView.DiskPerformanceRequested += (_, _) => OpenDiskPerformance()') ||
      !mainSource.includes('CompactView.SortColumnRequested += (_, sortColumn) => ApplyDiskSortColumn(sortColumn)') ||
      !mainSource.includes('DiskHeaderMenu.Populate(') ||
      !diskHeaderMenu.includes('DiskReadBytesPerSecond') ||
      !diskHeaderMenu.includes('DiskWriteBytesPerSecond') ||
      !diskHeaderMenu.includes('Strings.T("SortBy")') ||
      !diskHeaderMenu.includes('Strings.T("DiskSortCombined")') ||
      !diskHeaderMenu.includes('Strings.T("OpenDiskPerformance")') ||
      !sortableSettings.includes('"DiskReadBytesPerSecond", "DiskWriteBytesPerSecond"') ||
      !processListVm.includes('"DiskReadBytesPerSecond" => ascending') ||
      !processListVm.includes('"DiskWriteBytesPerSecond" => ascending') ||
      !themeSource.includes('GridHeaderBg: "#0D1521"') ||
      !themeSource.includes('Set("GridHeaderBgBrush", p.GridHeaderBg)') ||
      !compactLayout.includes('GridHeaderBgBrush') ||
      !fullLayout.includes('GridHeaderBgBrush') ||
      !processInfo.includes('public string DiskFormatted') ||
      !processInfo.includes('public string DiskRatesDetails') ||
      !processCollector.includes('ReadTransferCount') || !processCollector.includes('_diskTracker.Update(') ||
      !diskTracker.includes('public sealed class ProcessDiskTracker') ||
      !processListVm.includes('"DiskBytesPerSecond" => ascending')) {
    console.error('SMOKE FAIL CyberManager - per-process Disk columns or their NT counters missing');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager per-process Disk columns');

  // Disk sort mode visibility, keyboard menu access, all-column compact visibility, graph hover
  // dwell/zone handling and centre-anchored mode transitions.
  const diskSortHeader = fs.readFileSync('src/CyberManager.UI/Controls/DiskSortHeaderContent.cs', 'utf8');
  const headerContextMenu = fs.readFileSync('src/CyberManager.UI/Controls/HeaderContextMenu.cs', 'utf8');
  const columnVisibilityMenu = fs.readFileSync('src/CyberManager.UI/Controls/ColumnVisibilityMenu.cs', 'utf8');
  const largeGraph = fs.readFileSync('src/CyberManager.UI/Controls/LargeHistoryGraphControl.cs', 'utf8');
  const windowModePlacement = fs.readFileSync('src/CyberManager.UI/Services/WindowModePlacement.cs', 'utf8');
  const shortcutSheet = fs.readFileSync('src/CyberManager.UI/Controls/KeyboardShortcutsSheet.cs', 'utf8');
  const shortcutConstants = fs.readFileSync('src/CyberManager.UI/Controls/KeyboardShortcuts.cs', 'utf8');
  const keyboardSource = fs.readFileSync('src/CyberManager.UI/MainWindow.KeyboardShortcuts.cs', 'utf8');
  const tooltipSource = fs.readFileSync('src/CyberManager.UI/Controls/MetricToolTipContent.xaml.cs', 'utf8');
  const tooltipDismissal = fs.readFileSync('src/CyberManager.UI/Controls/ToolTipDismissal.cs', 'utf8');
  const appStartupSource = fs.readFileSync('src/CyberManager.UI/App.xaml.cs', 'utf8');
  const compactSettingsSource = fs.readFileSync('src/CyberManager.Common/Settings/AppSettings.cs', 'utf8');
  if (!fullLayout.includes('controls:DiskSortHeaderContent') ||
      !fullLayout.includes('x:Name="MoreColumnsItem"') ||
      !mainSource.includes('PopulateMoreColumnsMenu()') ||
      !mainSource.includes('MoreColumnsItem.Header = Strings.T("Columns")') ||
      !mainSource.includes('OpenDiskHeaderMenuFromKeyboard') ||
      !mainSource.includes('TryOpenFocusedHeaderMenu') ||
      !mainSource.includes('HeaderContextMenu.Open(') ||
      !keyboardSource.includes('modifiers == ModifierKeys.Alt && key == Key.H') ||
      !keyboardSource.includes('TryOpenFocusedHeaderMenu(grid, e)') ||
      !compactSource.includes('OpenHeaderMenuFromKeyboard') ||
      !compactSource.includes('PopulateMoreColumnItems') ||
      !compactSource.includes('allowHideAll: true') ||
      !compactSource.includes('ColumnVisibilityChanged') ||
      !compactSource.includes('ApplyHiddenColumns') ||
      !compactSource.includes('HiddenColumns') ||
      !compactSettingsSource.includes('public string HiddenCompactColumns') ||
      !mainSource.includes('SaveCompactHiddenColumns') ||
      !mainSource.includes('CompactView.ApplyHiddenColumns') ||
      !compactSource.includes('HeaderContextMenu.IsMenuGesture') ||
      !diskHeaderMenu.includes('SortStateText') ||
      !diskHeaderMenu.includes('DiskSortState') ||
      !diskSortHeader.includes('SetSortState') ||
      !diskSortHeader.includes('SortMode') ||
      !diskSortHeader.includes('HotkeyToolTipContent.WithShortcut') ||
      !headerContextMenu.includes('IsMenuGesture') ||
      !headerContextMenu.includes('TryNavigate') ||
      !headerContextMenu.includes('MoveFocus') ||
      !keyboardSource.includes('HeaderContextMenu.TryNavigateFocusedHeader(grid, e,') ||
      !compactSource.includes('HeaderContextMenu.TryNavigate') ||
      !compactSource.includes('FreezeFlexibleColumns') ||
      !compactSource.includes('HeaderGripper_DragStarted') ||
      !compactLayout.includes('ScrollViewer.HorizontalScrollBarVisibility="Auto"') ||
      !mainSource.includes('HeaderContextMenu.TryNavigate') ||
      !shortcutSheet.includes('header-navigate') ||
      !headerContextMenu.includes('focusFirstItem') ||
      !columnVisibilityMenu.includes('allowHideAll') ||
      !columnVisibilityMenu.includes('StaysOpenOnClick') ||
      !shortcutConstants.includes('DiskHeaderMenu = "Alt+H"') ||
      !shortcutSheet.includes('disk-header-menu') ||
      !largeGraph.includes('HoverTooltipDelay') ||
      !largeGraph.includes('_showHoverTooltip') ||
      !largeGraph.includes('HandleHoverMove') ||
      !largeGraph.includes('ClearHover') ||
      !largeGraph.includes('plot.Contains(position)') ||
      !tooltipSource.includes('ShowDelayMs = 300') ||
      !tooltipSource.includes('ToolTipDismissal.InstallGlobalHandler') ||
      !tooltipDismissal.includes('ToolTip.OpenedEvent') ||
      !tooltipDismissal.includes('PlacementTarget is not UIElement owner') ||
      !tooltipDismissal.includes('owner.MouseLeave += _leaveHandler') ||
      !tooltipDismissal.includes('_toolTip.IsOpen = false') ||
      !appStartupSource.includes('ToolTipDismissal.InstallGlobalHandler()') ||
      !fullLayout.includes('ToolTipService.InitialShowDelay="300"') ||
      !fullLayout.includes('ToolTipService.BetweenShowDelay="300"') ||
      !windowModePlacement.includes('centerX - width / 2') ||
      !windowModePlacement.includes('centerY - height / 2')) {
    console.error('SMOKE FAIL CyberManager - disk sort header state, keyboard menu, column visibility, graph hover or centred transition missing');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager disk sort header state, keyboard menu, column visibility and graph hover');
  const overview = fs.readFileSync('src/CyberManager.UI/Controls/HardwareOverview.cs', 'utf8');
  if (!overview.includes('HardwareOverview : Button') ||
      !fullLayout.includes('VerticalAlignment="Center" Click="SystemInfo_Click"') ||
      !mainSource.includes('if (sender == ProcessHardwareOverview) sub = "Summary"') ||
      !mainSource.includes('ProcessHardwareOverview.UpdateStorage(snapshot.TotalCapacityBytes)') ||
      !mainSource.includes('CategoryChipSizing.ReserveCountWidth(CategoryBgRadio')) {
    console.error('SMOKE FAIL CyberManager - hardware overview navigation, stable filters and cached storage must stay connected');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager interactive hardware overview and stable filters');
  const gpuSampling = fs.readFileSync('src/CyberManager.UI/MainWindow.Gpu.cs', 'utf8');
  const gpuPreferences = fs.readFileSync('src/CyberManager.Common/Settings/AppSettings.cs', 'utf8');
  if (!gpuSampling.includes('Task.Run(() => collector.Sample(identities, includeAdapters))') ||
      !gpuSampling.includes('Interlocked.Exchange(ref _gpuInFlight, 1)') ||
      !gpuSampling.includes('CurrentTab == MainTab.Processes') ||
      !gpuSampling.includes('SamplingWidgetGpu') ||
      !gpuSampling.includes('_metricsWidget?.UpdateGpuMetrics') ||
      !gpuSampling.includes('_gpuTimer.Stop()') ||
      !mainSource.includes('StopGpuSampling()') ||
      !mainSource.includes('App.Settings.ShowGpuPercentColumn = column.Visibility == Visibility.Visible') ||
      !mainSource.includes('App.Settings.ShowGpuEngineColumn = column.Visibility == Visibility.Visible') ||
      !gpuPreferences.includes('public bool ShowGpuPercentColumn { get; set; }') ||
      !gpuPreferences.includes('public bool ShowGpuEngineColumn { get; set; }') ||
      !gpuPreferences.includes('public bool WidgetShowGpu { get; set; }')) {
    console.error('SMOKE FAIL CyberManager - optional GPU columns and widget meter must default off, persist independently and share background sampling');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager optional GPU column preferences and sampling lifecycle');
  const performanceSource = fs.readFileSync('src/CyberManager.UI/Views/PerformanceView.xaml.cs', 'utf8');
  if (!gpuSampling.includes('CurrentTab == MainTab.Performance && PerformanceTabContent.IsGpuSummaryActive') ||
      !mainSource.includes('PerformanceTabContent.GpuSummaryActivityChanged += UpdateGpuSamplingState') ||
      !performanceSource.includes('IsGpuSummaryActive => _isActive && TabSummary.IsChecked == true') ||
      !performanceSource.includes('GpuSummaryActivityChanged?.Invoke()')) {
    console.error('SMOKE FAIL CyberManager - GPU summary must share the collector and sample only while visible');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager visible GPU summary sampling');
  const gpuCollector = fs.readFileSync('src/CyberManager.Core/Engine/GpuMetricsCollector.cs', 'utf8');
  const gpuNative = fs.readFileSync('src/CyberManager.Core/Engine/NativeGpuCounterSource.cs', 'utf8');
  if (!gpuCollector.includes('_source.ConfigureMemory(includeAdapters)') ||
      !gpuNative.includes('if (!enabled) RemoveMemoryCounter()') ||
      !gpuNative.includes('GPU Adapter Memory(*)') || !gpuNative.includes('PdhRemoveCounter')) {
    console.error('SMOKE FAIL CyberManager - dedicated VRAM usage must follow summary visibility and release its native counter');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager summary-scoped dedicated VRAM usage');
  const compactLayoutSource = fs.readFileSync('src/CyberManager.UI/Controls/CompactProcessView.xaml.cs', 'utf8');
  if (!mainSource.includes('(_isCompactMode || CurrentTab == MainTab.Processes)') ||
      !compactLayoutSource.includes('if (!IsLoaded || !IsVisible || _listFitQueued) return;')) {
    console.error('SMOKE FAIL CyberManager - hidden process views must avoid list collection and repeated compact layout work');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager process-view refresh gating and compact layout coalescing');
  const processLoaderLifecycle = fs.readFileSync('src/CyberManager.UI/Controls/ProcessLoaderOverlay.xaml.cs', 'utf8');
  const processLoaderMarkup = fs.readFileSync('src/CyberManager.UI/Controls/ProcessLoaderOverlay.xaml', 'utf8');
  if (!processLoaderLifecycle.includes('_animation.Remove(this)') ||
      !processLoaderLifecycle.includes('IsLoaded && IsVisible && SystemParameters.ClientAreaAnimation') ||
      !processLoaderLifecycle.includes('WindowState: not WindowState.Minimized') ||
      processLoaderMarkup.includes('EventTrigger RoutedEvent="Loaded"')) {
    console.error('SMOKE FAIL CyberManager - hidden loading overlays must release their animation clocks');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager visible-only loading animations');
  const mainComposition = fs.readFileSync('src/CyberManager.UI/Services/MainWindowComposition.cs', 'utf8');
  const compositionXaml = fs.readFileSync('src/CyberManager.UI/MainWindow.xaml', 'utf8');
  const dpiManifest = fs.readFileSync('src/CyberManager.UI/app.manifest', 'utf8');
  const uiProject = fs.readFileSync('src/CyberManager.UI/CyberManager.UI.csproj', 'utf8');
  const chromeLifecycle = fs.readFileSync('src/CyberManager.UI/Services/WindowChrome.cs', 'utf8');
  if (!mainSource.includes('MainWindowComposition.Apply(this)') ||
      !mainComposition.includes('CM_OPAQUE_MAIN_WINDOW') ||
      !compositionXaml.includes('AllowsTransparency="False"') ||
      !dpiManifest.includes('>PerMonitorV2</dpiAwareness>') ||
      !uiProject.includes('<ApplicationManifest>app.manifest</ApplicationManifest>') ||
      !mainSource.includes('DpiChanged += MainWindow_DpiChanged') ||
      !chromeLifecycle.includes('w.DpiChanged +=')) {
    console.error('SMOKE FAIL CyberManager - opaque composition needs an effective per-monitor DPI manifest and corner updates');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager default opaque composition and per-monitor DPI');
  const onboardingSurface = fs.readFileSync('src/CyberManager.UI/Dialogs/OnboardingWindow.xaml', 'utf8');
  const onboardingHost = fs.readFileSync('src/CyberManager.UI/Dialogs/OnboardingWindow.xaml.cs', 'utf8');
  if (onboardingHost.includes('CyberManagerWindowChrome.Apply(this') ||
      onboardingSurface.includes('DropShadowEffect') || !onboardingSurface.includes('<Grid.Clip>')) {
    console.error('SMOKE FAIL CyberManager - onboarding must use one rounded surface without native chrome or a second shadow');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager onboarding surface and rounded content clip');
  if (!onboardingSurface.includes('SizeToContent="Manual"') ||
      !onboardingSurface.includes('x:Name="StepBodyScrollViewer"') ||
      !onboardingSurface.includes('x:Name="LanguageCardsHost" Orientation="Horizontal"') ||
      !onboardingSurface.includes('Width="152"') ||
      onboardingSurface.includes('CornerRadius="999"')) {
    console.error('SMOKE FAIL CyberManager - onboarding needs a stable footer, single-row language names and readable step indicators');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager stable onboarding footer, single-row languages and step indicators');
  if (!mainSource.includes('ApplyTransitionBounds(compact, transitionBounds, transitionArea)') ||
      !mainSource.includes('CompactView.MaximizeRequested += Maximize_Click') ||
      !compactSearch.includes('MaximizeRequested?.Invoke(this, e)')) {
    console.error('SMOKE FAIL CyberManager - changing modes must keep the current monitor and titlebar double clicks must maximize');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager current-monitor mode changes and titlebar maximize');
  const notificationNavigation = fs.readFileSync('src/CyberManager.UI/Helpers/WindowsNotificationArea.cs', 'utf8');
  if (!notificationNavigation.includes('TryRevealTrayIconSection') ||
      !notificationNavigation.includes('ExpandCollapseState.Collapsed') ||
      !notificationNavigation.includes('ScrollItemPattern.Pattern')) {
    console.error('SMOKE FAIL CyberManager - tray settings navigation must reveal the Windows 11 section without changing pin switches');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager Windows tray-section navigation');

  // The startup tab must not read the registry on the UI thread: Activate hands the
  // collection to a background task, and the synchronous form must stay gone.
  const startupCs = path.resolve('src/CyberManager.UI/Views/StartupView.xaml.cs');
  const startupSource = fs.existsSync(startupCs) ? fs.readFileSync(startupCs, 'utf8') : '';
  if (!startupSource.includes('Task.Run(_collectStartupApps)') ||
      startupSource.includes('_entries = _collectStartupApps();')) {
    console.error('SMOKE FAIL CyberManager - StartupView does not collect startup apps in the background');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager startup tab background loading');
  const startupMarkup = fs.readFileSync('src/CyberManager.UI/Views/StartupView.xaml', 'utf8');
  if (!startupMarkup.includes('SelectionChanged="StateFilter_SelectionChanged"') ||
      !startupSource.includes('row.Matches(query, filter)') ||
      !startupMarkup.includes('ToolTip="{Binding Status}"') ||
      !startupMarkup.includes('AutomationProperties.Name="{Binding ToggleAutomationName}"') ||
      !startupMarkup.includes('Click="StartupToggleSwitch_Click"')) {
    console.error('SMOKE FAIL CyberManager - startup filters and accessible confirmed switches must stay wired');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager startup filters and accessible row switches');
  const startupMenuSource = fs.readFileSync('src/CyberManager.UI/Views/StartupView.ContextMenu.cs', 'utf8');
  if (!mainSource.includes('StartupTabContent.FilterPreferenceChanged') ||
      !mainSource.includes('StartupTabContent.RestoreFilterPreference(App.Settings.StartupFilter)') ||
      !startupMarkup.includes('ContextMenuOpening="StartupGrid_ContextMenuOpening"') ||
      !startupMenuSource.includes('Task.Run(() => _fileActions.ResolveTarget(row.Entry))') ||
      !startupMenuSource.includes('ReferenceEquals(row, SelectedEntry)')) {
    console.error('SMOKE FAIL CyberManager - startup filter persistence and background context targets must stay wired');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager remembered startup filter and row context targets');
  const servicesView = fs.readFileSync('src/CyberManager.UI/Views/ServicesView.xaml.cs', 'utf8');
  const servicesActions = fs.readFileSync('src/CyberManager.Core/Services/ServiceActionController.cs', 'utf8');
  if (!servicesView.includes('TimeSpan.FromSeconds(2)') ||
      !servicesView.includes('WindowState != WindowState.Minimized') ||
      !servicesView.includes('IsVisible && _owner?.IsVisible == true') ||
      !servicesView.includes('Task.Run(_source.Collect)') ||
      !mainSource.includes('ServicesTabContent.Shutdown()') ||
      !mainSource.includes('ServicesTabContent.Visibility = Visibility.Collapsed')) {
    console.error('SMOKE FAIL CyberManager - services polling must stay background, visible-only and stop on shutdown');
    process.exit(1);
  }
  if ((servicesView.match(/cancelText: Strings.T\("Cancel"\)/g) ?? []).length !== 2 ||
      (servicesView.match(/ModalBackdrop\.ShowModal\(/g) ?? []).length !== 2 ||
      servicesView.includes('.ShowDialog()') ||
      !servicesActions.includes('ServiceDependentsException') ||
      !servicesActions.includes('Verb = "runas"') ||
      !servicesActions.includes('WaitAsync(name, ServiceState.Stopped') ||
      servicesActions.includes('.Stop(')) {
    console.error('SMOKE FAIL CyberManager - service actions must wait, enforce permissions and never cascade stops');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager visible-only services and confirmed non-cascading actions');
  // Runtime language switches must reach both text mechanisms: XAML bindings against
  // Loc and the values assigned from code-behind.
  const locSource = fs.readFileSync('src/CyberManager.UI/Localization/Loc.cs', 'utf8');
  const stringsSource = fs.readFileSync('src/CyberManager.Common/I18n/Strings.cs', 'utf8');
  if (!stringsSource.includes('LanguageChanged?.Invoke()') ||
      !locSource.includes('Strings.LanguageChanged += OnLanguageChanged')) {
    console.error('SMOKE FAIL CyberManager - XAML text bindings must refresh when the language changes');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager runtime language refresh');
  for (const action of ['enable', 'disable', 'undo', 'remove', 'undo-removal']) {
    if (!startupSource.includes(`"startup.${action}"`)) {
      console.error(`SMOKE FAIL CyberManager - startup ${action} needs its own confirmation preference`);
      process.exit(1);
    }
  }
  const preferencesView = fs.readFileSync('src/CyberManager.UI/Views/SettingsView.xaml.cs', 'utf8');
  const preferencesLayout = fs.readFileSync('src/CyberManager.UI/Views/SettingsView.xaml', 'utf8');
  if (!preferencesView.includes('ConfirmationPreferences.LoadPreferences(App.Settings)') ||
      !preferencesView.includes('ConfirmationPreferences.PreferencesChanged += (_, _) => SaveAndNotify()') ||
      !preferencesLayout.includes('controls:ConfirmationPreferencesControl') ||
      !preferencesLayout.includes('Binding OnlyOmitted, ElementName=ConfirmationPreferences') ||
      !preferencesLayout.includes('Binding HasVisibleRows, ElementName=ConfirmationPreferences')) {
    console.error('SMOKE FAIL CyberManager - confirmation preferences must load and persist from Settings');
    process.exit(1);
  }
  const removalSource = fs.readFileSync('src/CyberManager.Core/Engine/StartupRemovalController.cs', 'utf8');
  if (!startupSource.includes('Strings.T("StartupRemoveConfirm", row.Name)') ||
      !startupSource.includes('_removals.Remove(row.Entry)') ||
      !startupSource.includes('_removals.UndoRemoval(removal.Id)') ||
      !startupSource.includes('Strings.T("StartupUndoRemovalConfirm", removal.Name)') ||
      !removalSource.includes('stream.Flush(flushToDisk: true)') ||
      !removalSource.includes('StartupAppsCollector.FindMissingTarget(command)') ||
      !removalSource.includes('StartupRemoveUndoConflict')) {
    console.error('SMOKE FAIL CyberManager - startup removal needs confirmation, a durable backup and conflict-safe undo');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager startup removal and undo');
  // A slow asynchronous termination must not turn back into a live row after a timeout.
  if (!mainSource.includes('_terminatedProcesses.Mark(exiting)') ||
      !mainSource.includes('_terminatedProcesses.FilterSnapshot(data)') ||
      mainSource.includes('_terminatedPids')) {
    console.error('SMOKE FAIL CyberManager - successful terminations must be filtered by process identity');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager pending process termination');
  const selfActionSource = fs.readFileSync('src/CyberManager.Core/Engine/ProcessActions.cs', 'utf8');
  if ((selfActionSource.match(/if \(pid == Environment\.ProcessId\) return SelfActionUnavailable\(\);/g) ?? []).length !== 6 ||
      !mainSource.includes('ContextExitSelfItem.Visibility = isSelf ? Visibility.Visible : Visibility.Collapsed') ||
      !mainSource.includes('!selection.Any(ProcessCommandPolicy.BlocksAction)')) {
    console.error('SMOKE FAIL CyberManager - own-process lifecycle actions must be guarded and expose normal app exit');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager own-process lifecycle policy');

  // The tray widget row is an inline switch (Tag="SwitchRow"), not a plain checkable item.
  // Losing either half leaves a menu row that silently drops back to a check glyph or a row
  // marked with a tag no template trigger honours.
  const trayCs = path.resolve('src/CyberManager.UI/Services/TrayIconService.cs');
  const mainWindow = path.resolve('src/CyberManager.UI/MainWindow.xaml');
  const tagsCs = path.resolve('src/CyberManager.UI/MenuRowTags.cs');
  const appXaml = path.resolve('src/CyberManager.UI/App.xaml');
  const traySource = fs.readFileSync(trayCs, 'utf8');
  const mainXamlSource = fs.readFileSync(mainWindow, 'utf8');
  const tagsSource = fs.readFileSync(tagsCs, 'utf8');
  const appXamlSource = fs.readFileSync(appXaml, 'utf8');
  const widgetStart = traySource.indexOf('// 5. Floating Widget');
  const widgetBlock = widgetStart >= 0 ? traySource.slice(widgetStart, widgetStart + 900) : '';
  if (!widgetBlock.includes('Tag = MenuRowTags.SwitchRow')) {
    console.error('SMOKE FAIL CyberManager - floating widget tray row lost its SwitchRow tag');
    process.exit(1);
  }
  if (!tagsSource.includes('public const string SwitchRow = "SwitchRow"')) {
    console.error('SMOKE FAIL CyberManager - MenuRowTags no longer defines SwitchRow');
    process.exit(1);
  }
  // The metrics card menus carry the same row, so all four widget toggles read the same.
  const switchRows = (mainXamlSource.match(/Tag="SwitchRow"/g) ?? []).length;
  if (switchRows !== 3) {
    console.error(`SMOKE FAIL CyberManager - expected 3 SwitchRow entries in MainWindow.xaml, found ${switchRows}`);
    process.exit(1);
  }
  if (!appXamlSource.includes('x:Name="InlineToggle"') || !appXamlSource.includes('<Trigger Property="Tag" Value="SwitchRow">')) {
    console.error('SMOKE FAIL CyberManager - menu template no longer maps SwitchRow to the inline switch');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager tray widget switch row');

  // The tray menu opens at the pointer through WPF's own placement, anchored to a hidden window
  // on the monitor under the cursor so WPF builds the popup at that monitor's DPI. Converting
  // GetCursorPos device pixels with the owner window's DPI misplaces it when the window and the
  // notification area sit on monitors with different scaling, so that conversion must not return.
  const trayMenuStart = traySource.indexOf('private void ShowContextMenu()');
  const trayMenuBlock = trayMenuStart >= 0 ? traySource.slice(trayMenuStart, trayMenuStart + 1900) : '';
  if (
    !trayMenuBlock.includes('AttachPlacementAnchor()') ||
    !trayMenuBlock.includes('PlacementMode.AbsolutePoint') ||
    !trayMenuBlock.includes('anchor.ToAnchorUnits(cursor.X)') ||
    !trayMenuBlock.includes('PlacementMode.MousePoint') ||
    trayMenuBlock.includes('TransformFromDevice')
  ) {
    console.error('SMOKE FAIL CyberManager - the tray menu must open at the pointer without manual DPI conversion');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager tray menu pointer placement');

  // Suite tray Help submenu standard (SUITE-TRAY-HELP.md): fixed order, separator groups,
  // names and destinations for the tray Help submenu and the More menu.
  const trayHelpOrder = [...traySource.matchAll(/^\s*_helpMenuItem\.Items\.Add\((.+)\);/gm)]
    .map(match => match[1].trim());
  const expectedTrayHelpOrder = [
    '_subShortcutsItem',
    '_subDocsItem',
    '_subFaqItem',
    '_subChangelogItem',
    '_subReportIssueItem',
    '_subCopyDiagnosticsItem',
    'new Separator { Style = sepStyle }',
    '_starItem',
    '_subWebsiteItem',
    '_subDonateItem',
    'new Separator { Style = sepStyle }',
    '_subTrayPinItem',
    'new Separator { Style = sepStyle }',
    '_subCheckUpdateItem',
    '_subAboutItem',
  ];
  if (JSON.stringify(trayHelpOrder) !== JSON.stringify(expectedTrayHelpOrder)) {
    console.error(`SMOKE FAIL CyberManager - tray Help submenu order drifted: ${trayHelpOrder.join(', ')}`);
    process.exit(1);
  }
  const trayHelpFragments = [
    '_subDocsItem.Header = Strings.T("OnlineDocs")',
    '_subFaqItem.Header = Strings.T("Faq")',
    '_subChangelogItem.Header = Strings.T("Changelog")',
    '_subReportIssueItem.Header = Strings.T("ReportIssue")',
    '_subCopyDiagnosticsItem.Header = Strings.T("DiagnosticInfo")',
    '_subWebsiteItem.Header = Strings.T("Website")',
    '_subTrayPinItem.Header = Strings.T("TrayMenuPinTip")',
    '_subCheckUpdateItem.Header = Strings.T("CheckForUpdates")',
    '_subAboutItem.Header = Strings.T("AboutCyberManager")',
    '_subChangelogItem.Click += (_, _) => OpenUrl("https://github.com/CyberGems/CyberManager/blob/main/CHANGELOG.md");',
    '_subReportIssueItem.Click += (_, _) => OpenUrl("https://github.com/CyberGems/CyberManager/issues");',
    '_subCopyDiagnosticsItem.Click += (_, _) => DiagnosticReport.TryCopy(_ownerWindow);',
  ];
  if (!trayHelpFragments.every(fragment => traySource.includes(fragment))) {
    console.error('SMOKE FAIL CyberManager - tray Help submenu labels or destinations drifted');
    process.exit(1);
  }
  const websiteItemStart = traySource.indexOf('_subWebsiteItem = new MenuItem');
  const websiteItemBlock = websiteItemStart >= 0 ? traySource.slice(websiteItemStart, websiteItemStart + 400) : '';
  if (!websiteItemBlock.includes('CreatePathIcon("M 6 3 H 18 L 22 9 L 12 21 L 2 9 Z M 2 9 H 22 M 10 3 L 8 9 L 12 21 L 16 9 L 14 3")')) {
    console.error('SMOKE FAIL CyberManager - the website Help row must use the suite diamond icon');
    process.exit(1);
  }
  const moreStarIndex = mainXamlSource.indexOf('x:Name="MoreStarItem"');
  const moreHelpIndex = mainXamlSource.indexOf('x:Name="MoreHelpItem"');
  if (moreStarIndex === -1 || moreHelpIndex === -1 || moreStarIndex < moreHelpIndex) {
    console.error('SMOKE FAIL CyberManager - Star on GitHub must stay inside the More Help submenu, not at the top level');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager tray Help submenu standard');

  // About must leave the current tab and compact mode intact. Both navigation routes
  // intercept the legacy enum value before changing either state, then open one modal.
  const shellSource = fs.readFileSync('src/CyberManager.UI/MainWindow.xaml.cs', 'utf8');
  const aboutSource = fs.readFileSync('src/CyberManager.UI/MainWindow.About.cs', 'utf8');
  const aboutView = fs.readFileSync('src/CyberManager.UI/Views/AboutView.xaml.cs', 'utf8');
  const aboutRoutes = shellSource.match(/if \(tab == MainTab\.About\)\s*\{\s*ShowAboutDialog\(\);\s*return;/g) ?? [];
  if (aboutRoutes.length !== 2 || mainXamlSource.includes('x:Name="AboutTabContent"') ||
      !aboutSource.includes('dialog.ShowDialog()') || !aboutView.includes('OwnerWindow?.Owner is not MainWindow main')) {
    console.error('SMOKE FAIL CyberManager - About must open a modal and retain its main-window update owner');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager modal About navigation and update owner');
  const updateShell = fs.readFileSync('src/CyberManager.UI/MainWindow.Updates.cs', 'utf8');
  if (!aboutSource.includes('dialog.Activated += (_, _) => _updateNotice?.EnsureAboveAbout()') ||
      !aboutSource.includes('dialog.Loaded +=') ||
      (aboutSource.match(/_updateNotice\?\.EnsureAboveAbout\(\)/g) ?? []).length !== 2 ||
      !updateShell.includes('if (_aboutWindow is { IsVisible: true }) _updateNotice.EnsureAboveAbout()')) {
    console.error('SMOKE FAIL CyberManager - update notices must stay usable above About in both opening orders');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager update notice and About layering');

  // The "Check for updates" rows in the More menu and the tray menu mirror CyberWall: a pending
  // update opens its notice, and otherwise About opens and runs the check in place. A small
  // confirmation dialog that only announced the up-to-date status is not an acceptable surface.
  if (!updateShell.includes('ShowAboutDialog(checkUpdatesNow: true)') ||
      updateShell.includes('ConfirmDialog.Show') ||
      !aboutSource.includes('private void ShowAboutDialog(bool checkUpdatesNow = false)') ||
      !aboutSource.includes('AboutContent.CheckUpdatesNow()') ||
      !aboutView.includes('public void CheckUpdatesNow()')) {
    console.error('SMOKE FAIL CyberManager - the menu update rows must open About and check in place like CyberWall');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager menu update rows open About and check in place');

  // The floating widget exposes the same command surface as its right-click menu through a
  // visible More button, and its compact layout swaps the sparklines for usage rings. Losing
  // either half leaves a widget that only works through an undiscoverable right click, or a
  // menu row that toggles nothing.
  const widgetXaml = path.resolve('src/CyberManager.UI/Dialogs/FloatingMetricsWindow.xaml');
  const widgetCs = path.resolve('src/CyberManager.UI/Dialogs/FloatingMetricsWindow.xaml.cs');
  const ringCs = path.resolve('src/CyberManager.UI/Controls/UsageRingControl.cs');
  if (!fs.existsSync(widgetXaml) || !fs.existsSync(widgetCs) || !fs.existsSync(ringCs)) {
    console.error('SMOKE FAIL CyberManager - missing floating widget or usage ring files');
    process.exit(1);
  }
  const widgetXamlSource = fs.readFileSync(widgetXaml, 'utf8');
  const widgetCsSource = fs.readFileSync(widgetCs, 'utf8');
  if (!widgetXamlSource.includes('x:Name="MoreButton"') || !widgetCsSource.includes('MenuButtonToggle.Toggle(MoreButton, WidgetMenu)')) {
    console.error('SMOKE FAIL CyberManager - the widget lost its More button or its menu toggle');
    process.exit(1);
  }
  if (!widgetXamlSource.includes('x:Name="WidgetCompactItem"') || !widgetXamlSource.includes('x:Name="CpuRing"')) {
    console.error('SMOKE FAIL CyberManager - the widget lost the compact row or its usage ring');
    process.exit(1);
  }
  if (!widgetXamlSource.includes('x:Name="WidgetMetersItem"') ||
      !widgetCsSource.includes('SetWidgetMetricVisible') ||
      !widgetCsSource.includes('EnsureVisibleWidgetMetric')) {
    console.error('SMOKE FAIL CyberManager - the widget lost its per-meter visibility menu or minimum-one guard');
    process.exit(1);
  }
  if (!widgetXamlSource.includes('x:Name="GpuMetricButton"') ||
      !widgetXamlSource.includes('x:Name="GpuRing"') ||
      !widgetXamlSource.includes('x:Name="GpuBarButton"') ||
      !widgetCsSource.includes('ShowsGpu => IsVisible && _settings.WidgetShowGpu') ||
      !widgetCsSource.includes('GpuHistoryCapacity')) {
    console.error('SMOKE FAIL CyberManager - the widget lost its optional GPU meter or history');
    process.exit(1);
  }
  if (!widgetCsSource.includes('ResolveWidgetLayout') || !widgetCsSource.includes('SizeToContent.Manual')) {
    console.error('SMOKE FAIL CyberManager - the widget compact mode is not persisted or cannot resize');
    process.exit(1);
  }
  // The layout is remembered per display, and a double click on the widget body flips it.
  // Losing the monitor key would silently collapse every display back to one shared choice.
  const placementCs = path.resolve('src/CyberManager.UI/Services/MonitorPlacement.cs');
  const settingsCs = path.resolve('src/CyberManager.Common/Settings/AppSettings.cs');
  const placementSource = fs.readFileSync(placementCs, 'utf8');
  const settingsSource = fs.readFileSync(settingsCs, 'utf8');
  if (!placementSource.includes('MONITORINFOEXW') || !placementSource.includes('GetMonitorInfoEx')) {
    console.error('SMOKE FAIL CyberManager - MonitorPlacement lost the monitor device name lookup');
    process.exit(1);
  }
  if (!settingsSource.includes('WidgetCompactByMonitor') || !settingsSource.includes('ResolveWidgetCompactMode')) {
    console.error('SMOKE FAIL CyberManager - the widget layout is no longer stored per display');
    process.exit(1);
  }
  // A screen size fallback lets two identical monitors share a layout, and the fade confirms
  // a layout change without the user hunting for the size difference.
  const flashCs = path.resolve('src/CyberManager.UI/Controls/LayoutChangeFlash.cs');
  if (!settingsSource.includes('WidgetCompactByScreenSize')) {
    console.error('SMOKE FAIL CyberManager - the widget layout lost its screen-size fallback');
    process.exit(1);
  }
  if (!fs.existsSync(flashCs)) {
    console.error('SMOKE FAIL CyberManager - the layout change fade is missing');
    process.exit(1);
  }
  const flashSource = fs.readFileSync(flashCs, 'utf8');
  if (!flashSource.includes('CreateFade')) {
    console.error('SMOKE FAIL CyberManager - the layout change fade lost its animation definition');
    process.exit(1);
  }
  // The caller is what decides whether motion is allowed, so the preference is checked there.
  if (!widgetCsSource.includes('SystemParameters.ClientAreaAnimation')) {
    console.error('SMOKE FAIL CyberManager - the layout change fade no longer respects motion settings');
    process.exit(1);
  }
  if (!widgetCsSource.includes('e.ClickCount == 2') || !widgetCsSource.includes('ToggleCompactMode()')) {
    console.error('SMOKE FAIL CyberManager - a double click no longer switches the widget layout');
    process.exit(1);
  }
  if (!widgetXamlSource.includes('x:Name="MinimalPanel"') || !widgetXamlSource.includes('x:Name="DiskGraph"') || !widgetXamlSource.includes('Brand_MouseLeftButtonDown') || !widgetCsSource.includes('_dismissedByMorePress')) {
    console.error('SMOKE FAIL CyberManager - widget lost its three-metric layout, branding drag, or menu dismissal');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager widget per-display layout and double click');

  // Settings search: one registry-driven filter over the real controls, with the
  // pinned field, live count, empty state, layered Esc and the shortcut-recorder guard.
  const settingsSearchCs = fs.readFileSync('src/CyberManager.Common/Settings/SettingsSearch.cs', 'utf8');
  const settingsSearchXaml = fs.readFileSync('src/CyberManager.UI/Views/SettingsView.xaml', 'utf8');
  const settingsSearchView = fs.readFileSync('src/CyberManager.UI/Views/SettingsView.xaml.cs', 'utf8');
  const settingsSearchConfirmation = fs.readFileSync('src/CyberManager.UI/Controls/ConfirmationPreferencesControl.cs', 'utf8');
  const settingsSearchShortcuts = fs.readFileSync('src/CyberManager.UI/MainWindow.KeyboardShortcuts.cs', 'utf8');
  // Every registry id must have a real ApplySearch branch, and no branch may outlive
  // its registry entry: counting both sides catches an id that only inflates the count.
  const settingsSearchIds = new Set(
    [...settingsSearchCs.matchAll(/\bnew\("([^"]+)"/g)].map(match => match[1]));
  const applySearchStart = settingsSearchView.indexOf('private void ApplySearch()');
  const applySearchEnd = settingsSearchView.indexOf('private void RefreshThemeCards()', applySearchStart);
  const applySearchBody = applySearchStart >= 0 && applySearchEnd > applySearchStart
    ? settingsSearchView.slice(applySearchStart, applySearchEnd)
    : '';
  const applySearchIds = new Set(
    [...applySearchBody.matchAll(/\b[MV]\("([^"]+)"\)/g)].map(match => match[1]));
  const missingApplySearchIds = [...settingsSearchIds].filter(id => !applySearchIds.has(id));
  const unknownApplySearchIds = [...applySearchIds].filter(id => !settingsSearchIds.has(id));
  if (!settingsSearchCs.includes('public static class SettingsSearch') ||
      settingsSearchIds.size === 0 ||
      applySearchIds.size === 0 ||
      missingApplySearchIds.length > 0 ||
      unknownApplySearchIds.length > 0 ||
      !settingsSearchXaml.includes('x:Name="SettingsSearchBox"') ||
      !settingsSearchXaml.includes('x:Name="SettingsSearchClearBtn"') ||
      !settingsSearchXaml.includes('x:Name="SettingsSearchEmptyPanel"') ||
      !settingsSearchXaml.includes('AutomationProperties.LiveSetting="Polite"') ||
      !settingsSearchView.includes('ApplySearch()') ||
      !settingsSearchView.includes('TryHandleEscapeKey') ||
      !settingsSearchView.includes('IsCapturingHotkey') ||
      !settingsSearchView.includes('ConfirmationPreferences.ApplySearch') ||
      !settingsSearchConfirmation.includes('ApplySearch') ||
      !settingsSearchShortcuts.includes('SettingsTabContent.FocusSearch()') ||
      !settingsSearchShortcuts.includes('SettingsTabContent.IsCapturingHotkey') ||
      !shellSource.includes('SettingsTabContent.CloseRequested')) {
    console.error(`SMOKE FAIL CyberManager - settings search wiring, filtering or keyboard contract is incomplete (registry/ApplySearch drift: missing [${missingApplySearchIds.join(', ')}], unknown [${unknownApplySearchIds.join(', ')}])`);
    process.exit(1);
  }
  console.log(`SMOKE PASS CyberManager settings search (${settingsSearchIds.size} registry ids, ${applySearchIds.size} ApplySearch ids)`);

  // Keyboard shortcuts sheet: modeled from the existing shortcut constants and
  // live settings, modal over the shared backdrop, searchable, and reachable
  // from Ctrl+/, the More > Help submenu and the tray Help submenu.
  const sheetModel = fs.readFileSync('src/CyberManager.UI/Controls/KeyboardShortcutsSheet.cs', 'utf8');
  const sheetWindow = fs.readFileSync('src/CyberManager.UI/Dialogs/KeyboardShortcutsWindow.xaml.cs', 'utf8');
  const sheetXaml = fs.readFileSync('src/CyberManager.UI/Dialogs/KeyboardShortcutsWindow.xaml', 'utf8');
  const mainWindowXaml = fs.readFileSync('src/CyberManager.UI/MainWindow.xaml', 'utf8');
  const mainShortcuts = fs.readFileSync('src/CyberManager.UI/MainWindow.Shortcuts.cs', 'utf8');
  const shortcutsTraySource = fs.readFileSync('src/CyberManager.UI/Services/TrayIconService.cs', 'utf8');
  if (!sheetModel.includes('KeyboardShortcuts.About') ||
      !sheetModel.includes('settings.GlobalHotkey') ||
      !sheetModel.includes('internal static IReadOnlyList<KeyboardShortcutGroup> Filter(') ||
      !sheetWindow.includes('ClearSearch(focusField: true)') ||
      !sheetXaml.includes('x:Name="SearchBox"') ||
      !sheetXaml.includes('KeyboardNavigation.TabNavigation="Cycle"') ||
      !sheetXaml.includes('AutomationProperties.AcceleratorKey="Esc"') ||
      !mainWindowXaml.includes('x:Name="MoreShortcutsItem"') ||
      !mainShortcuts.includes('ShowKeyboardShortcutsDialog') ||
      !mainShortcuts.includes('dismissOnOutsideClick: true') ||
      !shortcutsTraySource.includes('_subShortcutsItem') ||
      !fs.readFileSync('src/CyberManager.UI/MainWindow.KeyboardShortcuts.cs', 'utf8').includes('ShowKeyboardShortcutsDialog()')) {
    console.error('SMOKE FAIL CyberManager - keyboard shortcuts sheet wiring, search or entry points are incomplete');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager keyboard shortcuts sheet');

  // Suite search highlight: App.xaml owns the shared SearchField template and every
  // search surface hosts its TextBox inside it; the old per-view Border styles stay gone.
  const compactXaml = fs.readFileSync('src/CyberManager.UI/Controls/CompactProcessView.xaml', 'utf8');
  const servicesXaml = fs.readFileSync('src/CyberManager.UI/Views/ServicesView.xaml', 'utf8');
  const startupXaml = fs.readFileSync('src/CyberManager.UI/Views/StartupView.xaml', 'utf8');
  if (!appXamlSource.includes('<Style TargetType="{x:Type controls:SearchField}">') ||
      !appXamlSource.includes('x:Name="UnderlineTrack"') ||
      !appXamlSource.includes('x:Key="SearchFieldIconStyle"') ||
      !appXamlSource.includes('x:Key="SearchFieldGlyphStyle"') ||
      !mainWindowXaml.includes('<controls:SearchField x:Name="FullSearchBar"') ||
      !compactXaml.includes('<controls:SearchField x:Name="CompactSearchBar"') ||
      !servicesXaml.includes('<controls:SearchField') ||
      !startupXaml.includes('<controls:SearchField') ||
      !settingsSearchXaml.includes('<controls:SearchField x:Name="SettingsSearchField"') ||
      !sheetXaml.includes('<controls:SearchField') ||
      settingsSearchXaml.includes('SettingsSearchFieldStyle') ||
      servicesXaml.includes('ServicesSearchBarStyle') ||
      startupXaml.includes('StartupSearchBarStyle') ||
      compactXaml.includes('Style="{DynamicResource SearchBarStyle}"') ||
      mainWindowXaml.includes('x:Key="SearchBarStyle"')) {
    console.error('SMOKE FAIL CyberManager - search fields must share the App.xaml SearchField template');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager search field pattern (6 surfaces)');

  // Operations-center audit regressions.
  const processProtectionSource = fs.readFileSync('src/CyberManager.Common/Models/ProcessProtection.cs', 'utf8');
  const processPolicySource = fs.readFileSync('src/CyberManager.UI/Services/ProcessCommandPolicy.cs', 'utf8');
  const suspendedTrackerSource = fs.readFileSync('src/CyberManager.UI/Services/SuspendedProcessTracker.cs', 'utf8');
  const gpuSummarySource = fs.readFileSync('src/CyberManager.UI/Views/GpuSummaryView.xaml.cs', 'utf8');
  const closeDialogXaml = fs.readFileSync('src/CyberManager.UI/Dialogs/CloseWindowDialog.xaml', 'utf8');
  const onboardingXamlSource = fs.readFileSync('src/CyberManager.UI/Dialogs/OnboardingWindow.xaml', 'utf8');
  const performanceXaml = fs.readFileSync('src/CyberManager.UI/Views/PerformanceView.xaml', 'utf8');
  const buildProps = fs.readFileSync('Directory.Build.props', 'utf8');
  if (!mainSource.includes('ProcessCommandPolicy.ResolveKillTreeRoots(s)') ||
      !mainSource.includes('ProcessCommandPolicy.ExpandKillTreeResults(s, roots, results)') ||
      !processPolicySource.includes('internal static List<int> ResolveKillTreeRoots(ProcessInfo process)') ||
      !mainSource.includes('if (!_isCompactMode && CurrentTab == MainTab.Settings && SettingsTabContent.IsCapturingHotkey) return;') ||
      !mainSource.includes('_suspendedProcesses.Apply(liveProcesses)') ||
      !mainSource.includes('SetProcessSuspended(') ||
      !suspendedTrackerSource.includes('internal sealed class SuspendedProcessTracker') ||
      !mainSource.includes('StartupTabContent.Visibility = Visibility.Collapsed') ||
      !mainSource.includes('PerformanceTabContent.Deactivate()') ||
      !mainSource.includes('!_isCompactMode && CurrentTab == MainTab.Performance') ||
      !traySource.includes('_onShow?.Invoke()') ||
      !traySource.includes('GetDoubleClickTime()') ||
      traySource.includes('eventCode == WM_LBUTTONUP || eventCode == WM_LBUTTONDBLCLK') ||
      !mainSource.includes('onShow: ShowFromTray') ||
      !settingsSearchView.includes('RestoreFactorySettingsConfirm') ||
      !settingsSearchView.includes('autoStartApplied') ||
      !settingsSearchView.includes('_toastTimer.Stop()') ||
      settingsSearchView.includes('new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) }') ||
      !gpuSummarySource.includes('AdapterRows.ItemsSource = _rows') ||
      gpuSummarySource.includes('AdapterRows.ItemsSource = ready') ||
      !gpuSummarySource.includes('sameAdapters') ||
      !processProtectionSource.includes('"csrss", "lsass", "services", "smss", "wininit"') ||
      !processPolicySource.includes('ProcessProtection.IsProtected(process)') ||
      !processPolicySource.includes('internal static bool BlocksAction(ProcessInfo process)') ||
      (selfActionSource.match(/if \(IsProtectedProcess\(pid\)\) return ProtectedSystemUnavailable\(\);/g) ?? []).length !== 6 ||
      !closeDialogXaml.includes('Title="{Binding [CloseWindowTitle]') ||
      !onboardingXamlSource.includes('Title="{Binding [OnboardingTitle]') ||
      !performanceXaml.includes('Title="{Binding [Cpu]') ||
      !performanceXaml.includes('Title="{Binding [Ram]') ||
      performanceXaml.includes('Title="CPU %"') ||
      !buildProps.includes('<TreatWarningsAsErrors>true</TreatWarningsAsErrors>')) {
    console.error('SMOKE FAIL CyberManager - operations-center audit regressions');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager operations-center audit regressions');

  // Audit follow-ups: process grouping directory boundaries, stale service errors,
  // exit-time cleanup without settings, and the compact wordmark shown only when it fits.
  const appSource = fs.readFileSync('src/CyberManager.UI/App.xaml.cs', 'utf8');
  const processListVmSource = fs.readFileSync('src/CyberManager.UI/ViewModels/ProcessListViewModel.cs', 'utf8');
  if (!appSource.includes('CleanupOnExit(Settings, SingleInstance)') ||
      !appSource.includes('singleInstance?.Dispose()') ||
      !processListVmSource.includes('parentDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)') ||
      !servicesView.includes('var recovered = _loadFailed;') ||
      !servicesView.includes('if (recovered) StatusText.Text = string.Empty;') ||
      !compactLayout.includes('x:Name="CompactBrandTitle"') ||
      !compactLayout.includes('TextTrimming="None"') ||
      !compactLayoutSource.includes('SetBrandTitleVisible(ShouldShowBrandTitle(barWidth));') ||
      !compactLayoutSource.includes('CompactBrandTitle.Visibility = visible ? Visibility.Visible : Visibility.Collapsed')) {
    console.error('SMOKE FAIL CyberManager - audit follow-ups or compact wordmark wiring missing');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager audit follow-ups and compact wordmark');

  // Compact mode shows the machine-wide CPU, RAM and disk totals under their column labels,
  // with the disk lamp beside DISK, so the title bar and footer carry no metric pills.
  const compactTitlebar = compactLayout.slice(compactLayout.indexOf('x:Name="CompactTitleBar"'), compactLayout.indexOf('x:Name="CompactActionBar"'));
  const compactFooterStart = compactLayout.indexOf('x:Name="CompactFooter"');
  const compactFooter = compactLayout.slice(compactFooterStart);
  if (!compactLayout.includes('x:Name="CpuHeader"') || !compactLayout.includes('x:Name="RamHeader"') ||
      !compactLayout.includes('x:Name="DiskHeader"') ||
      !compactLayout.includes('controls:MetricHeaderContent') || !compactLayout.includes('ColumnHeaderHeight="36"') ||
      !compactLayoutSource.includes('CpuHeader.Total = $"{cpuPercent:F1}%";') ||
      !compactLayoutSource.includes('RamHeader.Total = $"{ramPercent:F1}%";') ||
      !compactLayoutSource.includes('DiskHeader.Total =') ||
      !compactLayoutSource.includes('allowHideAll: true') ||
      !compactLayoutSource.includes('PopulateMoreColumnItems') ||
      compactLayout.includes('CompactCpuMetricHost') || compactLayout.includes('CompactRamMetricHost') ||
      compactFooterStart < 0 || compactFooter.includes('DiskMetricChip') ||
      compactTitlebar.includes('DiskMetricChip') || compactTitlebar.includes('CompactMetricsPanel')) {
    console.error('SMOKE FAIL CyberManager - compact header totals, disk header or pinned total columns missing');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager compact header totals and disk header');

  // Startup repair and settings validation audit fixes: opted-in autostart is restored
  // without prompting, both registrations are cleaned independently and unknown
  // persisted enums fall back instead of crashing ThemeManager at startup.
  const startupManagerSource = fs.readFileSync('src/CyberManager.UI/Services/StartupManager.cs', 'utf8');
  const appSettingsSource = fs.readFileSync('src/CyberManager.Common/Settings/AppSettings.cs', 'utf8');
  if (!startupManagerSource.includes('RepairAndReconcile(AppSettings settings)') ||
      !startupManagerSource.includes('EnsureAutoStart(enable: true)') ||
      !startupManagerSource.includes('DeleteScheduledTaskAndRunEntry') ||
      !startupManagerSource.includes('WaitForExitOrKill') ||
      !appSource.includes('StartupManager.RepairAndReconcile(Settings)') ||
      !appSettingsSource.includes('if (!Enum.IsDefined(Theme)) Theme = AppTheme.CyberManager;') ||
      !appSettingsSource.includes('if (!Enum.IsDefined(CategoryFilter)) CategoryFilter = ProcessCategoryFilter.All;') ||
      startupManagerSource.includes('DeleteScheduledTask(requestElevation) && DeleteRunEntry()')) {
    console.error('SMOKE FAIL CyberManager - startup repair or settings normalization guard missing');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager startup repair and settings normalization');

  // Hotkeys and onboarding: the onboarding tip names the real compact shortcut, a failed
  // widget registration surfaces the existing status, and captures require two modifiers.
  const mainWindowSource = fs.readFileSync('src/CyberManager.UI/MainWindow.xaml.cs', 'utf8');
  const hotkeyServiceSource = fs.readFileSync('src/CyberManager.UI/Services/GlobalHotkeyService.cs', 'utf8');
  const localeFiles = fs.readdirSync('src/CyberManager.Common/I18n/Locales').filter(file => file.endsWith('.json'));
  if (localeFiles.length !== 6 ||
      localeFiles.some(file => fs.readFileSync(path.join('src/CyberManager.Common/I18n/Locales', file), 'utf8').includes('Ctrl+M')) ||
      !mainWindowSource.includes('if (!_hotkeyService.Register(this, GlobalHotkeyService.WidgetHotkeyId, App.Settings.WidgetHotkey))') ||
      !hotkeyServiceSource.includes('HasRequiredModifiers(string? hotkey)') ||
      !settingsSearchView.includes('HasRequiredModifiers(candidate)') ||
      !settingsSearchView.includes('GlobalHotkeyNeedsTwoModifiers')) {
    console.error('SMOKE FAIL CyberManager - hotkey capture, widget failure status or onboarding shortcut is incomplete');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager hotkey capture and onboarding shortcut');
}

execFileSync(process.execPath, ['scripts/check-github-star.mjs'], { stdio: 'inherit' });
execFileSync(process.execPath, ['--test', 'scripts/keyboard-inventory.checks.mjs'], { stdio: 'inherit' });
// Update verification: the digest is mandatory. A release without one must
// not be offered, and the download must not fall back to an Authenticode
// check that no CyberManager build carries.
const updateService = fs.readFileSync('src/CyberManager.UI/Services/UpdateService.cs', 'utf8');
const processCommandsSource = fs.readFileSync('src/CyberManager.UI/MainWindow.ProcessCommands.cs', 'utf8');
if (updateService.includes('CreateFromSignedFile') ||
    !updateService.includes('isAvailable = newerVersion && downloadUrl != null && IsSha256(sha256)') ||
    !updateService.includes('Timeout = Timeout.InfiniteTimeSpan') ||
    !updateService.includes('DownloadAssetAsync(DownloadHttp') ||
    !updateService.includes('psi.ArgumentList.Add') ||
    processCommandsSource.includes('Process.Start("explorer.exe"') ||
    !processCommandsSource.includes('startInfo.ArgumentList.Add(s.ExePath)')) {
  console.error('SMOKE FAIL CyberManager updater must require the asset digest, keep an unbounded download client and pass arguments safely');
  process.exit(1);
}
console.log('SMOKE PASS CyberManager updater requires the asset digest, uses an unbounded download client and safe arguments');

// The keyboard smoke exe is WPF: it only builds and runs on Windows (the
// Linux smoke job would fail NETSDK1100). CI covers it in the Windows
// desktop-e2e job (.github/workflows/smoke.yml).
if (process.platform === 'win32') {
  execFileSync('dotnet', ['run', '--project', 'tests/CyberManager.Keyboard.Smoke/CyberManager.Keyboard.Smoke.csproj'], { stdio: 'inherit' });
} else {
  console.log('Skipping CyberManager keyboard smoke exe (WPF requires Windows).');
}

  // Resource notification facelift: branded header, icon, theme-aware cards and structured alerts.
  const alertCardXaml = fs.readFileSync('src/CyberManager.UI/Controls/ResourceAlertCard.xaml', 'utf8');
  const alertCardSource = fs.readFileSync('src/CyberManager.UI/Controls/ResourceAlertCard.xaml.cs', 'utf8');
  const alertViewXaml = fs.readFileSync('src/CyberManager.UI/Controls/ResourceAlertNotificationView.xaml', 'utf8');
  const alertViewSource = fs.readFileSync('src/CyberManager.UI/Controls/ResourceAlertNotificationView.xaml.cs', 'utf8');
  const alertSource = fs.readFileSync('src/CyberManager.UI/MainWindow.Alerts.cs', 'utf8');
  const alertPresenterSource = fs.readFileSync('src/CyberManager.UI/Controls/ResourceAlertPresenter.cs', 'utf8');
  const alertCaptureSource = fs.readFileSync('scripts/capture-shots/Program.cs', 'utf8');
  const enLocale = fs.readFileSync('src/CyberManager.Common/I18n/Locales/en.json', 'utf8');
  if (!alertCardXaml.includes('x:Name="IconGlyph"') ||
      !alertCardXaml.includes('x:Name="ActionText"') ||
      !alertCardSource.includes('ResourceAlertKind.Cpu') ||
      !alertCardSource.includes('CpuFillBrush') ||
      !alertCardSource.includes('FromCaption') ||
      !alertViewXaml.includes('x:Name="BrandTile"') ||
      !alertViewXaml.includes('x:Name="BrandIcon"') ||
      !alertViewXaml.includes('Text="CyberManager"') ||
      !alertViewXaml.includes('x:Name="SubtitleText"') ||
      !alertViewXaml.includes('x:Name="AlertCards"') ||
      !alertCardXaml.includes('FontSize="15.5"') ||
      !alertViewSource.includes('AppIconHelper.CreateManagerImageSource(64)') ||
      !alertViewSource.includes('DismissRequested') ||
      !alertPresenterSource.includes('ResourceAlertNotificationView') ||
      !alertPresenterSource.includes('DefaultDismissDelay = TimeSpan.FromSeconds(10)') ||
      !alertPresenterSource.includes('window.MouseEnter') ||
      !alertPresenterSource.includes('window.MouseLeave') ||
      !alertSource.includes('AlertOpenLocation') ||
      !alertSource.includes('ShowResourceAlerts(List<(string Caption, Action Open)> messages)') ||
      !alertSource.includes('_alertPresenter.Show(messages)') ||
      !alertCaptureSource.includes('GetFieldValue(win, "_alertPresenter")') ||
      !alertCaptureSource.includes('GetFieldValue(presenter, "_dismissTimer")') ||
      !enLocale.includes('"AlertOpenLocation": "Open location"')) {
    console.error('SMOKE FAIL CyberManager - branded resource notification surface missing');
    process.exit(1);
  }
  console.log('SMOKE PASS CyberManager branded resource notifications');
