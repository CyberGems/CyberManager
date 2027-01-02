<p align="center">
  English · <a href="./README.es.md">Español</a>
</p>

<p align="center">
  <a href="https://cybergems.org/apps/cybermanager/">
    <img src="https://cybergems.org/banners/cybermanager.png" alt="Every Windows process, under control" />
  </a>
</p>

<p align="center">
  <a href="https://github.com/CyberGems/CyberManager/releases/latest"><img src="https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2FCyberGems%2FCyberManager%2Fmain%2FDirectory.Build.props&query=%2FProject%2FPropertyGroup%2FVersion&prefix=%20Download%20v&suffix=%20&style=for-the-badge&label=&labelColor=0891B2&color=0891B2" alt="Download Latest Release" /><img src="https://img.shields.io/badge/Windows_10%2F11_(64--bit)-2563EB?style=for-the-badge" alt="Windows 10/11 (64-bit)" /></a>
  &nbsp;<a href="https://github.com/CyberGems/CyberManager/releases"><img src="https://img.shields.io/badge/All_releases-30363D?style=for-the-badge&logo=github&logoColor=white" alt="All Releases" /></a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/License-GPL--3.0-1F2428.svg?style=flat-square&color=334155" alt="License" />&nbsp;
  <img src="https://img.shields.io/badge/Platform-Windows_10%2F11-1F2428.svg?style=flat-square&color=334155" alt="Platform" />&nbsp;
  <img src="https://img.shields.io/badge/.NET-10.0-1F2428.svg?style=flat-square&logo=dotnet&logoColor=white&color=334155" alt=".NET" />&nbsp;
  <a href="https://github.com/CyberGems/CyberManager/wiki"><img src="https://img.shields.io/badge/Wiki-Documentation-1F2428?style=flat-square&logo=gitbook&logoColor=white&color=334155" alt="Wiki" /></a>&nbsp;
  <a href="https://github.com/CyberGems/CyberManager/blob/main/CHANGELOG.md"><img src="https://img.shields.io/badge/Changelog-475569?style=flat-square" alt="Changelog" /></a>
</p>

---

<div align="center">

### See what slows your PC down and act on it without losing your place.

</div>

<p align="center">
  <a href="https://cybergems.org/apps/cybermanager/">
    <img src="https://cybergems.org/featured/cybermanager-en.webp" alt="CyberManager featured desktop preview" width="840" />
  </a>
</p>

---

## 📑 Table of Contents

