using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using CyberManager.Common.I18n;
using CyberManager.UI.Helpers;
using CyberManager.UI.Services;

namespace CyberManager.UI.Dialogs;

public partial class TrayPinTipWindow : Window
{
    // Window inset from the work area; the card sits another 20 DIPs inside from the shadow buffer.
    private const double EdgeMargin = 8;
    // Transparent buffer around the card in TrayPinTipWindow.xaml.
    private const double CardBuffer = 20;
    private const int WM_NCHITTEST = 0x0084;
    private static readonly IntPtr HTTRANSPARENT = new(-1);
    private HwndSource? _hwndSource;
    private readonly bool _automatic;
    private readonly Action<bool> _onMarkSeen;
    private Rect _workArea = SystemParameters.WorkArea;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out NativePoint point);

    public TrayPinTipWindow(bool automatic, Action<bool> onMarkSeen)
    {
        _automatic = automatic;
        _onMarkSeen = onMarkSeen;
        InitializeComponent();
        DontShowCheck.Visibility = _automatic ? Visibility.Visible : Visibility.Collapsed;
        DontShowCheck.IsChecked = _automatic;
        RefreshLanguage();
        SizeChanged += (_, _) => PositionBottomRight();
        KeyDown += OnKeyDown;
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            var source = HwndSource.FromHwnd(hwnd);
            if (source == null) return;
            _hwndSource = source;
            source.AddHook(ClickThroughWndProc);
        };
        Closed += (_, _) =>
        {
            _hwndSource?.RemoveHook(ClickThroughWndProc);
            _hwndSource = null;
        };
    }

    public void Present(Int32Rect? trayIconRect = null)
    {
        _workArea = ResolveWorkArea(trayIconRect);
        var workArea = _workArea;
        if (!IsVisible)
        {
            Opacity = 0;
            Left = Math.Max(workArea.Left + EdgeMargin, workArea.Right - EdgeMargin - Width);
            Top = Math.Max(workArea.Top + EdgeMargin, workArea.Bottom - EdgeMargin - 400);
            Show();
        }
        UpdateLayout();
        PositionBottomRight();
        Opacity = 1;
    }

    /// <summary>
    /// Work area of the display that owns the tray icon, falling back to the cursor's display
    /// and then to the primary display.
    /// </summary>
    private Rect ResolveWorkArea(Int32Rect? trayIconRect)
    {
        if (trayIconRect is { Width: > 0, Height: > 0 } anchor)
        {
            return MonitorPlacement.GetWorkAreaForDevicePoint(
                this,
                anchor.X + anchor.Width / 2,
                anchor.Y + anchor.Height / 2);
        }
        if (GetCursorPos(out var cursor))
        {
            return MonitorPlacement.GetWorkAreaForDevicePoint(this, cursor.X, cursor.Y);
        }
        return SystemParameters.WorkArea;
    }

    public void RefreshLanguage()
    {
        Title = Strings.T("TrayPinTitle");
        TitleText.Text = Strings.T("TrayPinTitle");
        BodyBeforeRun.Text = Strings.T("TrayPinBodyBefore");
        BodyAfterRun.Text = Strings.T("TrayPinBodyAfter");
        DontShowCheck.Content = Strings.T("TrayPinDontShow");
        GotItBtn.Content = Strings.T("TrayPinGotIt");
        OpenSettingsBtn.Content = Strings.T("TrayPinOpenSettings");
        AutomationProperties.SetName(CloseBtn, Strings.T("TrayPinClose"));
    }

    // The transparent buffer only carries the shadow: let clicks on it reach the
    // windows below (including tray icons) while the card itself stays interactive.
    private IntPtr ClickThroughWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WM_NCHITTEST) return IntPtr.Zero;
        try
        {
            long packed = lParam.ToInt64();
            int screenX = unchecked((short)(packed & 0xFFFF));
            int screenY = unchecked((short)((packed >> 16) & 0xFFFF));
            var point = PointFromScreen(new Point(screenX, screenY));
            bool onCard =
                point.X >= CardBuffer && point.Y >= CardBuffer &&
                point.X <= ActualWidth - CardBuffer && point.Y <= ActualHeight - CardBuffer;
            if (!onCard)
            {
                handled = true;
                return HTTRANSPARENT;
            }
        }
        catch
        {
            // Fail open: the card stays clickable if hit testing cannot be resolved.
        }
        return IntPtr.Zero;
    }

    private void PositionBottomRight()
    {
        if (!IsVisible) return;
        var workArea = _workArea;
        Left = Math.Max(workArea.Left + EdgeMargin, workArea.Right - EdgeMargin - ActualWidth);
        Top = Math.Max(workArea.Top + EdgeMargin, workArea.Bottom - EdgeMargin - ActualHeight);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Dismiss_Click(sender, e);
        }
    }

    private void Dismiss_Click(object sender, RoutedEventArgs e)
    {
        if (_automatic && DontShowCheck.IsChecked == true)
        {
            _onMarkSeen(true);
        }
        Close();
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_automatic && DontShowCheck.IsChecked == true)
        {
            _onMarkSeen(true);
        }
        WindowsNotificationArea.OpenIconSettings();
        Close();
    }
}
