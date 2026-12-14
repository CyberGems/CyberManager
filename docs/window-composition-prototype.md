# Window composition prototype

[Español](window-composition-prototype.es.md)

The main window has an opt-in opaque HWND experiment. It retains the existing content, theme resources, custom title bar and `WindowChrome`. The normal launch remains unchanged. CyberManager continues to appear in its own process list.

## Activation

Close the running CyberManager instance first. From the repository root in PowerShell:

```powershell
$env:CM_OPAQUE_MAIN_WINDOW = '1'
dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj
```

Only the exact value `1` enables the experiment, before the native window handle is created. The variable is not a saved preference and cannot switch composition while the window is open. To return to the current composition, close the app and launch again with the variable removed:

```powershell
Remove-Item Env:CM_OPAQUE_MAIN_WINDOW -ErrorAction SilentlyContinue
dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj
```

The experiment affects the main window in both full and compact modes. Dialogs, menus and the separate widget keep their existing composition. Native corner handling still belongs to the shared `WindowChrome` service; rendering on another Windows version needs its own visual review.

## Measurement

Use the same Release executable for both cases. Build once, then start one instance at a time with the environment variable set to `0` or `1`. Do not compare Debug against Release or leave the installed app running alongside the prototype.

1. Keep the normal profile, refresh interval, filters, visible columns, widget state, theme, monitor, DPI and window dimensions identical.
2. Wait at least 50 seconds so the 60-sample history fills at the default 800 ms refresh interval. Keep the process view active and detection running.
3. Activate the window, disconnect inspectors, then sample without builds, tests, captures or UI Automation running concurrently.
4. Run the command below from a separate PowerShell session. Use a fresh label for each run and replace `{pid}` with the main app PID.
5. Repeat in A/B/B/A order, then repeat the comparison maximized if that workload matters. Treat scrolling or performance-summary scenarios as separate workloads.

```powershell
./scripts/measure-window-composition.ps1 -TargetPid {pid} -Label layered-normal-a1 -Seconds 30
```

The script reads process CPU time and resident/private memory once per second. CPU is normalized across logical processors. It also records system CPU, native client dimensions, DPI and the actual `WS_EX_LAYERED` flag. A sample is marked non-comparable if foreground status, minimization or geometry changes during collection.

Results stay in the ignored `tests/CyberManager.Tests/TestResults/window-composition/` directory. Compare the geometry and composition flags between runs, not just the averages. Stable foreground and geometry do not eliminate background-load variability; report inconclusive results honestly. Do not publish raw machine diagnostics without the maintainer's permission.

## Integration decision

This is a diagnostic prototype, not a default-mode migration. A production switch requires a repeatable benefit and visual/interaction review on supported Windows versions, including resizing, maximize/restore, DPI transitions and modal ownership. The six shipped locales need no new interface strings for this internal switch.
