# Window composition and DPI

[Español](window-composition-prototype.es.md)

The main window uses opaque HWND composition by default. It retains the existing content, theme resources, custom title bar and `WindowChrome`. CyberManager continues to appear in its own process list. The executable manifest enables Per-Monitor V2 DPI awareness for the application.

## Activation

No switch is needed for the default opaque mode. From the repository root in PowerShell:

```powershell
dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj
```

For comparison or troubleshooting, close the running instance and launch the legacy layered composition with the exact value `0`:

```powershell
$env:CM_OPAQUE_MAIN_WINDOW = '0'
dotnet run --project src/CyberManager.UI/CyberManager.UI.csproj
```

Remove the variable and restart to restore the default; `1` also selects opaque composition. The variable is not a saved preference and cannot switch composition while the window is open. Both full and compact modes use the main HWND. Dialogs, menus and the separate widget retain their existing composition.

## Visual differences

- Content, themes, accent colors, row scale and the custom title bar retain their design.
- Windows 10 retains the rounded window region. Its physical dimensions and radius update when DPI changes.
- Windows 11 uses the system corner preference without a manual region that would block native rounding. Corner smoothing and the exterior shadow can differ from Windows 10; DWM can suppress rounding by policy, for example in remote or virtual sessions.
- WPF redraws text and controls for each monitor's DPI instead of relying on system-DPI bitmap scaling. A window that grows beyond the destination work area is fitted back inside it.
- About's blur and internal alpha blending remain available. Opaque HWND composition does not remove opacity effects inside WPF content or change popup composition.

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

## Compatibility review

Review both Windows 10's region path and Windows 11's native DWM path, including resizing, maximize/restore, 125%/150% DPI transitions and modal ownership. Automated HWND tests cover both composition choices and all three themes; a CI server is not a substitute for reviewing native corners and shadows on a Windows 11 desktop. The six shipped locales need no new interface strings for the diagnostic override.

References: [Microsoft's native corner guidance](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-rounded-corners), [per-monitor DPI](https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows).
