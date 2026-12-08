using Microsoft.Win32;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace CyberManager.UI.Services;

/// <summary>
/// Keeps a pinned window inside the topmost band for the whole session.
///
/// Windows can silently drop a window out of that band after lock/unlock, full-screen apps,
/// display changes or shell z-order resets, which is why "always on top" stops working after a
/// few hours. The guard follows the window's Topmost property and reasserts the band when the
/// window is shown, after a session unlock and after a display change, plus a watchdog while it
/// is pinned: one style check every 2 s.
///
/// Two different failures are corrected:
///   - the style itself was lost: reapply the band immediately;
///   - a foreign topmost window was created later and sits above a window that still keeps the
///     style. The widget stayed covered until it was hidden and shown again, which read as
///     "the widget lost always-on-top hours later". The guard now reasserts the head of the
///     topmost band in that case, but never over its own windows (dialogs, the tray tip, the
///     main window): those are excluded so they can stay in front while they are open.
/// </summary>
public sealed class TopmostGuard
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;

    private static readonly IntPtr HwndTopmost = new IntPtr(-1);
    private static readonly TimeSpan WatchdogInterval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// How long to wait before judging a foreign-cover reassertion. A window that belongs on
    /// top for a moment (a notification, a tray menu, a capture overlay) must not pull the
    /// pinned window over itself; only a cover that survives this long is treated as stuck.
    /// Ten seconds keeps every short-lived overlay out of the way.
    /// </summary>
    private static readonly TimeSpan ForeignCoverGrace = TimeSpan.FromSeconds(10);

    // GetWindowLongW instead of GetWindowLongPtrW: WS_EX_TOPMOST lives in the low 32 bits and
    // this entry point exists on both x86 and x64.
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    private readonly Window _window;
    private readonly DispatcherTimer _watchdog;
    private readonly DependencyPropertyDescriptor? _topmostDescriptor;
    private readonly ForeignCoverPolicy _coverPolicy = new(ForeignCoverGrace);
    private bool _detached;

    public TopmostGuard(Window window)
    {
        _window = window;

        _watchdog = new DispatcherTimer { Interval = WatchdogInterval };
        _watchdog.Tick += (_, _) => Ensure();

        // Following the property instead of requiring callers to notify the guard means a new
        // surface only creates the guard once; any Topmost change starts or stops the watchdog.
        _topmostDescriptor = DependencyPropertyDescriptor.FromProperty(Window.TopmostProperty, typeof(Window));
        _topmostDescriptor?.AddValueChanged(window, OnTopmostChanged);

        window.IsVisibleChanged += OnIsVisibleChanged;
        window.Closed += OnClosed;

        // Static events: release them in Detach or they keep the guard (and its window) alive
        // for the rest of the process.
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        UpdateWatchdog();
    }

    /// <summary>
    /// Keeps the window at the head of the topmost band. The band is reapplied when the style was
    /// lost, and also when a foreign topmost window has been covering it for longer than
    /// <see cref="ForeignCoverGrace"/>, which is the real-world "lost always-on-top hours later"
    /// case. A transient overlay (a notification, a capture tool) is ignored because it clears
    /// inside the grace period, and our own topmost windows are never climbed over.
    /// </summary>
    public void Ensure(string reason = "watchdog")
    {
        if (_detached || !_window.Topmost || !_window.IsVisible) return;

        var hwnd = new WindowInteropHelper(_window).Handle;
        if (hwnd == IntPtr.Zero) return;

        var lostBand = (GetWindowLong(hwnd, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0;
        var foreignCover = !lostBand && TopmostTrace.IsCoveredByForeignTopmost(hwnd);
        var reasserted = _coverPolicy.ShouldReassert(lostBand, foreignCover, DateTime.UtcNow);

        if (reasserted)
        {
            Reassert(hwnd);
        }

        // Temporary diagnostic for the pinned-widget report; no-op unless CM_TOPMOST_TRACE is set.
        TopmostTrace.Check(_window, hwnd, reason, reasserted);
    }

    private static void Reassert(IntPtr hwnd) =>
        SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    /// <summary>
    /// Releases the window subscriptions. The guard detaches itself when the window closes, so
    /// callers do not need to own its lifetime.
    /// </summary>
    public void Detach()
    {
        if (_detached) return;
        _detached = true;

        _watchdog.Stop();
        _topmostDescriptor?.RemoveValueChanged(_window, OnTopmostChanged);
        _window.IsVisibleChanged -= OnIsVisibleChanged;
        _window.Closed -= OnClosed;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
    }

    private void OnTopmostChanged(object? sender, EventArgs e) => UpdateWatchdog();

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_window.IsVisible)
        {
            // Show may place its own z-order after this notification, so check both immediately
            // and once the window is mapped. Both checks are style-only no-ops when the band is
            // still present.
            Ensure("shown");
            _window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => Ensure("shown-post")));
        }

        UpdateWatchdog();
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionUnlock) PostEnsure("session-unlock");
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => PostEnsure("display-settings");

    /// <summary>SystemEvents can call back off the UI thread, so hop to the window's dispatcher.</summary>
    private void PostEnsure(string reason)
    {
        if (_detached || _window.Dispatcher.HasShutdownStarted) return;
        _window.Dispatcher.BeginInvoke(new Action(() => Ensure(reason)));
    }

    private void OnClosed(object? sender, EventArgs e) => Detach();

    private void UpdateWatchdog()
    {
        if (_detached)
        {
            _watchdog.Stop();
            return;
        }

        if (_window.Topmost && _window.IsVisible)
        {
            Ensure();
            if (!_watchdog.IsEnabled) _watchdog.Start();
        }
        else
        {
            _watchdog.Stop();
        }
    }
}
