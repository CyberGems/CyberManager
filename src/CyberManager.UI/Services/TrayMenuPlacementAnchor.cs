using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace CyberManager.UI.Services;

/// <summary>
/// Hidden window used as the placement target of the tray context menu. WPF builds a popup's
/// window on the monitor of its placement target and ignores the DPI change that arrives when
/// the popup is shown on a monitor with a different scale. With no placement target the popup
/// was built at (0, 0), the primary monitor, so on a mixed-DPI desktop the root menu kept the
/// primary monitor's scale and looked smaller than its submenus when it opened on another
/// monitor. Creating this anchor at the origin of the monitor under the cursor makes WPF build
/// the popup there, at that monitor's DPI, and the submenus inherit the same scale.
/// </summary>
internal sealed class TrayMenuPlacementAnchor : IDisposable
{
    private const int WsPopup = unchecked((int)0x80000000);
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    [DllImport("user32.dll")]
    private static extern int GetDpiForWindow(IntPtr hwnd);

    private readonly HwndSource _source;
    private bool _disposed;

    private TrayMenuPlacementAnchor(HwndSource source, UIElement target, double dpiScale)
    {
        _source = source;
        Target = target;
        DpiScale = dpiScale;
    }

    /// <summary>Element assigned to the context menu's PlacementTarget.</summary>
    public UIElement Target { get; }

    /// <summary>
    /// DPI scale of the anchor's monitor. The popup inherits this scale, so screen coordinates
    /// converted with it match the device pixels the popup is positioned in.
    /// </summary>
    public double DpiScale { get; }

    /// <summary>Handle of the hidden anchor window, or zero when creation failed.</summary>
    public IntPtr Handle => _disposed ? IntPtr.Zero : _source.Handle;

    /// <summary>
    /// Converts a physical-pixel screen coordinate into the device-independent units the popup
    /// placement offsets are expressed in for this anchor.
    /// </summary>
    public double ToAnchorUnits(int deviceCoordinate) => deviceCoordinate / DpiScale;

    /// <summary>
    /// Creates the anchor on the monitor containing the given physical-pixel point, or returns
    /// null when the monitor or the window cannot be created.
    /// </summary>
    public static TrayMenuPlacementAnchor? CreateForDevicePoint(int deviceX, int deviceY)
    {
        var origin = MonitorPlacement.GetMonitorOriginForDevicePoint(deviceX, deviceY);
        if (origin is null) return null;

        try
        {
            var target = new Grid();
            var parameters = new HwndSourceParameters("CyberManagerTrayMenuAnchor")
            {
                // WS_POPUP without WS_VISIBLE: the window stays hidden and never activates, it
                // only gives WPF a visual tree to read the monitor origin from.
                WindowStyle = WsPopup,
                ExtendedWindowStyle = WsExToolWindow | WsExNoActivate,
                PositionX = origin.Value.X,
                PositionY = origin.Value.Y,
                Width = 1,
                Height = 1,
            };
            var source = new HwndSource(parameters);
            source.RootVisual = target;
            var dpi = GetDpiForWindow(source.Handle);
            var scale = dpi > 0 ? dpi / 96.0 : 1.0;
            return new TrayMenuPlacementAnchor(source, target, scale);
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _source.Dispose(); } catch { }
    }
}