- [👋 Introduction](#-introduction)
- [🖼️ Screenshots](#️-screenshots)
- [🎯 Why CyberManager?](#-why-cybermanager)
- [✨ Key Features](#-key-features)
- [⬇️ Installation](#️-installation)
- [🧭 Using the App](#-using-the-app)
- [🛠️ Tech Stack & Architecture](#️-tech-stack--architecture)
- [⌨️ Keyboard Shortcuts](#️-keyboard-shortcuts)
- [⭐ Give CyberManager a Star](#-give-cybermanager-a-star)
- [❤️ Donate](#️-donate)
- [📄 License](#-license)
- [❓ FAQ](#-faq)
- [🔗 See also](#-see-also)

<details>
<summary><strong>🔗 Related links (outside this README)</strong></summary>

- 🌐 [CyberManager on the web](https://cybergems.org/apps/cybermanager/) — overview, download and SmartScreen guide
- 📚 [Documentation & FAQ — Wiki](https://github.com/CyberGems/CyberManager/wiki) — troubleshooting and deep-dives
- 💾 [Releases](https://github.com/CyberGems/CyberManager/releases) — installers, portable builds and changelog
- 🟣 [CyberGems suite](https://github.com/CyberGems) — all open-source apps

</details>

---

## 👋 Introduction

When a PC slows down, Task Manager is the first thing you open — and often the first thing to freeze, sort slowly or hide the process you were looking for. CyberManager reads the process list straight from the NT API instead of WMI, with differential snapshots, a virtualized grid and background icon loading, so search, sorting and scrolling stay instant with thousands of processes. End a process or its whole tree, restart, suspend, resume or reprioritize one item or a multi-selection; watch CPU, RAM and disk in animated histories and a Performance view; and keep a floating CPU/RAM widget with a disk activity LED on screen while the rest of the app waits on a global hotkey. Built with **.NET 10** and **WPF**.

*Free and open source (GPL-3.0-only): no ads, no tracking, no telemetry and no analytics SDK. Just enjoy it.*

- **Privacy:** see [PRIVACY.md](PRIVACY.md). CyberManager does not send your data anywhere by itself. The only automatic connections are listed there, and none of them carries personal data.

> 🌐 The interface supports multiple languages. See [Languages and localization](https://github.com/CyberGems/CyberManager/wiki/Languages-and-Localization) for the current list and how to switch.

---

## 🖼️ Screenshots

<p align="center">
  <img src="./docs/screenshots/main-en.png" alt="CyberManager main window with real-time CPU and RAM sparklines, process table, category filters and dark theme" />
</p>
<p align="center"><em>Process table with live CPU and RAM sparklines, category filters, priority and path inspection, and themeable status bar.</em></p>

<p align="center">
  <img src="./docs/screenshots/compact-en.png" alt="CyberManager Compact mode window with system-wide CPU, RAM and disk totals in the column headers, heatmap rows, the per-process Disk column and the disk activity lamp beside the Disk caption" width="520" />
</p>
<p align="center"><em>Always-on-top Compact mode: processes, search, system-wide CPU/RAM/disk totals in the column headers, per-process disk usage and the disk lamp beside the Disk caption.</em></p>

<p align="center">
  <img src="./docs/screenshots/services-en.png" alt="CyberManager Services tab listing Windows services with state filters and confirmed control actions" />
</p>
<p align="center"><em>Services tab with search, state filters, process links and confirmed start, stop and restart actions.</em></p>

<p align="center">
  <img src="./docs/screenshots/gpu-en.png" alt="CyberManager Performance view showing GPU models, dedicated VRAM and usage bars in the Summary tab" />
</p>
<p align="center"><em>GPU model and dedicated VRAM in the Performance Summary, sampled only while the view is visible.</em></p>

<p align="center">
  <img src="./docs/screenshots/settings-en.png" alt="CyberManager Settings view with language, theme cards, accent swatches, the Accent Intensity slider and general preferences" />
</p>
<p align="center"><em>Settings with the language picker, three theme previews, ten accent swatches with a centered check, the Accent Intensity slider, the brand footer and the quick setup.</em></p>

<p align="center">
  <img src="./docs/screenshots/tray-en.png" alt="CyberManager notification-area menu with version header, quick actions and widget switch" />
</p>
<p align="center"><em>Notification-area menu with the installed version, quick actions, the widget switch and the Help submenu.</em></p>

See the full screenshot gallery on [cybergems.org](https://cybergems.org/apps/cybermanager#screenshots).

---

## 🎯 Why CyberManager?

Plenty of task managers freeze under heavy load or bury basic features behind complex UIs. CyberManager gives you **instant process control, real-time telemetry, and deep system insights**, all in a frameless, neon-styled interface that stays responsive no matter how many processes you run.

| Need | Solution |
|---|---|
| Manage large process lists | Virtualized rows, background icon loading, and smooth scrollbar arrows |
| Instant process refresh | NT-native engine — direct API calls, zero WMI overhead |
| Identify resource hogs | Adaptive CPU/RAM heatmap and top-10 heavy-process filter |
| Monitor system health | Animated histories, a floating CPU/RAM widget with a disk activity LED, and a Performance view with 5 tabs |
| Control processes | End, end tree, restart, suspend, resume, set priority |
| Inspect Windows services | [Search, details, process links and confirmed start/stop/restart actions](docs/services.md) |
| Act on many at once | Multi-select with Ctrl/Shift+click and one-touch "End selected" |
| Understand processes | Friendly names, metadata, and a detailed Properties dialog |
| Read the list your way | Column visibility menu, remembered sorting, hide system processes |
| Stay out of the way | System tray + global hotkey (`Alt+Shift+M`) + auto-start |
| Make it yours | 3 themes, 10 accent tints, six languages, always-on-top |

---

## ✨ Key Features

### 🖥️ Process Management
- **Virtualized Grid**: Renders visible rows and loads icons in the background without refreshing the entire list
- **Smooth Scrolling**: Animated scrollbar-arrow movement reduces row flicker in Full and Compact modes
- **NT-Native Engine** — Direct `NtQuerySystemInformation` + differential snapshots
- **Real-Time CPU %** — Delta-based per-process calculation, accurate and lightweight
- **Instant Search & Filter** — By name, PID, or path with zero blocking (150ms debounce)
- **Search History** — Persistent recent queries available from both search bars
- **Process Grouping** — Group by application with expandable tree hierarchy
- **Resource Heatmap** — Adaptive CPU/RAM thermal tinting (green → yellow → red)
- **Per-Process Disk Usage** — Full and Compact modes show a Disk column with each process's combined read and write throughput, read from the same NT process snapshot with no extra system query. Hover any rate for its read/write breakdown, right-click the Disk header to sort by combined, read or write throughput, and read the active mode from the header label (Combined, Read or Write) in both layouts
- **Heavy Process Filter** — Show the 10 processes with the highest combined CPU/RAM usage
- **Column Visibility Menu** — Right-click a column header to show or hide columns, or focus a header and use Left/Right to move between visible headers; open More → Columns in either layout as a second entry point, hide every compact column and restore them from More → Columns or the empty header strip when all are off; Full and Compact modes remember their own hidden columns across restarts, and full mode keeps the last visible column protected
- **Remembered Sorting** — The sorted column, including the Disk read and write sort modes, and direction persist between sessions
- **Hide System Processes** — Filter out Windows system processes while keeping the desktop shell visible
- **Pause Monitoring** — Pause the process list snapshot while CPU, RAM, and sparklines keep updating
- **Status Column** — Live lifecycle state (Running, Exiting, Exited), with a fading highlight when a process ends
- **User Name Column** (optional) — The account running each process, included in search and filtering
- **Category Filters** — All, Apps, Background and Windows services, as chips in Full mode and a dropdown in Compact mode

### 🎛️ Process Control
- **Run New Task**: Open programs (with arguments), folders, documents, or URLs from the Processes toolbar or `Ctrl+N`, with a file picker and an optional administrator checkbox. The last 20 successful open requests are remembered, with individual removal and clear-history actions
- **End Task** — Terminate selected process
- **End Process Tree** — Terminate process and all children
- **Multi-Select & Batch End** — Select several processes with Ctrl+click, Shift+click, or a rubber-band drag and end them together
- **Restart Process** — Relaunch a process from its executable path, with packaged (UWP/Store) apps refused with a clear message
- **Suspend / Resume** — Pause and resume process execution
- **Set Priority** — Real Time, High, Above Normal, Normal, Below Normal, Idle
- **Copy Path** — Copy executable path to clipboard
- **Open Folder** — Open containing folder in Explorer
- **Search Online** — Google search for process name
- **Properties** — Inspect friendly name, file metadata, runtime state, and resource usage

### 🚦 Startup Management
- **Startup Tab** — Review every startup entry from the registry and startup folders in one place, with the selected row highlighted
- **Search and filters**: combine search with enabled, disabled or confirmed missing-file entries. Compact switches on the left show their state in a tooltip.
- **Remembered filter**: the selected Startup filter survives restarts. Right-click an entry to change its state, undo a saved change, remove a missing-file entry, open its file location, search online, copy its path or full startup command, or view Windows file properties. Opening the location or properties requires a resolved, existing file.
- **Enable / Disable** — Toggle entries with a confirmation step and an automatic backup of the original value to `%LOCALAPPDATA%\CyberManager\startup-approvals-backup.log`

### 🛠️ Services Management
- **Services Tab** — Review local user-mode services with their display name, internal name, state, PID and startup type. Search by name or description, filter by state, and select a row to read its executable, account and dependencies. See the [services guide](docs/services.md).
- **Process Links** — Open the hosting process from a service, or open Services filtered to the PID from a single-process context menu. A process can host several services without attributing all of its CPU and memory to each one.
- **Confirmed Control** — Start, stop and restart require confirmation and show Cancel. If Windows denies permission, CyberManager offers one elevation prompt for that action without raising the main app. Active dependents block stop and restart, and their names are shown.
- **Visible-Only Sampling** — States refresh every two seconds while the tab is open, and only changed cells are updated. Configuration and descriptions are cached for one minute. Details are in the [measurement notes](docs/services.md).

### 📊 System Monitoring
- **Animated Metric Histories**: CPU, RAM, and system activity graphs move smoothly between real samples across the main window, Performance views, and floating widget. Sampling frequency is unchanged; animation pauses for hidden graphs or minimized windows and respects Windows animation settings. Graph and metric tooltips appear after a short dwell and close as soon as the pointer leaves their target, even if it would land over the tooltip
- **Floating Metrics Widget**: choose large CPU/RAM/disk graphs, medium usage rings with a disk LED, or small vertical usage bars. Turn on an optional GPU meter and show or hide each meter from the **Meters** submenu as long as one stays visible.
  Size is remembered per display; double-click the background to cycle sizes. Click a metric to open its Performance section. Click the
  branding for About; drag the branding or any metric to move. More opens and closes its menu; `Alt+Shift+F1` toggles the widget
- **Disk Activity LED**: See read (green), write (red), or simultaneous activity (amber) beside the DISK caption in the Full card, the Compact Disk column header and the widget's expanded graph, plus the widget's compact layout. The Compact header carries the system-wide CPU, RAM and disk totals one step above the row text. Its own 100 ms probe keeps short bursts visible, and the tooltip names the current state. Click the Full card, widget or Compact header LED, or press `Ctrl+4`, to open disk performance
- **Persistent Update Notices** — Available updates stay visible from either title bar or the notification-area menu
- **Resource Alerts** — Optional alerts for sustained high CPU or RAM and low disk space open as branded CyberManager notification cards with the app icon, metric icons and theme-aware styling; click one to open the heavy processes or the drive location
- **Performance View**: Integrated view with 5 tabs:
  - **Summary** — Dual sparklines, GPU model and dedicated VRAM, a shared hardware overview, system totals and hardware topology
  - **CPU** — Full history graph + model name + core/thread counts
  - **Memory** — Physical RAM, commit charge, kernel pools (paged/non-paged)
  - **System Activity**: Process/thread/handle counts + kernel pool stats
  - **Disks**: Combined or per-physical-disk activity and read/write histories, transfer rates, response time, queue length, and session byte totals. Samples are collected every 500 ms independently of process-list refreshes. Combined active time is an average; transfer rates and byte totals are summed

### 🖥️ Desktop Integration
- **Single Instance**: Launching again restores the existing window within the same session
- **System Tray** — Separate tray behavior for minimizing and closing, quick actions, version info
- **Close Confirmation** — Choose to minimize to the notification area or exit when closing, with an option to remember the decision
- **Global Hotkey** — Configurable toggle shortcut (default: `Alt+Shift+M`)
- **Always on Top** — Pin window above other applications
- **Auto-Start** — Reliable Windows sign-in startup through scheduled task registration with a registry fallback
- **Updates**: Optional startup checks and a title-bar notice with release highlights, manual downloads, and a separate restart action
- **Keyboard Navigation**: Title-bar controls and branding have shortcut badges; `Alt+M` opens More with the first item focused for arrow-key navigation; `Alt+H` opens the Disk header menu, `Shift+F10` or the `Menu` key opens the focused header menu with its first item focused, and Left/Right move between visible column headers
- **First-Run Onboarding**: Language, look (theme and accent tint), refresh rate, tray behavior and grouping in one pass, replayable from Settings
- **Tray Pin Tip**: Explains the pin the first time the window goes to the notification area

### 🎨 Customization
- **3 Themes**: **CyberManager** (Obsidian & Neon Cyan), **Gray** (neutral charcoal) and **Light** (Slate & Cyan) cards in one Appearance card, each previewing the selected accent tint and intensity
- **10 Accent Tints**: Cyan (default), Blue, Violet, Pink, Rose, Red, Coral, Amber, Green and Silver recolor highlights, pills and controls across all three themes, follow the live intensity and show a centered check on the selected swatch. Silver gives a neutral gray accent; Red uses a deep fill with a white label
- **Accent Intensity**: Slider from 0 to 100% under the tint row inside the same Appearance card; clicking the track jumps straight to that value, previews and swatches update live, and releasing commits. 100% keeps the certified tint and lower values mute its saturation in every theme
- **Row Font Size**: Magnifier slider in the Full and Compact footers scales row text from 11 to 17 px with live preview, and the choice is remembered across restarts. Compact header totals scale one step above the row text, and the column headers use a deeper surface in the CyberManager theme
- **Six Languages** — Full English, Spanish, German, French, Italian and Portuguese (Brazil) interface, switchable live from Settings. German, French, Italian and Portuguese have no native reviewer yet, so treat their wording as unverified.
- **Integrated Dialogs**: Wider, more readable settings, a compact modal About dialog, and update prompts that distinguish installed and available versions
- **Frameless Chrome** — DWM rounded corners and acrylic context menus and popups
- **Window Composition** — Opaque main window in both modes with Per-Monitor V2 DPI awareness; switching between Full and Compact keeps the window centered instead of sliding from a corner; `CM_OPAQUE_MAIN_WINDOW=0` restores the layered path for troubleshooting
- **Factory Reset** — Restore all application preferences to their defaults

---

## ⬇️ Installation

### Install

1. Download the [latest release](https://github.com/CyberGems/CyberManager/releases/latest)
2. Run the installer, or download `CyberManager-{version}-Portable-win-x64.zip` from the same release page and extract it. The installer asks for Administrator rights because it installs under Program Files and registers the sign-in task
3. Press `Alt+Shift+M` to toggle the window from any application

### 🛡️ Windows SmartScreen

Windows may show a SmartScreen warning the first time you run the CyberManager installer: this is an unsigned hobby app, so Windows hasn't built reputation for the file yet. This is expected; the source is public so you can inspect exactly what it does. The same can appear when launching the portable build.

To continue:

<details>
<summary><strong>See how to run the installer (step by step)</strong></summary>

Windows shows this warning for any installer without a paid code-signing certificate; it does not mean the file is unsafe. Do <strong>not</strong> click "Don't run":

1. Run the `CyberManager-Setup-{version}.exe` installer. Windows may show the blue "Windows protected your PC" dialog.

![Windows SmartScreen warning](https://cybergems.org/branding/smartscreen-warning.svg)

2. Click the small **More info** link. The expanded dialog shows your installer: `CyberManager-Setup-{version}.exe`.

![SmartScreen dialog after More info](https://cybergems.org/branding/smartscreen-runanyway.svg)

3. Click **Run anyway**. The installer starts normally.

You can verify the file independently: compare the SHA with the GitHub release, scan it on VirusTotal, or build from source. More details: [SmartScreen guide on the website](https://cybergems.org/download#smartscreen).

</details>

---

## 🧭 Using the App

CyberManager is a compact window you can toggle from any application with `Alt+Shift+M`.

1. Press `Alt+Shift+M` and click the **CPU** column to sort processes by usage.
2. Check the heatmap colours and the sparkline at the bottom to tell a spike from a constant drain.
3. Press `Alt+Shift+F1` for the floating metrics widget, or `Ctrl+1` / `Ctrl+2` / `Ctrl+3` to switch views.

Red rows mean high usage at a glance. The widget hotkey is configurable and `Alt+C` toggles compact mode.

See [How Do You Use CyberManager?](https://github.com/CyberGems/CyberManager/wiki/How-Do-You-Use) for everyday examples and the full guides.

---

## 🛠️ Tech Stack & Architecture


### System Requirements

| Requirement | Minimum |
|---|---|
| **Operating system** | Windows 10 (64-bit) or later |
| **Architecture** | x64 |
| **Processor** | Dual-core 2 GHz or equivalent |
| **Memory** | 2 GB |
| **Disk space** | ~100 MB |
| **Runtime** | .NET 10 Desktop Runtime included |
| **Privileges** | Standard user after install (installer may request Administrator) |

- **Platform:** Windows 10 / 11 (x64)
- **Framework:** .NET 10 + WPF (Native UI)
- **Architecture:** Native UI with async NT engine

```
CyberManager.slnx
├── src/CyberManager.Common/   Models, I18n catalogs, Settings
├── src/CyberManager.Core/     ProcessCollector, SystemMetricsCollector (NT API)
├── src/CyberManager.UI/       Frameless WPF, PerformanceView, SettingsView, StartupView, AboutView
└── tests/CyberManager.Tests/  Common and Core unit tests
```

### Architecture Highlights

- **NT-Native Engine** — Direct `NtQuerySystemInformation`, `NtSuspendProcess`, `NtResumeProcess` calls
- **Async Collection** — Process enumeration on thread pool with differential snapshots
- **UI Virtualization** — Only visible rows rendered in the DataGrid
- **System Metrics** — `GetSystemTimes` + `GlobalMemoryStatusEx` + `GetPerformanceInfo` for telemetry
- **Icon Extraction**: Bounded background `SHGetFileInfo` workers, a deduplicated cache, and individual image updates

### Building from Source (Developers)

Only needed if you want to work on CyberManager or build it yourself; regular users can skip this section. CyberManager needs no environment file or external service to build or run.

Requirements: Windows 10/11 (x64) and the .NET 10 SDK pinned in `global.json`. Node.js 22 is only needed for the smoke check.

```powershell
git clone https://github.com/CyberGems/CyberManager.git
cd CyberManager
dotnet build
dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj
```

`dotnet build` at the repository root also builds the test project. Before sending a change, run the checks that CI uses:

```powershell
dotnet test tests/CyberManager.Tests/CyberManager.Tests.csproj -c Release
pwsh -NoProfile -File scripts/check-i18n.ps1
node scripts/smoke.mjs
```

`--minimized` starts CyberManager hidden in the notification area; the installer uses it for the sign-in task. `CM_TOPMOST_TRACE=1` writes a temporary topmost diagnostic trace to `%TEMP%\CyberManager\topmost-trace.log`; it is a support switch, not a user setting.

### 🌍 Help translate

Found a wording issue or a better translation? Open a pull request against one language catalog in this repository. Change only the translated value, keep one language per pull request, and run the localization check before submitting. See the [translation guide](https://cybergems.org/translations/) or the [catalog path and check command](https://github.com/CyberGems/CyberManager/wiki/Languages-and-Localization).

---

## ⌨️ Keyboard Shortcuts

| Key | Action | Scope |
|---|---|---|
| `Alt+Shift+M` | Toggle CyberManager | Global |
| `Alt+Shift+F1` | Show/hide floating metrics widget (configurable) | Global |
| `Alt+C` | Toggle compact mode | Application |
| `Ctrl+1` / `Ctrl+2` / `Ctrl+3` | Switch to Processes / Performance / Settings | Application |
| `Ctrl+4` | Open Performance → Disks | Application / Widget |
| `Ctrl+5` | Open Startup | Application |
| `Ctrl+N` | Run new task, with recent-task history | Application |
| `F1` | Open About (also available from branding) | Application |
| `Alt+M` | Open More and focus its first item; navigate with arrows | Application |
| `Alt+H` | Open the Disk header menu in either layout | Application |
| `Ctrl+/` | Open the keyboard shortcuts sheet | Application |
| `Ctrl+,` | Open Configuration | Application |
| `Alt+U` | Check for updates / open available update | Application |
| `Alt+P` | Toggle always on top | Application |
| `Win+Up` / `Win+Down` | Maximize / restore or minimize (Windows gestures) | Windows |
| `Alt+F4` | Close the app, even when the X is set to minimize to the tray | Application |
| `Ctrl+F` / `Ctrl+E` | Focus search box | Application |
| `Ctrl+G` | Toggle process grouping | Application |
| `Ctrl+H` | Toggle hiding system processes | Application |
| `F5` | Refresh process list | Application |
| `Ctrl+R` | Restart selected process | Application |
| `Ctrl+P` | Pause / resume process monitoring | Application |
| `Delete` | End selected task(s) | Application |
| `Shift+Delete` | End process tree | Application |
| `Ctrl+C` | Copy process path | Application |
| `Ctrl+I` | Copy selected process information (name, path, metadata, usage) | Application |
| `Space` / `Enter` | Expand/collapse group | Application |
| `Escape` | Clear search / focus grid | Application |
| `Apps` / `Shift+F10` | Open context menu | Application |

---

## ⭐ Give CyberManager a Star

Enjoying **CyberManager**? Leave a ⭐ on GitHub to support development and help others find it.

<p align="center">
  <a href="https://github.com/CyberGems/CyberManager">
    <img src="https://cybergems.org/media/star/cybermanager-star-en.gif" alt="Give CyberManager a Star on GitHub" width="680" />
  </a>
</p>

---

## ❤️ Donate

**CyberManager** is 100% free and open source. If it helps you, please consider [donating](https://cybergems.org/donate) or [starring the repo on GitHub](https://github.com/CyberGems/CyberManager) to support continued development. [Read the full story](https://cybergems.org/about/) behind the project. Thank you! 🙏

<p align="center">
  <a href="https://github.com/sponsors/CyberGems"><img src="https://img.shields.io/badge/Sponsor-GitHub-EA4AAA?style=for-the-badge&logo=githubsponsors&logoColor=white" alt="Sponsor CyberGems on GitHub" /></a>
</p>

<p align="center">
  <a href="https://www.paypal.com/donate/?hosted_button_id=M4PY3UPJA5Y6Q"><img src="https://img.shields.io/badge/Donate-PayPal-0070BA?style=for-the-badge&logo=paypal" alt="Donate via PayPal" /></a>
</p>

<p align="center">
  <a href="https://ko-fi.com/cybergems"><img src="https://img.shields.io/badge/Support_me_on_Ko--fi-FF5E5B?style=for-the-badge&logo=ko-fi&logoColor=white" alt="Support me on Ko-fi" /></a>
</p>

<p align="center">
  <a href="https://buymeacoffee.com/cybergems"><img src="https://img.shields.io/badge/Buy%20Me%20a%20Coffee-FFDD00?style=for-the-badge&logo=buy-me-a-coffee&logoColor=black" alt="Buy Me a Coffee" /></a>
</p>

<div align="center">

<details>
<summary><b>Crypto donations (BTC, ETH, USDT, LTC, DOGE) — click to view addresses</b></summary>

| Asset | Address | QR |
|---|---|---|
| **<img src="assets/donate/btc.svg" width="18" height="18" alt="" />&nbsp;&nbsp;BTC** | <pre><code>bc1q5mxzz05nmvsheqzx7970euswta3fksxzcfzag4</code></pre> | <img src="assets/donate/qr-btc.png" width="90" height="90" alt="BTC QR" /> |
| **<img src="assets/donate/eth.svg" width="18" height="18" alt="" />&nbsp;&nbsp;ETH** | <pre><code>0x79b703Ec0f77493679Fcd280aF3b983E20c580B8</code></pre> | <img src="assets/donate/qr-eth.png" width="90" height="90" alt="ETH QR" /> |
| **<img src="assets/donate/usdt.svg" width="18" height="18" alt="" />&nbsp;&nbsp;USDT (ERC20 / BEP20)** | <pre><code>0x79b703Ec0f77493679Fcd280aF3b983E20c580B8</code></pre> | <img src="assets/donate/qr-eth.png" width="90" height="90" alt="USDT QR" /> |
| **<img src="assets/donate/usdt.svg" width="18" height="18" alt="" />&nbsp;&nbsp;USDT (TRC20)** | <pre><code>TSVbSk1HSyZ1NprCnAYiw56ECwXgH887mD</code></pre> | <img src="assets/donate/qr-usdt-tron.png" width="90" height="90" alt="USDT TRC20 QR" /> |
| **<img src="assets/donate/ltc.svg" width="18" height="18" alt="" />&nbsp;&nbsp;LTC** | <pre><code>LWGnEHgcFCE2BRkzLnsdPDD8Y8ZeDK577X</code></pre> | <img src="assets/donate/qr-ltc.png" width="90" height="90" alt="LTC QR" /> |
| **<img src="assets/donate/doge.svg" width="18" height="18" alt="" />&nbsp;&nbsp;DOGE** | <pre><code>DRJ8XKP6PiSZ2amMWDeBawkfD2Sy2WTBsy</code></pre> | <img src="assets/donate/qr-doge.png" width="90" height="90" alt="DOGE QR" /> |

> ⚠️ Send only the selected asset on the indicated network. Using the wrong network will result in permanent loss of funds.

</details>

</div>

---

## 📄 License

CyberManager is distributed under the terms of the GNU General Public License v3.0. See [LICENSE](LICENSE) for the full license text.

This project uses AI coding assistants. See [AI disclosure](AI-DISCLOSURE.md).

Copyright (C) 2026 CyberGems

---

## ❓ FAQ

For frequently asked questions, troubleshooting guides, and detailed configuration instructions, visit the [FAQ](https://github.com/CyberGems/CyberManager/wiki/FAQ) or the [online documentation](https://cybergems.org/docs/cybermanager/FAQ).

---

<div align="center" style="background:#0D0F17; border:1px solid rgba(0,255,255,0.12); border-radius:12px; padding:28px 20px; margin-top:32px;">

### Thanks for using CyberManager! 🎉

Made by [**CyberGems**](https://cybergems.org)

</div>
<p align="center">
  <a href="https://www.reddit.com/submit?url=https%3A%2F%2Fcybergems.org%2Fapps%2Fcybermanager%2F&title=CyberManager%3A%20free%20%26%20open-source%20desktop%20tool%20for%20Windows"><img src="https://img.shields.io/badge/Share_on_Reddit-FF4500?style=for-the-badge&logo=reddit&logoColor=white" alt="Share on Reddit" /></a>
  &nbsp;<a href="https://twitter.com/intent/tweet?text=CyberManager%3A%20free%20%26%20open-source%20desktop%20tool%20for%20Windows&url=https%3A%2F%2Fcybergems.org%2Fapps%2Fcybermanager%2F"><img src="https://img.shields.io/badge/Share_on_X-1DA1F2?style=for-the-badge&logo=x&logoColor=white" alt="Share on X" /></a>
  &nbsp;<a href="https://www.facebook.com/sharer/sharer.php?u=https%3A%2F%2Fcybergems.org%2Fapps%2Fcybermanager%2F"><img src="https://img.shields.io/badge/Share_on_Facebook-1877F2?style=for-the-badge&logo=facebook&logoColor=white" alt="Share on Facebook" /></a>
  &nbsp;<a href="mailto:?subject=CyberManager%3A%20free%20%26%20open-source%20desktop%20tool%20for%20Windows&body=CyberManager%3A%20free%20%26%20open-source%20desktop%20tool%20for%20Windows%20https%3A%2F%2Fcybergems.org%2Fapps%2Fcybermanager%2F"><img src="https://img.shields.io/badge/Share_by_Email-EA4335?style=for-the-badge&logo=gmail&logoColor=white" alt="Share by Email" /></a>
  &nbsp;<a href="https://t.me/share/url?url=https%3A%2F%2Fcybergems.org%2Fapps%2Fcybermanager%2F&text=CyberManager%3A%20free%20%26%20open-source%20desktop%20tool%20for%20Windows"><img src="https://img.shields.io/badge/Share_on_Telegram-26A5E4?style=for-the-badge&logo=telegram&logoColor=white" alt="Share on Telegram" /></a>
  &nbsp;<a href="https://www.linkedin.com/sharing/share-offsite/?url=https%3A%2F%2Fcybergems.org%2Fapps%2Fcybermanager%2F"><img src="https://img.shields.io/badge/Share_on_LinkedIn-0A66C2?style=for-the-badge&logo=linkedin&logoColor=white" alt="Share on LinkedIn" /></a>
</p>

---

## 🔗 See also

More free, open-source, privacy-first apps from [**CyberGems**](https://github.com/CyberGems):

| App | Description |
|:---:|---|
| 🕐&nbsp;[**CyberClock**](https://github.com/CyberGems/CyberClock#readme) | Desktop clock with analog & digital display, calendar, timer, stopwatch and relaxation module. |
| 📢&nbsp;[**CyberFeeds**](https://github.com/CyberGems/CyberFeeds#readme) | High-performance, local-first RSS and Atom reader built for speed, privacy and clean reading. |
| 🚀&nbsp;[**CyberLauncher**](https://github.com/CyberGems/CyberLauncher#readme) | Windows application launcher with hot corners, scheduler, system monitor and integrated terminal. |
| 📝&nbsp;[**CyberNotes**](https://github.com/CyberGems/CyberNotes#readme) | Privacy-focused note-taking app with rich text, folders, tabs and bcrypt-protected local storage. |
| ⚡&nbsp;[**CyberPaste**](https://github.com/CyberGems/CyberPaste#readme) | Privacy-first clipboard manager for text, code, images, HTML and files. |
| 📸&nbsp;[**CyberSnap**](https://github.com/CyberGems/CyberSnap#readme) | Screen capture and annotation suite with vector tools, high-speed OCR, screen recording and color picker. |
| ⭐&nbsp;[**CyberTray**](https://github.com/CyberGems/CyberTray#readme) | High-performance tray launcher with hotspots, system monitoring, process manager and a searchable shelf for apps, files and links. |
| 💫&nbsp;[**CyberViewer**](https://github.com/CyberGems/CyberViewer#readme) | Full-featured image viewer and editor engineered for casual and power users. |
| 🛡️&nbsp;[**CyberWall**](https://github.com/CyberGems/CyberWall#readme) | User-friendly Windows firewall with real-time per-app rules powered by the WFP kernel engine. |

➡️ **[Browse all apps at cybergems.org](https://cybergems.org)**
