#Requires -Version 5.1
<#
.SYNOPSIS
    Capture harness for CyberManager (SUITE-CAPTURES).

.DESCRIPTION
    Drives the real debug build and produces the published PNGs for the
    screenshots log: main (Processes), main-light (same session, theme
    switched live), performance, gpu, services, startup, settings, compact,
    widget, tray and shortcuts (keyboard shortcuts sheet).

    Every capture is preceded by a refusal assertion that reads the running
    app through UI Automation (window bounds, grid rows, live CPU/RAM values,
    the active tab's own elements) and throws "Capture assertion failed: ..."
    when the promised content is not there. A bare timeout is never treated as
    success.

    The app runs against a throwaway profile. A debug build reads
    CYBERMANAGER_SETTINGS_DIR (see AppSettings.ApplyCaptureDirectoryFromEnvironment),
    so the seed never touches the user's %LOCALAPPDATA%\CyberManager. The
    profile is removed at the end.

    The capture itself is PrintWindow at per-monitor DPI, taken by a host that
    declares DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2; without that the host
    would report 96 DPI and capture a virtualized, scaled-down window.

    Publishing is a separate step: _Website/scripts/publish-capture.mjs turns
    each PNG into the logged WebP and rewrites the row weight.

.PARAMETER Lang
    Capture language: en or es.

.PARAMETER View
    One or more of: main, main-light, performance, gpu, services, startup, settings,
    compact, widget, tray, shortcuts. Default captures every view the language supports.

.PARAMETER Out
    Output folder for the PNGs and manifest.json.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/capture-shots.ps1 -Lang en -View main,main-light,performance,startup -Out test-results/shots
#>
param(
    [ValidateSet('en', 'es')]
    [string]$Lang = 'en',
    [string[]]$View = @('main', 'main-light', 'performance', 'gpu', 'services', 'startup', 'settings', 'compact', 'widget', 'tray', 'shortcuts'),
    [string]$Out = 'test-results/shots'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @"
using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class NativeCapture {
    [DllImport("user32.dll")] public static extern bool SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint x, uint y, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc callback, IntPtr extra);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int count);
    [DllImport("user32.dll")] public static extern int GetClassName(IntPtr hwnd, StringBuilder text, int count);
    public delegate bool EnumProc(IntPtr hwnd, IntPtr extra);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

    /// <summary>The process's top-level windows other than the main one, in creation order.</summary>
    public static List<IntPtr> ExtraWindows(uint pid, IntPtr main) {
        var found = new List<IntPtr>();
        EnumWindows((hwnd, extra) => {
            uint owner;
            GetWindowThreadProcessId(hwnd, out owner);
            if (owner != pid || hwnd == main || !IsWindowVisible(hwnd)) return true;
            var title = new StringBuilder(256);
            GetWindowText(hwnd, title, 256);
            var cls = new StringBuilder(256);
            GetClassName(hwnd, cls, 256);
            // Names change with locale and the widget no longer shares the main
            // window's title, so identify candidates by the WPF window class and
            // let the caller confirm the widget through its own automation IDs.
            if (cls.ToString().StartsWith("HwndWrapper")) found.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>All top-level windows of a process, including the hidden tray hook window.</summary>
    public static List<IntPtr> AllWindows(uint pid) {
        var found = new List<IntPtr>();
        EnumWindows((hwnd, extra) => {
            uint owner;
            GetWindowThreadProcessId(hwnd, out owner);
            if (owner == pid) found.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
"@

# -File does not split "main,main-light" into an array: it arrives as one
# string, every -contains check misses, and the script would skip its work
# silently. Normalize here so both invocation styles behave the same.
$View = @($View | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })

# Per-monitor v2: a non-aware host reports 96 DPI and captures a scaled window.
[void][NativeCapture]::SetThreadDpiAwarenessContext([IntPtr](-4))

$repo = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $repo 'src/CyberManager.UI/bin/Debug/net10.0-windows/CyberManager.exe'

# Published dimensions live in capture-views.json; scripts/check-publish-dims.mjs
# reads the same file, so the harness and the CI gate cannot drift apart.
$published = Get-Content (Join-Path $PSScriptRoot 'capture-views.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$MainWidth = [int]$published.main.width
$MainHeight = [int]$published.main.height
$CompactWidth = [int]$published.compact.width
$CompactHeight = [int]$published.compact.height
$ShortcutsWidth = [int]$published.shortcuts.width
$ShortcutsHeight = [int]$published.shortcuts.height

function Assert-Capture([bool]$condition, [string]$reason) {
    if (-not $condition) { throw "Capture assertion failed: $reason" }
}

function Stop-Manager {
    $deadline = (Get-Date).AddSeconds(10)
    while ((Get-Date) -lt $deadline) {
        $remaining = @(Get-Process CyberManager -ErrorAction SilentlyContinue)
        if ($remaining.Count -eq 0) { break }
        # A process that cannot be stopped here (another session, elevation) is
        # a real blocker for a single-instance app; fail instead of hanging.
        $remaining | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 400
    }
    $left = @(Get-Process CyberManager -ErrorAction SilentlyContinue)
    if ($left.Count -gt 0) {
        throw "Capture assertion failed: another CyberManager instance (PID $($left[0].Id)) is still running and the app is single-instance"
    }
    # Give the single-instance mutex a moment to be released before the next launch.
    Start-Sleep -Milliseconds 600
}

function Write-Seed([string]$directory, [int]$theme, [bool]$compact, [bool]$WidgetVisible = $false) {
    if (Test-Path $directory) { Remove-Item $directory -Recurse -Force }
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    $settings = [ordered]@{
        Language = $Lang
        Theme = $theme
        AccentTint = 'cyan'
        RefreshIntervalMs = 800
        GroupProcesses = $true
        RowFontSize = 13
        ShowSuspended = $true
        HighlightNewProcesses = $true
        HideSystemProcesses = $false
        HeavyProcessesOnly = $false
        CategoryFilter = 0
        SortColumn = 'CpuPercent'
        SortAscending = $false
        SearchText = ''
        RecentSearches = @()
        RecentTasks = @()
        SuppressedConfirmations = @()
        MinimizeToTrayOnMinimize = $false
        MinimizeToTrayOnClose = $true
        StartWithWindows = $false
        StartMinimized = $false
        AutoCheckForUpdates = $false
        ShowSuiteRecommendations = $true
        GlobalHotkey = 'Alt+Shift+M'
        WidgetHotkey = 'Alt+Shift+F1'
        WidgetVisible = $WidgetVisible
        WidgetAlwaysOnTop = $true
        WidgetCompactMode = $false
        WidgetBoundsSaved = $true
        WidgetLeft = 120
        WidgetTop = 120
        CompactMode = $compact
        MainWindowBoundsSaved = $true
        MainWindowLeft = 40
        MainWindowTop = 10
        MainWindowWidth = $MainWidth
        MainWindowHeight = $MainHeight
        MainWindowMaximized = $false
        CompactWindowBoundsSaved = $true
        CompactWindowLeft = 40
        CompactWindowTop = 10
        CompactWindowWidth = $CompactWidth
        CompactWindowHeight = $CompactHeight
        OnboardingCompleted = $true
    }
    $settings | ConvertTo-Json -Depth 5 | Set-Content -Path (Join-Path $directory 'settings.json') -NoNewline
}

function Start-Manager([string]$profile) {
    # Every helper below can emit objects into the pipeline. Without silencing
    # them the caller receives an Object[] and the window handle reads as 0.
    $null = Stop-Manager
    $env:CYBERMANAGER_SETTINGS_DIR = $profile
    try { $process = Start-Process -FilePath $exe -PassThru } finally {
        Remove-Item Env:\CYBERMANAGER_SETTINGS_DIR -ErrorAction SilentlyContinue
    }
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep -Milliseconds 500
        $process.Refresh()
        if ($process.HasExited) { Assert-Capture $false 'the app exited during startup' }
        if ($process.MainWindowHandle -ne [IntPtr]::Zero) {
            # The harness must be looking at the process it just started. If the
            # window belongs to another instance, the profile and the assertions
            # would describe a session this run never controlled.
            $owner = Get-Process -Name CyberManager -ErrorAction SilentlyContinue | Select-Object -First 1
            Assert-Capture ($owner -and $owner.Id -eq $process.Id) `
                ("the window belongs to PID {0} instead of the started PID {1}" -f $owner.Id, $process.Id)
            return $process
        }
    }
    Assert-Capture $false 'the main window did not appear within 20s'
}

function Get-Root([IntPtr]$hwnd) {
    return [System.Windows.Automation.AutomationElement]::FromHandle($hwnd)
}

function Find-Id($root, [string]$id) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
}

function Count-Items($element) {
    if (-not $element) { return 0 }
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::DataItem)
    return $element.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition).Count
}

function Wait-For([scriptblock]$probe, [string]$reason, [int]$seconds = 15) {
    for ($i = 0; $i -lt ($seconds * 2); $i++) {
        $result = & $probe
        if ($result) { return $result }
        Start-Sleep -Milliseconds 500
    }
    Assert-Capture $false $reason
}

function Find-MenuWindow([int]$targetPid, [IntPtr]$mainHwnd) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::MenuItem)
    foreach ($candidate in [NativeCapture]::ExtraWindows([uint32]$targetPid, $mainHwnd)) {
        $candidateRoot = Get-Root $candidate
        if ($candidateRoot.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)) {
            return $candidate
        }
    }
    return $null
}

function Count-MenuItems($root) {
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::MenuItem)
    return $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition).Count
}

function Click-Element($element) {
    $bounds = $element.Current.BoundingRectangle
    Assert-Capture ($bounds.Width -gt 0 -and $bounds.Height -gt 0) "cannot click an element with no visible bounds"
    $saved = New-Object NativeCapture+POINT
    [void][NativeCapture]::GetCursorPos([ref]$saved)
    $x = [int]($bounds.X + $bounds.Width / 2)
    $y = [int]($bounds.Y + $bounds.Height / 2)
    [void][NativeCapture]::SetCursorPos($x, $y)
    Start-Sleep -Milliseconds 120
    [NativeCapture]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)
    [NativeCapture]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 900
    # Do not restore the pointer: leaving it on the clicked control keeps a
    # hover highlight in the next capture. Callers park it before saving.
}

function Send-CtrlKey([byte]$virtualKey) {
    # The shortcuts sheet has no toolbar button of its own; it opens through the
    # app's Ctrl+/ handler, so the harness drives the real keyboard chord.
    [NativeCapture]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [NativeCapture]::keybd_event($virtualKey, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [NativeCapture]::keybd_event($virtualKey, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [NativeCapture]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)
}

function Select-Tab($root, [string]$id, [string]$reason, $expectedId = $null) {
    $element = Find-Id $root $id
    Assert-Capture ([bool]$element) "the $reason tab is not in the accessibility tree"
    # A click can land while the page is still laying out and never reach the
    # button. When the caller names a marker element, verify the switch happened
    # and retry before declaring failure.
    if (-not $expectedId) { Click-Element $element; return }
    for ($attempt = 0; $attempt -lt 3; $attempt++) {
        Click-Element $element
        Start-Sleep -Milliseconds 800
        if (Find-Id $root $expectedId) { return }
    }
    Assert-Capture $false "the $reason view did not activate after three clicks"
}

function Get-WindowSize([IntPtr]$hwnd) {
    $rect = New-Object NativeCapture+RECT
    [void][NativeCapture]::GetWindowRect($hwnd, [ref]$rect)
    return @{ Width = $rect.Right - $rect.Left; Height = $rect.Bottom - $rect.Top }
}

function Assert-MainWindowSize([IntPtr]$hwnd, [string]$reason) {
    $size = Get-WindowSize $hwnd
    $scale = [NativeCapture]::GetDpiForWindow($hwnd) / 96.0
    $expectedWidth = [int][Math]::Round($MainWidth * $scale)
    $expectedHeight = [int][Math]::Round($MainHeight * $scale)
    $widthDelta = [Math]::Abs($size.Width - $expectedWidth)
    $heightDelta = [Math]::Abs($size.Height - $expectedHeight)
    Assert-Capture (($widthDelta -le 4) -and ($heightDelta -le 4)) `
        ("the {0} window is {1}x{2} but the seeded size is {3}x{4}" -f $reason, $size.Width, $size.Height, $expectedWidth, $expectedHeight)
    return $size
}

function Assert-LiveMetrics($root) {
    $cpu = Wait-For { Find-Id $root 'CpuSparklineText' } 'the CPU sparkline readout is missing'
    $ram = Wait-For { Find-Id $root 'RamSparklineText' } 'the RAM sparkline readout is missing'
    $cpuValue = $cpu.Current.Name
    $ramValue = $ram.Current.Name
    Assert-Capture ($cpuValue -match '\d') "the CPU sparkline readout is empty"
    Assert-Capture ($ramValue -match '\d') "the RAM sparkline readout is empty"
    return @{ Cpu = $cpuValue; Ram = $ramValue }
}

function Assert-ProcessRows($root) {
    $grid = Wait-For { Find-Id $root 'ProcGrid' } 'the process grid is missing'
    $rows = Wait-For { $count = Count-Items $grid; if ($count -ge 10) { $count } } 'the process grid has fewer than 10 rows'
    return $rows
}

# Mean brightness decides whether a themed capture really carries its theme:
# a Light capture that came out dark is a refused assertion, not a retake note.
function Get-MeanBrightness([string]$file) {
    $bitmap = New-Object System.Drawing.Bitmap($file)
    try {
        $sum = 0.0
        $samples = 0
        $stepX = [Math]::Max(1, [int]($bitmap.Width / 64))
        $stepY = [Math]::Max(1, [int]($bitmap.Height / 64))
        for ($x = 0; $x -lt $bitmap.Width; $x += $stepX) {
            for ($y = 0; $y -lt $bitmap.Height; $y += $stepY) {
                $pixel = $bitmap.GetPixel($x, $y)
                $sum += ($pixel.R + $pixel.G + $pixel.B) / 3.0
                $samples++
            }
        }
        return $sum / $samples
    } finally {
        $bitmap.Dispose()
    }
}

function Park-Cursor([IntPtr]$hwnd) {
    # PrintWindow draws nothing for the cursor itself, but a pointer resting over
    # a row still produces a hover highlight and a caret in the captured pixels.
    # Park it on the window's own bottom-right corner, outside every card.
    $size = Get-WindowSize $hwnd
    $rect = New-Object NativeCapture+RECT
    [void][NativeCapture]::GetWindowRect($hwnd, [ref]$rect)
    [void][NativeCapture]::SetCursorPos($rect.Right - 3, $rect.Bottom - 3)
    Start-Sleep -Milliseconds 300
}

function Clear-GridSelection($root) {
    # The navigation clicks leave both a selected row (cyan fill) and keyboard
    # focus on the grid (a cyan focus ring around the card). Neither belongs in
    # a gallery capture.
    foreach ($id in @('ProcGrid', 'CompactGrid', 'ServicesGrid')) {
        $grid = Find-Id $root $id
        if (-not $grid) { continue }
        try {
            $selection = $grid.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern)
            if ($selection) { $selection.ClearSelection() }
        } catch {
            # A grid without SelectionPattern support is not an error here.
        }
    }
}

function Drop-GridFocus($hwnd, $root) {
    # Clicking the app's own branding panel moves focus off the grid without
    # selecting anything: the panel is inert, so no menu opens and no row is
    # touched, but WPF moves keyboard focus away from the DataGrid and the
    # accent focus ring disappears.
    $branding = Find-Id $root 'FullBrandingPanel'
    if ($branding) { Click-Element $branding }
}

function Capture-Window([IntPtr]$hwnd, [string]$file) {
    [void][NativeCapture]::SetForegroundWindow($hwnd)
    Park-Cursor $hwnd
    $size = Get-WindowSize $hwnd
    $bitmap = New-Object System.Drawing.Bitmap($size.Width, $size.Height)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $hdc = $graphics.GetHdc()
    try {
        $ok = [NativeCapture]::PrintWindow($hwnd, $hdc, 2)
    } finally {
        $graphics.ReleaseHdc($hdc)
        $graphics.Dispose()
    }
    Assert-Capture $ok "PrintWindow failed for $file"
    New-Item -ItemType Directory -Path (Split-Path -Parent $file) -Force | Out-Null
    $bitmap.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    return $size
}

function Capture-PopupWindow([IntPtr]$hwnd, [string]$file) {
    # A WPF ContextMenu closes when another window is foregrounded, so it must be
    # captured without the focus and cursor changes used for normal windows.
    $size = Get-WindowSize $hwnd
    Assert-Capture (($size.Width -gt 0) -and ($size.Height -gt 0)) `
        ("the popup has invalid bounds {0}x{1}" -f $size.Width, $size.Height)
    $bitmap = New-Object System.Drawing.Bitmap($size.Width, $size.Height)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $hdc = $graphics.GetHdc()
    try {
        $ok = [NativeCapture]::PrintWindow($hwnd, $hdc, 2)
    } finally {
        $graphics.ReleaseHdc($hdc)
        $graphics.Dispose()
    }
    Assert-Capture $ok "PrintWindow failed for $file"
    New-Item -ItemType Directory -Path (Split-Path -Parent $file) -Force | Out-Null
    $bitmap.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    return $size
}

function Assert-Language($root, [switch]$Compact) {
    # The startup pass that applies the seeded language can race the first
    # window paint, so a capture can otherwise ship in the wrong language. Read
    # two localized labels the current view always shows and compare them with
    # the catalog for the requested language.
    $expected = @{
        en = @{ Nav = 'Processes'; Aux = 'Group by application'; Search = 'Search processes' }
        es = @{ Nav = 'Procesos'; Aux = 'Agrupar por aplicación'; Search = 'Buscar procesos' }
    }
    if (-not $expected.ContainsKey($Lang)) { return }
    if ($Compact) {
        # The compact view hides the tab bar and the filter row; its search box
        # carries the only localized name on screen.
        $search = Wait-For { Find-Id $root 'SearchBox' } 'the compact search box is missing'
        $searchText = $search.Current.Name
        Assert-Capture ($searchText -eq $expected[$Lang].Search) `
            ("the compact interface is not in $Lang : the search box reads '$searchText'")
        return
    }
    $nav = Wait-For { Find-Id $root 'TabProcessesText' } 'the Processes tab label is missing'
    $group = Wait-For { Find-Id $root 'GroupToggleBtn' } 'the group-by-app button is missing'
    $navText = $nav.Current.Name
    $groupText = $group.Current.Name
    Assert-Capture ($navText -eq $expected[$Lang].Nav) `
        ("the interface is not in $Lang : the Processes tab reads '$navText'")
    Assert-Capture ($groupText -eq $expected[$Lang].Aux) `
        ("the interface is not in $Lang : the group button reads '$groupText'")
}

function Get-SampledColorCount([string]$file) {
    # Counts distinct colors on a coarse grid: a blank capture is one color,
    # real UI text and graphs always produce many.
    $bitmap = New-Object System.Drawing.Bitmap($file)
    try {
        $colors = New-Object System.Collections.Generic.HashSet[string]
        $stepX = [Math]::Max(1, [int]($bitmap.Width / 48))
        $stepY = [Math]::Max(1, [int]($bitmap.Height / 32))
        for ($x = 0; $x -lt $bitmap.Width; $x += $stepX) {
            for ($y = 0; $y -lt $bitmap.Height; $y += $stepY) {
                $pixel = $bitmap.GetPixel($x, $y)
                $null = $colors.Add("$($pixel.R),$($pixel.G),$($pixel.B)")
            }
        }
        return $colors.Count
    } finally {
        $bitmap.Dispose()
    }
}

function Get-ThemeBackdrop([int]$theme) {
    # The window is AllowsTransparency with a Transparent background, so the
    # rounded corners come back from PrintWindow as black (or as whatever sat
    # behind the window). The published pair must instead sit on the theme's own
    # backdrop token (see ThemeManager Bg), exactly like the app paints it.
    switch ($theme) {
        1 { return [System.Drawing.Color]::FromArgb(0x12, 0x12, 0x14) }
        2 { return [System.Drawing.Color]::FromArgb(0xE0, 0xE9, 0xEB) }
        default { return [System.Drawing.Color]::FromArgb(0x09, 0x0D, 0x14) }
    }
}

function Compose-Backdrop([string]$file, [int]$theme) {
    # Replace fully transparent and pure-black frame pixels with the theme
    # backdrop. Pixels the app drew stay untouched; the scan only walks a border
    # band, which is the only place a rounded transparent corner can live.
    # The bitmap is copied first: GDI+ keeps the source file locked while a
    # Bitmap opened from it is alive, and saving back to that path then fails.
    $loaded = New-Object System.Drawing.Bitmap($file)
    $bitmap = New-Object System.Drawing.Bitmap($loaded)
    $loaded.Dispose()
    try {
        $backdrop = Get-ThemeBackdrop $theme
        $band = [Math]::Min(24, [Math]::Min($bitmap.Width, $bitmap.Height) - 1)
        $changed = 0
        for ($x = 0; $x -lt $bitmap.Width; $x++) {
            for ($offset = 0; $offset -lt $band; $offset++) {
                foreach ($y in @($offset, ($bitmap.Height - 1 - $offset))) {
                    $pixel = $bitmap.GetPixel($x, $y)
                    if (($pixel.A -lt 16) -or ($pixel.R -eq 0 -and $pixel.G -eq 0 -and $pixel.B -eq 0)) {
                        $bitmap.SetPixel($x, $y, $backdrop); $changed++
                    }
                }
            }
        }
        for ($y = 0; $y -lt $bitmap.Height; $y++) {
            for ($offset = 0; $offset -lt $band; $offset++) {
                foreach ($x in @($offset, ($bitmap.Width - 1 - $offset))) {
                    $pixel = $bitmap.GetPixel($x, $y)
                    if (($pixel.A -lt 16) -or ($pixel.R -eq 0 -and $pixel.G -eq 0 -and $pixel.B -eq 0)) {
                        $bitmap.SetPixel($x, $y, $backdrop); $changed++
                    }
                }
            }
        }
        $bitmap.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
        return $changed
    } finally {
        $bitmap.Dispose()
    }
}

function Save-View([IntPtr]$hwnd, [string]$name, [string]$directory, $root = $null, [int]$theme = 0) {
    # A row left selected by the navigation clicks would ship as a highlight
    # nobody asked for; clear it before the pixels are taken. Then move focus
    # off the grid so its accent ring does not frame the card either.
    if ($root) {
        Clear-GridSelection $root
        Drop-GridFocus $hwnd $root
    }
    $file = Join-Path $directory "$name-$Lang.png"
    $size = Capture-Window $hwnd $file
    $null = Compose-Backdrop $file $theme
    $bytes = (Get-Item $file).Length
    Assert-Capture ($bytes -gt 20000) "the $name capture is too small ($bytes bytes); the window was probably blank"
    return [ordered]@{ view = $name; file = $file; width = $size.Width; height = $size.Height; bytes = $bytes }
}

if (-not (Test-Path $exe)) { throw "No debug build at $exe. Run: dotnet build src/CyberManager.UI/CyberManager.UI.csproj -c Debug" }
if ($View.Count -eq 0) { throw "Capture assertion failed: no view selected (expected main, main-light, performance, gpu, services, startup, settings, compact, widget, tray or shortcuts)" }
New-Item -ItemType Directory -Path $Out -Force | Out-Null
$results = @()

# --- Main, main-light, performance, gpu, services, startup, settings: one session, dark theme first ---
$needsSession = ($View | Where-Object { $_ -in @('main', 'main-light', 'performance', 'gpu', 'services', 'startup', 'settings') }).Count -gt 0
if ($needsSession) {
    $profile = Join-Path $env:TEMP "cybermanager-capture-$Lang-lightpairs"
    Write-Seed $profile 0 $false
    $process = Start-Manager $profile
    $hwnd = $process.MainWindowHandle
    $root = Get-Root $hwnd
    $window = Assert-MainWindowSize $hwnd 'main'
    $metrics = Assert-LiveMetrics $root
    $rows = Assert-ProcessRows $root
    Assert-Language $root
    if ($View -contains 'main') { $results += Save-View $hwnd 'main' $Out $root }

    if ($View -contains 'performance') {
        Select-Tab $root 'TabPerformanceBtn' 'Performance' 'PerformanceHardwareOverview'
        Assert-Capture ([bool](Wait-For { Find-Id $root 'PerformanceHardwareOverview' } 'the Performance view did not activate')) 'the Performance view did not activate'
        $summary = Wait-For { Find-Id $root 'TabSummaryLabel' } 'the Summary sub-tab is missing'
        $results += Save-View $hwnd 'performance' $Out $root
    }

    if ($View -contains 'gpu') {
        Select-Tab $root 'TabPerformanceBtn' 'Performance' 'PerformanceHardwareOverview'
        $gpu = Wait-For { Find-Id $root 'GpuSummary' } 'the GPU summary is missing'
        $adapters = Wait-For { Find-Id $root 'AdapterRows' } 'the GPU adapter list is missing'
        $adapterCount = Wait-For {
            $children = $adapters.FindAll(
                [System.Windows.Automation.TreeScope]::Children,
                [System.Windows.Automation.Condition]::TrueCondition)
            if ($children.Count -ge 1) { $children.Count }
        } 'the GPU summary has no adapter rows'
        Assert-Capture ($gpu.Current.IsOffscreen -eq $false) 'the GPU summary is off screen'
        $results += Save-View $hwnd 'gpu' $Out $root
    }

    if ($View -contains 'services') {
        Select-Tab $root 'TabServicesBtn' 'Services' 'ServicesGrid'
        $grid = Wait-For { Find-Id $root 'ServicesGrid' } 'the Services grid did not activate'
        $serviceRows = Wait-For { $count = Count-Items $grid; if ($count -ge 1) { $count } } 'the Services grid has no entries'
        $results += Save-View $hwnd 'services' $Out $root
    }

    if ($View -contains 'startup') {
        Select-Tab $root 'TabStartupBtn' 'Startup' 'StartupGrid'
        $grid = Wait-For { Find-Id $root 'StartupGrid' } 'the Startup grid did not activate'
        $startupRows = Wait-For { $count = Count-Items $grid; if ($count -ge 1) { $count } } 'the Startup grid has no entries'
        $results += Save-View $hwnd 'startup' $Out $root
    }

    if ($View -contains 'settings') {
        Select-Tab $root 'SettingsBtn' 'Settings' 'LangComboBox'
        $languagePicker = Wait-For { Find-Id $root 'LangComboBox' } 'the Settings view did not activate'
        $results += Save-View $hwnd 'settings' $Out $root
    }

    if ($View -contains 'main-light') {
        Select-Tab $root 'SettingsBtn' 'Settings'
        # The theme card is templated content that mounts after the Settings page
        # activates; clicking before it has real bounds silently misses the radio
        # button, so wait for visible bounds, not just for the element.
        $lightRadio = Wait-For {
            $radio = Find-Id $root 'ThemeLightRadio'
            if ($radio -and -not $radio.Current.IsOffscreen -and $radio.Current.BoundingRectangle.Width -gt 0) { $radio }
        } 'the Light theme card never became visible'
        # The radio lives inside a templated page whose layout can still settle
        # right after it appears, and a click that lands during that pass is
        # dropped. Retry the click and confirm through the persisted profile
        # rather than trusting the click itself.
        $savedTheme = 0
        for ($attempt = 0; $attempt -lt 3 -and $savedTheme -ne 2; $attempt++) {
            Click-Element $lightRadio
            Start-Sleep -Milliseconds 900
            $savedTheme = (Get-Content (Join-Path $profile 'settings.json') -Raw | ConvertFrom-Json).Theme
        }
        Assert-Capture ($savedTheme -eq 2) "the Light theme did not persist after three clicks (Theme=$savedTheme)"
        Select-Tab $root 'TabProcessesBtn' 'Processes' 'ProcGrid'
        Assert-Capture ([bool](Wait-For { Find-Id $root 'ProcGrid' } 'the process grid did not come back')) 'the process grid did not come back'
        Assert-LiveMetrics $root | Out-Null
        $lightFile = Join-Path $Out "main-light-$Lang.png"
        # Same path as every other view: clear the row selection the navigation
        # clicks left behind, take the pixels, then compose the theme backdrop.
        Clear-GridSelection $root
        Drop-GridFocus $hwnd $root
        Capture-Window $hwnd $lightFile | Out-Null
        $null = Compose-Backdrop $lightFile 2
        $brightness = Get-MeanBrightness $lightFile
        Assert-Capture ($brightness -gt 128) ("the Light capture is not light (mean brightness {0:N0})" -f $brightness)
        $size = Get-WindowSize $hwnd
        $results += [ordered]@{ view = 'main-light'; file = $lightFile; width = $size.Width; height = $size.Height; bytes = (Get-Item $lightFile).Length }
    }

    Stop-Manager
    if (Test-Path $profile) { Remove-Item $profile -Recurse -Force }
}

# --- Compact: own launch so the seeded view mode decides the window ---
if ($View -contains 'compact') {
    $profile = Join-Path $env:TEMP "cybermanager-capture-$Lang-compact"
    Write-Seed $profile 0 $true
    $process = Start-Manager $profile
    $hwnd = $process.MainWindowHandle
    $root = Get-Root $hwnd
    $size = Get-WindowSize $hwnd
    $scale = [NativeCapture]::GetDpiForWindow($hwnd) / 96.0
    $expectedWidth = [int][Math]::Round($CompactWidth * $scale)
    $expectedHeight = [int][Math]::Round($CompactHeight * $scale)
    # The seeded mode decides which view is on screen; its size is asserted
    # after the window is placed at the published dimensions below.
    $compactGrid = Wait-For { Find-Id $root 'CompactGrid' } 'the Compact process grid is missing'
    $compactRows = Wait-For { $count = Count-Items $compactGrid; if ($count -ge 5) { $count } } 'the Compact grid has fewer than 5 rows'
    $search = Wait-For { Find-Id $root 'SearchBox' } 'the Compact search box is missing'
    Assert-Language $root -Compact
    # ApplyViewMode raises MinWidth to 900 while it is still in Full mode, so a
    # seeded 840-wide compact window is clamped before the mode switch lands.
    # Once Compact mode is confirmed on screen, set the published size directly
    # (SWP_NOMOVE keeps the seeded position) and assert the result.
    $null = [NativeCapture]::SetWindowPos($hwnd, [IntPtr]::Zero, 0, 0, $expectedWidth, $expectedHeight, 0x0006)
    Start-Sleep -Milliseconds 800
    Assert-Capture (([Math]::Abs((Get-WindowSize $hwnd).Width - $expectedWidth) -le 4) -and
                    ([Math]::Abs((Get-WindowSize $hwnd).Height - $expectedHeight) -le 4)) `
        ('the Compact window is {0}x{1} after resizing to the published {2}x{3}' -f (Get-WindowSize $hwnd).Width, (Get-WindowSize $hwnd).Height, $expectedWidth, $expectedHeight)
    $results += Save-View $hwnd 'compact' $Out $root
    Stop-Manager
    if (Test-Path $profile) { Remove-Item $profile -Recurse -Force }
}

# --- Floating widget: its own window, real capture, no drawn collage ---
if ($View -contains 'widget') {
    $profile = Join-Path $env:TEMP "cybermanager-capture-$Lang-widget"
    # Open the widget before the window paints so the seeded state decides it.
    Write-Seed $profile 0 $false -WidgetVisible $true
    $process = Start-Manager $profile
    $hwnd = $process.MainWindowHandle

    # The widget is a second top-level WPF window of the same process. Its title
    # is localized and no longer matches the main window, so confirm identity by
    # the readout that only the widget exposes.
    $widgetHwnd = Wait-For {
        $windows = [NativeCapture]::ExtraWindows([uint32]$process.Id, $hwnd)
        foreach ($candidate in $windows) {
            $candidateRoot = Get-Root $candidate
            if (Find-Id $candidateRoot 'CpuValueText') { return $candidate }
        }
    } 'the floating widget window never appeared'
    $widgetSize = Get-WindowSize $widgetHwnd
    $widgetScale = [NativeCapture]::GetDpiForWindow($widgetHwnd) / 96.0
    $expectedWidgetWidth = [int][Math]::Round(330 * $widgetScale)
    Assert-Capture ([Math]::Abs($widgetSize.Width - $expectedWidgetWidth) -le 6) `
        ('the widget is {0} wide but the expanded layout draws 330 logical pixels ({1} at this scale)' -f $widgetSize.Width, $expectedWidgetWidth)
    Assert-Capture ($widgetSize.Height -gt 100) 'the widget window has no height; it probably never laid out'

    $widgetRoot = Get-Root $widgetHwnd
    # The expanded layout shows values beside the sparklines; the usage rings
    # only exist in the compact layout.
    $cpuValue = Wait-For { Find-Id $widgetRoot 'CpuValueText' } 'the widget CPU readout is missing'
    $ramValue = Wait-For { Find-Id $widgetRoot 'RamValueText' } 'the widget RAM readout is missing'
    Assert-Capture ($cpuValue.Current.Name -match '\d') 'the widget CPU readout is empty'
    Assert-Capture ($ramValue.Current.Name -match '\d') 'the widget RAM readout is empty'

    $file = Join-Path $Out "widget-$Lang.png"
    Capture-Window $widgetHwnd $file | Out-Null
    $null = Compose-Backdrop $file 0
    $bytes = (Get-Item $file).Length
    # A blank PrintWindow result is one flat color; a real widget shows text and
    # sparklines. File size alone is a poor test for a small window, so count
    # distinct colors in a sampled grid instead.
    Assert-Capture (($bytes -gt 4000) -and ((Get-SampledColorCount $file) -gt 24)) `
        ("the widget capture looks blank ($bytes bytes, $(Get-SampledColorCount $file) colors)")
    $results += [ordered]@{ view = 'widget'; file = $file; width = $widgetSize.Width; height = $widgetSize.Height; bytes = $bytes }

    Stop-Manager
    if (Test-Path $profile) { Remove-Item $profile -Recurse -Force }
}

# --- Tray menu: opened through the app's own tray window message ---
if ($View -contains 'tray') {
    $profile = Join-Path $env:TEMP "cybermanager-capture-$Lang-tray"
    Write-Seed $profile 0 $false
    $process = Start-Manager $profile
    $hwnd = $process.MainWindowHandle
    $root = Get-Root $hwnd
    Assert-MainWindowSize $hwnd 'tray' | Out-Null
    Assert-Language $root

    $screenWidth = [NativeCapture]::GetSystemMetrics(0)
    $screenHeight = [NativeCapture]::GetSystemMetrics(1)
    [void][NativeCapture]::SetCursorPos($screenWidth - 24, $screenHeight - 24)
    Start-Sleep -Milliseconds 200
    foreach ($candidate in [NativeCapture]::AllWindows([uint32]$process.Id)) {
        [void][NativeCapture]::PostMessage($candidate, 0x0465, [IntPtr]::Zero, [IntPtr]0x0205)
    }

    $menuHwnd = Wait-For { Find-MenuWindow $process.Id $hwnd } 'the tray context menu never opened'
    $menuRoot = Get-Root $menuHwnd
    $menuItems = Wait-For { $count = Count-MenuItems $menuRoot; if ($count -ge 5) { $count } } 'the tray context menu has no entries'
    $file = Join-Path $Out "tray-$Lang.png"
    $size = Capture-PopupWindow $menuHwnd $file
    $null = Compose-Backdrop $file 0
    $bytes = (Get-Item $file).Length
    Assert-Capture (($bytes -gt 8000) -and ((Get-SampledColorCount $file) -gt 16)) `
        ("the tray capture looks blank ($bytes bytes, $(Get-SampledColorCount $file) colors)")
    [void][NativeCapture]::PostMessage($menuHwnd, 0x0100, [IntPtr]0x1B, [IntPtr]::Zero)
    $results += [ordered]@{ view = 'tray'; file = $file; width = $size.Width; height = $size.Height; bytes = $bytes }

    Stop-Manager
    if (Test-Path $profile) { Remove-Item $profile -Recurse -Force }
}

# --- Keyboard shortcuts sheet: opened with the app's own Ctrl+/ shortcut ---
if ($View -contains 'shortcuts') {
    $profile = Join-Path $env:TEMP "cybermanager-capture-$Lang-shortcuts"
    Write-Seed $profile 0 $false
    $process = Start-Manager $profile
    $hwnd = $process.MainWindowHandle
    $root = Get-Root $hwnd
    Assert-MainWindowSize $hwnd 'shortcuts' | Out-Null
    Assert-Language $root

    [void][NativeCapture]::SetForegroundWindow($hwnd)
    Start-Sleep -Milliseconds 300
    Send-CtrlKey 0xBF

    # The sheet is its own top-level window; find it by the search box only its
    # layout carries, never by the main window's title.
    $dialogHwnd = Wait-For {
        foreach ($candidate in [NativeCapture]::ExtraWindows([uint32]$process.Id, $hwnd)) {
            $candidateRoot = Get-Root $candidate
            if (Find-Id $candidateRoot 'SearchBox') { return $candidate }
        }
    } 'the keyboard shortcuts sheet never opened'
    $dialogRoot = Get-Root $dialogHwnd

    $expectedTitle = @{ en = 'Keyboard shortcuts'; es = 'Atajos de teclado' }[$Lang]
    $title = $dialogRoot.Current.Name
    Assert-Capture ($title -eq $expectedTitle) ("the shortcuts sheet title reads '$title' instead of '$expectedTitle'")

    $sheetSize = Get-WindowSize $dialogHwnd
    $sheetScale = [NativeCapture]::GetDpiForWindow($dialogHwnd) / 96.0
    $expectedSheetWidth = [int][Math]::Round($ShortcutsWidth * $sheetScale)
    $expectedSheetHeight = [int][Math]::Round($ShortcutsHeight * $sheetScale)
    Assert-Capture (([Math]::Abs($sheetSize.Width - $expectedSheetWidth) -le 4) -and
                    ([Math]::Abs($sheetSize.Height - $expectedSheetHeight) -le 4)) `
        ('the shortcuts sheet is {0}x{1} but the published size is {2}x{3}' -f $sheetSize.Width, $sheetSize.Height, $expectedSheetWidth, $expectedSheetHeight)

    $search = Wait-For { Find-Id $dialogRoot 'SearchBox' } 'the shortcuts search box is missing'
    $textCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::Text)
    $expectedEntry = @{ en = 'About CyberManager'; es = 'Acerca de CyberManager' }[$Lang]
    $entry = Wait-For {
        foreach ($text in $dialogRoot.FindAll([System.Windows.Automation.TreeScope]::Descendants, $textCondition)) {
            if ($text.Current.Name -eq $expectedEntry) { return $text }
        }
    } ("the shortcuts sheet does not list '$expectedEntry' in $Lang")
    $texts = $dialogRoot.FindAll([System.Windows.Automation.TreeScope]::Descendants, $textCondition)
    $labelCount = $texts.Count
    Assert-Capture ($labelCount -ge 40) ("the shortcuts sheet shows only $labelCount labels")
    $pauseChord = @($texts | Where-Object { $_.Current.Name -eq 'Ctrl+P' }).Count
    Assert-Capture ($pauseChord -ge 1) 'the shortcuts sheet does not show the Ctrl+P pause chord'

    # Keep the pointer off the sheet so no row captures a hover highlight.
    [void][NativeCapture]::SetCursorPos([NativeCapture]::GetSystemMetrics(0) - 4, [NativeCapture]::GetSystemMetrics(1) - 4)
    Start-Sleep -Milliseconds 250
    $file = Join-Path $Out "shortcuts-$Lang.png"
    $size = Capture-PopupWindow $dialogHwnd $file
    $null = Compose-Backdrop $file 0
    $bytes = (Get-Item $file).Length
    Assert-Capture (($bytes -gt 20000) -and ((Get-SampledColorCount $file) -gt 16)) `
        ("the shortcuts capture looks blank ($bytes bytes, $(Get-SampledColorCount $file) colors)")
    [void][NativeCapture]::PostMessage($dialogHwnd, 0x0100, [IntPtr]0x1B, [IntPtr]::Zero)
    $results += [ordered]@{ view = 'shortcuts'; file = $file; width = $size.Width; height = $size.Height; bytes = $bytes }

    Stop-Manager
    if (Test-Path $profile) { Remove-Item $profile -Recurse -Force }
}

$manifest = [ordered]@{
    app = 'CyberManager'
    language = $Lang
    capturedAt = (Get-Date).ToString('yyyy-MM-dd')
    views = $results
}
$manifestFile = Join-Path $Out "manifest-$Lang.json"
$manifest | ConvertTo-Json -Depth 5 | Set-Content -Path $manifestFile -NoNewline

foreach ($result in $results) {
    Write-Output ("{0,-12} {1,10} {2,8} KB" -f $result.view, ("{0}x{1}" -f $result.width, $result.height), [Math]::Round($result.bytes / 1024, 1))
}
Write-Output "manifest: $manifestFile"
