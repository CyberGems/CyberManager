using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace CyberManager.UI.Services;

/// <summary>
/// Monitor geometry helpers shared by the main window and the floating widget. WPF works in
/// device-independent units while the Win32 monitor APIs work in physical pixels, so every
/// conversion goes through the composition target of the window being placed. This keeps a
/// saved position usable when monitors are unplugged, rearranged or run at a different DPI.
/// </summary>
public static class MonitorPlacement
{
    private const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    // MONITORINFOEXW. The Unicode CharSet is what sizes szDevice as 32 wide characters (64
    // bytes); without it cbSize is 32 bytes short and GetMonitorInfoW rejects the struct.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref NativeRect rect, IntPtr data);

    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo monitorInfo);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfoEx(IntPtr hMonitor, ref MonitorInfoEx monitorInfo);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    /// <summary>The work area of the primary monitor, in device-independent units.</summary>
    public static Rect PrimaryWorkArea => SystemParameters.WorkArea;

    /// <summary>
    /// True when the given device-independent point falls inside a monitor. Used to detect a
    /// saved position that no longer points at any display.
    /// </summary>
    public static bool IsPointOnAnyMonitor(Visual? reference, double left, double top)
    {
        if (!double.IsFinite(left) || !double.IsFinite(top)) return false;

        var devicePoint = ToDevice(reference, left, top);

        var result = false;
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
            (IntPtr hMonitor, IntPtr hdc, ref NativeRect rect, IntPtr data) =>
            {
                if (devicePoint.X >= rect.Left && devicePoint.X < rect.Right &&
                    devicePoint.Y >= rect.Top && devicePoint.Y < rect.Bottom)
                {
                    result = true;
                    return false;
                }

                return true;
            },
            IntPtr.Zero);
        return result;
    }

    /// <summary>Work area of the monitor the window currently sits on, in device-independent units.</summary>
    public static Rect GetNearestWorkArea(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd != IntPtr.Zero)
        {
            var area = TryGetWorkArea(window, MonitorFromWindow(hwnd, MonitorDefaultToNearest));
            if (area.HasValue) return area.Value;
        }

        return PrimaryWorkArea;
    }

    /// <summary>
    /// Device name of the monitor the window currently sits on, such as <c>\\.\DISPLAY2</c>.
    /// This is the stable key for per-monitor preferences: the handle is not stable across
    /// sessions, but the device name is. Returns null when the handle or the name is unavailable.
    /// </summary>
    public static string? GetMonitorName(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return null;

        return TryGetMonitorName(MonitorFromWindow(hwnd, MonitorDefaultToNearest));
    }

    /// <summary>
    /// Device name of the monitor nearest an arbitrary point, in device-independent units. Used
    /// when a saved position is restored before the window has an HWND.
    /// </summary>
    public static string? GetMonitorNameForPoint(Visual? reference, double left, double top)
    {
        var devicePoint = ToDevice(reference, left, top);
        var monitor = MonitorFromPoint(
            new NativePoint
            {
                X = (int)Math.Round(devicePoint.X),
                Y = (int)Math.Round(devicePoint.Y)
            },
            MonitorDefaultToNearest);

        return TryGetMonitorName(monitor);
    }

    /// <summary>
    /// Resolution of the monitor the window sits on, in physical pixels as <c>1920x1080</c>. Used
    /// as a fallback key so two identical displays can share a layout without being configured
    /// separately. Physical pixels, not DIPs, so the key does not move with the scaling setting.
    /// </summary>
    public static string? GetMonitorSize(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return null;

        return TryGetMonitorSize(MonitorFromWindow(hwnd, MonitorDefaultToNearest));
    }

    /// <summary>Resolution of the monitor nearest a point, in device-independent units.</summary>
    public static string? GetMonitorSizeForPoint(Visual? reference, double left, double top)
    {
        var devicePoint = ToDevice(reference, left, top);
        var monitor = MonitorFromPoint(
            new NativePoint
            {
                X = (int)Math.Round(devicePoint.X),
                Y = (int)Math.Round(devicePoint.Y)
            },
            MonitorDefaultToNearest);

        return TryGetMonitorSize(monitor);
    }

    private static string? TryGetMonitorSize(IntPtr monitor)
    {
        if (monitor == IntPtr.Zero) return null;

        var monitorInfo = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref monitorInfo)) return null;

        var width = monitorInfo.Monitor.Right - monitorInfo.Monitor.Left;
        var height = monitorInfo.Monitor.Bottom - monitorInfo.Monitor.Top;
        return width > 0 && height > 0 ? $"{width}x{height}" : null;
    }

    private static string? TryGetMonitorName(IntPtr monitor)
    {
        if (monitor == IntPtr.Zero) return null;

        var monitorInfo = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
        if (!GetMonitorInfoEx(monitor, ref monitorInfo)) return null;

        var name = monitorInfo.DeviceName;
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    /// <summary>
    /// Top-left corner of the monitor containing a physical-pixel point, in physical pixels.
    /// WPF creates a popup window on the monitor of its placement target; creating a hidden
    /// placement target at this origin makes the popup open at that monitor's DPI instead of
    /// the primary monitor's.
    /// </summary>
    public static (int X, int Y)? GetMonitorOriginForDevicePoint(int deviceX, int deviceY)
    {
        var monitor = MonitorFromPoint(
            new NativePoint { X = deviceX, Y = deviceY },
            MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero) return null;

        var monitorInfo = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref monitorInfo)) return null;

        return (monitorInfo.Monitor.Left, monitorInfo.Monitor.Top);
    }

    /// <summary>
    /// Work area of the monitor nearest a physical-pixel point, in physical pixels. A window
    /// placed from these values does not depend on the DPI of the monitor it happened to be
    /// created on, which is unknown before the window is shown.
    /// </summary>
    public static Int32Rect? GetWorkAreaPixelsForDevicePoint(int deviceX, int deviceY)
    {
        var monitor = MonitorFromPoint(
            new NativePoint { X = deviceX, Y = deviceY },
            MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero) return null;

        var monitorInfo = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref monitorInfo)) return null;

        var width = monitorInfo.Work.Right - monitorInfo.Work.Left;
        var height = monitorInfo.Work.Bottom - monitorInfo.Work.Top;
        return width > 0 && height > 0
            ? new Int32Rect(monitorInfo.Work.Left, monitorInfo.Work.Top, width, height)
            : null;
    }

    /// <summary>
    /// True when the window sits on the monitor whose work area is given, in physical pixels.
    /// </summary>
    public static bool IsWindowOnWorkArea(IntPtr hwnd, Int32Rect workAreaPixels)
    {
        if (hwnd == IntPtr.Zero) return false;
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero) return false;

        var monitorInfo = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref monitorInfo)) return false;

        return monitorInfo.Work.Left == workAreaPixels.X &&
               monitorInfo.Work.Top == workAreaPixels.Y &&
               monitorInfo.Work.Right == workAreaPixels.X + workAreaPixels.Width &&
               monitorInfo.Work.Bottom == workAreaPixels.Y + workAreaPixels.Height;
    }

    /// <summary>Moves a window to a physical-pixel origin without changing its size or z-order.</summary>
    public static void MoveWindowPhysical(IntPtr hwnd, int leftPx, int topPx)
    {
        if (hwnd == IntPtr.Zero) return;
        SetWindowPos(hwnd, IntPtr.Zero, leftPx, topPx, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate);
    }

    /// <summary>
    /// Work area of the monitor containing a physical-pixel point, in device-independent units.
    /// Used when the point comes from Win32, such as the tray icon rectangle.
    /// </summary>
    public static Rect GetWorkAreaForDevicePoint(Visual? reference, int deviceX, int deviceY)
    {
        var monitor = MonitorFromPoint(
            new NativePoint { X = deviceX, Y = deviceY },
            MonitorDefaultToNearest);
        return TryGetWorkArea(reference, monitor) ?? PrimaryWorkArea;
    }

    /// <summary>
    /// Work area of the monitor nearest the given point, in device-independent units. When the
    /// point lies outside every display the closest one wins, which is what brings a stale saved
    /// position back on screen.
    /// </summary>
    public static Rect GetWorkAreaForPoint(Visual? reference, double left, double top)
    {
        var devicePoint = ToDevice(reference, left, top);
        var monitor = MonitorFromPoint(
            new NativePoint
            {
                X = (int)Math.Round(devicePoint.X),
                Y = (int)Math.Round(devicePoint.Y)
            },
            MonitorDefaultToNearest);

        return TryGetWorkArea(reference, monitor) ?? PrimaryWorkArea;
    }

    /// <summary>
    /// Clamps a window position so the whole window fits inside the work area of the nearest
    /// monitor, leaving the given margin around it. Returns the position that should be applied.
    /// </summary>
    public static (double Left, double Top) ClampToNearestMonitor(
        Window window,
        double left,
        double top,
        double margin = 0)
    {
        var area = GetWorkAreaForPoint(window, left, top);
        if (area.Width <= 0 || area.Height <= 0) return (left, top);

        var width = ResolveDimension(window.ActualWidth, window.Width);
        var height = ResolveDimension(window.ActualHeight, window.Height);

        var minLeft = area.Left + margin;
        var minTop = area.Top + margin;
        var maxLeft = Math.Max(minLeft, area.Right - width - margin);
        var maxTop = Math.Max(minTop, area.Bottom - height - margin);

        return (
            Math.Clamp(double.IsFinite(left) ? left : minLeft, minLeft, maxLeft),
            Math.Clamp(double.IsFinite(top) ? top : minTop, minTop, maxTop));
    }

    /// <summary>
    /// Prefers the measured size and falls back to the requested one. A window using
    /// <c>SizeToContent</c> reports NaN as its requested height before it is measured.
    /// </summary>
    private static double ResolveDimension(double actual, double requested)
    {
        if (double.IsFinite(actual) && actual > 0) return actual;
        if (double.IsFinite(requested) && requested > 0) return requested;
        return 0;
    }

    private static Rect? TryGetWorkArea(Visual? reference, IntPtr monitor)
    {
        if (monitor == IntPtr.Zero) return null;

        var monitorInfo = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref monitorInfo)) return null;

        var topLeft = FromDevice(reference, new Point(monitorInfo.Work.Left, monitorInfo.Work.Top));
        var bottomRight = FromDevice(reference, new Point(monitorInfo.Work.Right, monitorInfo.Work.Bottom));
        return new Rect(topLeft, bottomRight);
    }

    private static Point ToDevice(Visual? reference, double x, double y)
    {
        var transform = reference is not null
            ? PresentationSource.FromVisual(reference)?.CompositionTarget?.TransformToDevice ?? Matrix.Identity
            : Matrix.Identity;
        return transform.Transform(new Point(x, y));
    }

    private static Point FromDevice(Visual? reference, Point point)
    {
        var transform = reference is not null
            ? PresentationSource.FromVisual(reference)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity
            : Matrix.Identity;
        return transform.Transform(point);
    }
}
