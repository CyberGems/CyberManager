# Windows services

## Scope

Services lists local Windows user-mode services available to the current account, with their display name, internal name, state, PID and startup type. Selecting a row reads the executable, account and dependencies. Windows supplies service names and descriptions in its installed language.

- Search display names, internal names and descriptions, or enter an exact PID. Ctrl+F or Ctrl+E focuses search; F5 reads the current states immediately.
- Filter running, stopped, paused or changing services.
- Use **Go to process** to find the host process. The process list's single-process context menu opens Services filtered to that PID; **Show all** removes that filter.
- **More options** contains **Go to process**, **Open Windows Services** and **Search online**. Opening Services launches the local Windows console; searching sends the selected service's internal and display names to Google in your default browser. Search remains available for stopped services.
- Right-click a service for these commands plus **Start**, **Stop** and **Restart**. The menu targets the clicked row and enables actions according to its current state; keyboard context-menu access uses the selected service. Control actions retain the same confirmations as the toolbar.
- Drivers, remote computers, startup-type changes and bulk service actions are outside this first version.

A process can host several services. CyberManager links to that process instead of attributing all of its CPU or memory usage to each service.

## Control actions

Start, stop and restart always require confirmation and show Cancel. Windows confirms completion; pending states and errors are not reported as success.

If Windows denies permission, CyberManager offers to request administrator permission for that action through one UAC prompt. The main application stays at its existing privilege level.

- Only eligible states expose their corresponding actions. Disabled services cannot be started here, and services that do not accept stop cannot be stopped or restarted.
- Active dependent services block stop and restart. Their names are shown; CyberManager does not stop them automatically. Windows enforces this rule again when accepting the request.
- A state wait lasts up to 30 seconds. A timeout means the request may still be in progress; inspect the actual state before retrying.
- Requests already accepted by Windows can continue after you hide the tab. Hiding the tab suspends periodic monitoring, not an operation already sent to Windows.

## Refresh and cost

The tab enumerates states in the background every two seconds while visible. Switching tabs, entering compact mode, minimizing, hiding or closing the window stops periodic sampling. Existing rows and unchanged cell values are retained; the default view is not rebuilt just because a state changed.

Configuration and descriptions are cached for up to one minute. Newly appearing services are read immediately, removed services leave the cache, and selecting a row reads its executable, account and current dependencies again.

## Measurements

On 2026-12-15, the controlled Release comparison on Windows 10 used 311 services, eight logical processors, the Light theme and a 1084 × 700 DIP window at 150% scaling. Both fresh runs opened directly in Services with the normal profile.

After 30 seconds of settling, native process counters sampled CPU and memory for 30 seconds. The interface inspector was disconnected for both runs.

| Same service table | CPU, whole machine | Resident memory | Private committed memory |
|---|---:|---:|---:|
| Frozen after its initial read | 0.48% | 198.63 MiB | 142.11 MiB |
| Sampling every two seconds | 0.63% | 200.44 MiB | 144.37 MiB |
| Observed difference | +0.15 percentage points | +1.80 MiB | +2.26 MiB |

These stationary-view measurements support enabling visible-only monitoring. They describe the polling increment over an already loaded table; other visited views can retain their own data and icons. Service control operations and the temporary elevation helper are not included.

An isolated collector run made 300 cached reads: 1.51 ms mean elapsed time, 0.99 ms of process CPU and approximately 108 KiB of managed allocations per read.

At one read every two seconds on eight logical processors, that CPU time corresponds to about 0.006% of the machine. The first uncached read took 308 ms in that harness, including initial setup; it runs off the UI thread in the application.

Earlier navigation and inspection runs had transient CPU spikes. Their averages did not isolate the polling increment, so they are retained locally as diagnostics rather than used for the decision above. The first direct-start pair with prior inspection averaged 4.18% frozen and 4.26% active; a later active sample fell to 0.63%.

To reproduce the equivalent-table comparison, build Release and launch exactly one instance with `CYBERMANAGER_SERVICES_MEASURE=frozen` or `CYBERMANAGER_SERVICES_MEASURE=active`.

This explicit diagnostic option requires completed onboarding and a full-window profile. It bypasses the initial process view and the start-minimized preference for that run. Unset the variable afterwards; it does not create a saved setting.

Raw counters, the isolated harness and machine-specific details remain in the local test-results folders. The ordinary interface always samples every two seconds while visible.
