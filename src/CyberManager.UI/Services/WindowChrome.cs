using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;
using System.Windows.Threading;

namespace CyberManager.UI.Services;

public static class CyberManagerWindowChrome
{
    private static readonly DependencyProperty CornerRefreshProperty = DependencyProperty.RegisterAttached(
        "CornerRefresh", typeof(Action), typeof(CyberManagerWindowChrome));

    internal static void RefreshRounded(Window window) => (window.GetValue(CornerRefreshProperty) as Action)?.Invoke();

    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;
    private const int DWMWCP_DONOTROUND = 1;

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int sz);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRoundRectRgn(int x1,int y1,int x2,int y2,int cx,int cy);
    [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool r);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect bounds);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    public static void Apply(Window w, double radius = 12)
    {
        bool canResize = w.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip;
        WindowChrome.SetWindowChrome(w, new WindowChrome
        {
            CaptionHeight = 0,
            // A WindowChrome region prevents Windows 11 from drawing native corners/shadows.
            CornerRadius = new CornerRadius(!w.AllowsTransparency && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) ? 0 : radius),
            GlassFrameThickness = new Thickness(0),
            ResizeBorderThickness = canResize ? new Thickness(8, 0, 8, 8) : new Thickness(0),
            UseAeroCaptionButtons = false
        });
        if (canResize)
        {
            WorkAreaMaximize.Attach(w);
        }
        ApplyRounded(w, radius);
    }

    private static void ApplyRounded(Window w, double radius)
    {
        void Do()
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            if (OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))
            {
                int pref = WorkAreaMaximize.IsFilled(w) ? DWMWCP_DONOTROUND : DWMWCP_ROUND;
                if (!w.AllowsTransparency) _ = SetWindowRgn(hwnd, IntPtr.Zero, true);
                var result = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
                if (result >= 0) return;
                System.Diagnostics.Debug.WriteLine($"Native corner preference unavailable ({result:X8}); using a window region.");
            }
            if (WorkAreaMaximize.IsFilled(w))
            {
                _ = SetWindowRgn(hwnd, IntPtr.Zero, true);
                return;
            }
            // DPI changes need not change ActualWidth/Height in DIPs. Use the HWND's
            // current physical bounds after WPF applies the suggested DPI rectangle.
            if (!GetWindowRect(hwnd, out var bounds)) return;
            int width = bounds.Right - bounds.Left;
            int height = bounds.Bottom - bounds.Top;
            if (width <= 0 || height <= 0) return;
            var dpi = GetDpiForWindow(hwnd);
            if (dpi == 0) return;
            int d = (int)Math.Round(radius * 2 * dpi / 96.0);
            var rgn = CreateRoundRectRgn(0,0,width+1,height+1,d,d);
            if (rgn != IntPtr.Zero && SetWindowRgn(hwnd, rgn, true) == 0) DeleteObject(rgn);
        }
        var pending = false;
        var closed = false;
        void Queue()
        {
            if (pending || closed) return;
            pending = true;
            // Let WindowChrome, layout and WorkAreaMaximize finish before updating corners.
            w.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                pending = false;
                if (!closed) Do();
            }));
        }
        w.SourceInitialized += (_, _) => Queue();
        w.SizeChanged += (_, _) => Queue();
        w.DpiChanged += (_, _) => Queue();
        w.SetValue(CornerRefreshProperty, (Action)Queue);
        w.Closed += (_, _) =>
        {
            closed = true;
            w.ClearValue(CornerRefreshProperty);
        };
    }
}
