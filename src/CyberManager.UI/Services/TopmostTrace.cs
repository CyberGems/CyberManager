using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;

namespace CyberManager.UI.Services;

/// <summary>
/// TEMPORARY diagnostic for the "pinned widget ends up behind another window" report.
///
/// Launch CyberManager with <c>CM_TOPMOST_TRACE=1</c> and the guard appends one line to
/// <c>%TEMP%\CyberManager\topmost-trace.log</c> whenever the window covering the guarded window
/// changes. It distinguishes a foreign topmost window from one of our own topmost dialogs and
/// from the loss of the style itself. It never changes z-order. Remove it once the cause of the
/// report is confirmed.
/// </summary>
internal static class TopmostTrace
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const uint GW_HWNDPREV = 3;

    private static readonly bool Enabled = IsEnabled();
    private static readonly string LogPath = Path.Combine(Path.GetTempPath(), "CyberManager", "topmost-trace.log");
    private static readonly ConditionalWeakTable<Window, TraceState> States = new();
    private static readonly object WriteLock = new();

    public static void Check(Window window, IntPtr hwnd, string reason, bool reasserted)
    {
        if (!Enabled) return;

        try
        {
            var above = FindCoveringWindow(hwnd, out var aboveProcessId);

            var state = above == IntPtr.Zero
                ? "top"
                : !HasTopmostStyle(above) ? "behind-normal"
                : aboveProcessId == Environment.ProcessId ? "behind-own-topmost"
                : "behind-topmost";

            // One line per transition, plus every time the style had to be reasserted, so a
            // healthy window does not fill the log every 2 s.
            var entry = States.GetOrCreateValue(window);
            if (entry.LastState == state && !reasserted) return;
            entry.LastState = state;

            WriteLine(window, hwnd, reason, reasserted, state, above);
        }
        catch
        {
            // A diagnostic must never affect the window it observes.
        }
    }

    /// <summary>
    /// True when a topmost window from another process covers the guarded window. Our own
    /// topmost surfaces (dialogs, the tray tip, the main window) are excluded so the guard can
    /// leave them in front, and a window that merely lost the style is handled separately.
    /// </summary>
    internal static bool IsCoveredByForeignTopmost(IntPtr hwnd)
    {
        try
        {
            var above = FindCoveringWindow(hwnd, out var aboveProcessId);
            return above != IntPtr.Zero
                && HasTopmostStyle(above)
                && aboveProcessId != Environment.ProcessId;
        }
        catch
        {
            // Never make a z-order decision on a failed probe.
            return false;
        }
    }

    private static IntPtr FindCoveringWindow(IntPtr hwnd, out int processId)
    {
        processId = 0;
        if (!GetWindowRect(hwnd, out var ours)) return IntPtr.Zero;

        // The first visible, non-minimized window above us that intersects our rectangle is the
        // one the user actually sees covering the widget.
        for (var current = GetWindow(hwnd, GW_HWNDPREV);
             current != IntPtr.Zero;
             current = GetWindow(current, GW_HWNDPREV))
        {
            if (!IsWindowVisible(current) || IsIconic(current)) continue;
            if (!GetWindowRect(current, out var rect)) continue;
            if (rect.Right <= rect.Left || rect.Bottom <= rect.Top) continue;
            if (!Intersects(ours, rect)) continue;

            _ = GetWindowThreadProcessId(current, out var pid);
            processId = unchecked((int)pid);
            return current;
        }

        return IntPtr.Zero;
    }

    private static bool Intersects(RECT a, RECT b) =>
        a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    private static void WriteLine(Window window, IntPtr hwnd, string reason, bool reasserted, string state, IntPtr above)
    {
        var line = new StringBuilder()
            .Append(DateTimeOffset.Now.ToString("O"))
            .Append(" type=").Append(window.GetType().Name)
            .Append(" window=\"").Append(Escape(window.Title)).Append('"')
            .Append(" hwnd=0x").Append(hwnd.ToInt64().ToString("X", CultureInfo.InvariantCulture))
            .Append(" reason=").Append(reason)
            .Append(" reasserted=").Append(reasserted ? "true" : "false")
            .Append(" state=").Append(state);

        if (above != IntPtr.Zero)
        {
            _ = GetWindowThreadProcessId(above, out var pid);
            line.Append(" above=\"").Append(Escape(TitleOf(above))).Append('"')
                .Append(" class=").Append(ClassNameOf(above))
                .Append(" pid=").Append(pid)
                .Append(" topmost=").Append(HasTopmostStyle(above) ? "true" : "false");
        }

        line.Append(" fg=\"").Append(Escape(TitleOf(GetForegroundWindow()))).Append('"');

        Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
        lock (WriteLock)
        {
            File.AppendAllText(LogPath, line.AppendLine().ToString());
        }
    }

    private static string TitleOf(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return string.Empty;

        var buffer = new char[256];
        var length = GetWindowTextW(hwnd, buffer, buffer.Length);
        return length > 0 ? new string(buffer, 0, length) : string.Empty;
    }

    private static string ClassNameOf(IntPtr hwnd)
    {
        var buffer = new char[128];
        var length = GetClassNameW(hwnd, buffer, buffer.Length);
        return length > 0 ? new string(buffer, 0, length) : string.Empty;
    }

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        var singleLine = value.Replace('\r', ' ').Replace('\n', ' ').Replace('"', '\'');
        return singleLine.Length <= 60 ? singleLine : string.Concat(singleLine.AsSpan(0, 60), "…");
    }

    private static bool HasTopmostStyle(IntPtr hwnd) =>
        (GetWindowLongW(hwnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;

    private static bool IsEnabled()
    {
        var value = Environment.GetEnvironmentVariable("CM_TOPMOST_TRACE");
        return !string.IsNullOrWhiteSpace(value)
            && value != "0"
            && !value.Equals("false", StringComparison.OrdinalIgnoreCase);
    }

    private sealed class TraceState
    {
        public string? LastState;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLongW(IntPtr hwnd, int index);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(IntPtr hwnd, [Out] char[] text, int count);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(IntPtr hwnd, [Out] char[] text, int count);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
}
