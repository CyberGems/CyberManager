using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI;
using CyberManager.UI.Controls;

namespace CyberManager.UI.Services;

public sealed class TrayIconService : IDisposable
{
#if DEBUG
    private static System.Drawing.Icon? _devTrayIcon;
#endif
    private const int WM_USER = 0x0400;
    private const int WM_TRAYICON = WM_USER + 101;

    private const int NIM_ADD = 0x00000000;
    private const int NIM_MODIFY = 0x00000001;
    private const int NIM_DELETE = 0x00000002;

    private const int NIF_MESSAGE = 0x00000001;
    private const int NIF_ICON = 0x00000002;
    private const int NIF_TIP = 0x00000004;

    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONUP = 0x0205;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public int dwState;
        public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public int uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public int dwInfoFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NOTIFYICONIDENTIFIER
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public Guid guidItem;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ICONRECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("shell32.dll")]
    private static extern int Shell_NotifyIconGetRect(ref NOTIFYICONIDENTIFIER identifier, out ICONRECT iconLocation);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(int dwMessage, ref NOTIFYICONDATA lpdata);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    private IntPtr _hwnd;
    private HwndSource? _source;
    private NOTIFYICONDATA _nid;
    private bool _isAdded;
    private IntPtr _hIcon = IntPtr.Zero;
    private uint _taskbarCreatedMessage;

    private ContextMenu? _contextMenu;
    private TrayMenuPlacementAnchor? _menuPlacementAnchor;
    private MenuItem? _headerMenuItem;
    private MenuItem? _showMenuItem;
    private MenuItem? _sysInfoMenuItem;
    private MenuItem? _refreshMenuItem;
    private MenuItem? _widgetMenuItem;
    private MenuItem? _helpMenuItem;
    private MenuItem? _suiteMenuItem;
    private MenuItem? _subDocsItem;
    private MenuItem? _subShortcutsItem;
    private MenuItem? _starItem;
    private MenuItem? _subFaqItem;
    private MenuItem? _subChangelogItem;
    private MenuItem? _subReportIssueItem;
    private MenuItem? _subCopyDiagnosticsItem;
    private MenuItem? _subWebsiteItem;
    private MenuItem? _subDonateItem;
    private MenuItem? _subAboutItem;
    private MenuItem? _subTrayPinItem;
    private MenuItem? _subCheckUpdateItem;
    private MenuItem? _settingsMenuItem;
    private MenuItem? _exitMenuItem;

    private Window? _ownerWindow;
    private Action? _onToggleShow;
    private Action? _onShow;
    private long _suppressLeftUpUntil;
    private Action? _onOpenSystemInfo;
    private Action? _onRefresh;
    private Action? _onToggleWidget;
    private bool _widgetChecked;
    private Action? _onOpenSettings;
    private Action? _onOpenAbout;
    private Action? _onOpenTrayPinTip;
    private Action? _onOpenShortcuts;
    private Action? _onCheckForUpdates;
    private Action? _onExit;

    /// <summary>Version the last completed check found, or null when the build is current.</summary>
    private string? _updateVersionLabel;
    private MenuItem? _updateMenuItem;

    public void Initialize(
        Window ownerWindow,
        Action onToggleShow,
        Action onOpenSystemInfo,
        Action onRefresh,
        Action onToggleWidget,
        Action onOpenSettings,
        Action onOpenAbout,
        Action onCheckForUpdates,
        Action onExit,
        Action? onOpenTrayPinTip = null,
        Action? onOpenShortcuts = null,
        Action? onShow = null)
    {
        _ownerWindow = ownerWindow;
        _onToggleShow = onToggleShow;
        _onShow = onShow ?? onToggleShow;
        _onOpenSystemInfo = onOpenSystemInfo;
        _onRefresh = onRefresh;
        _onToggleWidget = onToggleWidget;
        _onOpenSettings = onOpenSettings;
        _onOpenAbout = onOpenAbout;
        _onOpenTrayPinTip = onOpenTrayPinTip;
        _onOpenShortcuts = onOpenShortcuts;
        _onCheckForUpdates = onCheckForUpdates;
        _onExit = onExit;

        var helper = new WindowInteropHelper(ownerWindow);
        _hwnd = helper.Handle;
        if (_hwnd == IntPtr.Zero)
        {
            helper.EnsureHandle();
            _hwnd = helper.Handle;
        }

        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(HwndHook);
        _taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");

        // Build WPF ContextMenu
        BuildContextMenu();

        // Extract Icon
        _hIcon = ExtractAppIcon();

        _nid = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = 1001,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAYICON,
            hIcon = _hIcon,
            szTip = BuildTooltip()
        };

        _isAdded = AddTrayIcon();
    }

    private bool AddTrayIcon() =>
        _hIcon != IntPtr.Zero && Shell_NotifyIcon(NIM_ADD, ref _nid);

    /// <summary>
    /// Screen rectangle of the tray icon in physical pixels, or null when the shell has no
    /// answer (for example while the icon sits in the overflow flyout).
    /// </summary>
    public Int32Rect? TryGetIconScreenRect()
    {
        try
        {
            if (!_isAdded || _hwnd == IntPtr.Zero) return null;
            var identifier = new NOTIFYICONIDENTIFIER
            {
                cbSize = Marshal.SizeOf<NOTIFYICONIDENTIFIER>(),
                hWnd = _hwnd,
                uID = _nid.uID,
                guidItem = Guid.Empty,
            };
            if (Shell_NotifyIconGetRect(ref identifier, out ICONRECT rect) < 0) return null;
            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;
            if (width <= 0 || height <= 0) return null;
            return new Int32Rect(rect.Left, rect.Top, width, height);
        }
        catch
        {
            return null;
        }
    }

    private void BuildContextMenu()
    {
        _contextMenu = new ContextMenu();
        // The placement anchor only lives while the menu is open; drop it as soon as the menu
        // closes so a hidden window never outlives the surface that needed it.
        _contextMenu.Closed += (_, _) => DetachPlacementAnchor();
        // Dedicated tray styles: the menu floats over the desktop, where the app's glass tint
        // reads as too transparent. Declared in App.xaml so the root menu and its submenus are
        // guaranteed to use the near-opaque surface.
        var cmStyle = Application.Current?.TryFindResource("TrayContextMenu") as Style
                      ?? Application.Current?.TryFindResource("ModernContextMenu") as Style;
        if (cmStyle != null)
        {
            _contextMenu.Style = cmStyle;
        }

        Style? miStyle = Application.Current?.TryFindResource("TrayMenuItem") as Style
                         ?? Application.Current?.TryFindResource("ModernMenuItem") as Style;
        Style? sepStyle = Application.Current?.TryFindResource("ModernMenuSeparator") as Style;

        // 1. Branding Header Item: [Logo] CyberManager <current version>. Item headers are not
        // set here: UpdateLocalization, called at the end of the build, is the single source.
        _headerMenuItem = new MenuItem
        {
            Icon = new BrandIcon { Width = 16, Height = 16 },
            Cursor = System.Windows.Input.Cursors.Hand
        };
        if (miStyle != null) _headerMenuItem.Style = miStyle;
        _headerMenuItem.Click += (_, _) => _onOpenAbout?.Invoke();

        // 1b. Update notice: the tray counterpart of the titlebar pill, so the announcement still
        // reaches the user when the window is hidden or minimized to the tray. Collapsed until a
        // check actually finds a newer version.
        _updateMenuItem = new MenuItem
        {
            Icon = CreatePathIcon("M 12 4 V 15 M 7 10 L 12 15 L 17 10 M 5 20 H 19"),
            Visibility = Visibility.Collapsed
        };
        _updateMenuItem.SetResourceReference(Control.ForegroundProperty, "AccentBrush");
        if (miStyle != null) _updateMenuItem.Style = miStyle;
        _updateMenuItem.Click += (_, _) => _onCheckForUpdates?.Invoke();

        // 2. Show / Hide CyberManager
        _showMenuItem = new MenuItem
        {
            Icon = CreatePathIcon("M 2 4 H 22 V 18 H 2 Z M 2 8 H 22")
        };
        if (miStyle != null) _showMenuItem.Style = miStyle;
        _showMenuItem.Click += (_, _) => _onToggleShow?.Invoke();

        // 3. System Information... No gesture announced: Ctrl+I belongs to "copy process
        // info" and System Information has no window-level chord.
        _sysInfoMenuItem = new MenuItem
        {
            Icon = CreatePathIcon("M 2 12 L 6 12 L 9 5 L 14 19 L 17 12 L 22 12")
        };
        if (miStyle != null) _sysInfoMenuItem.Style = miStyle;
        _sysInfoMenuItem.Click += (_, _) => _onOpenSystemInfo?.Invoke();

        // 4. Refresh Processes
        _refreshMenuItem = new MenuItem
        {
            InputGestureText = "F5",
            Icon = CreatePathIcon("M 4 4 V 9 H 9 M 20 20 V 15 H 15 M 20 9 A 9 9 0 0 0 5.64 5.64 L 4 9 M 4 15 A 9 9 0 0 0 18.36 18.36 L 20 15")
        };
        if (miStyle != null) _refreshMenuItem.Style = miStyle;
        _refreshMenuItem.Click += (_, _) => _onRefresh?.Invoke();

        // 5. Floating Widget
        _widgetMenuItem = new MenuItem
        {
            IsCheckable = true,
            IsChecked = _widgetChecked,
            // The template replaces the check glyph with an inline switch (App.xaml, SwitchRow),
            // matching the CyberWall tray widget row. The row stays clickable as a normal item.
            Tag = MenuRowTags.SwitchRow,
            // Keep the menu open after flipping the switch, so the state change is visible and
            // the user can flip it back without reopening the tray menu (CyberWall behaviour).
            StaysOpenOnClick = true,
            Icon = CreatePathIcon("M 3 5 H 21 V 19 H 3 Z M 12 11 H 19 V 17 H 12 Z")
        };
        if (miStyle != null) _widgetMenuItem.Style = miStyle;
        _widgetMenuItem.Click += (_, _) => _onToggleWidget?.Invoke();

        // 8b. Settings
        _settingsMenuItem = new MenuItem
        {
            Icon = CreatePathIcon("M 12 15 C 10.3 15 9 13.7 9 12 C 9 10.3 10.3 9 12 9 C 13.7 9 15 10.3 15 12 C 15 13.7 13.7 15 12 15 Z M 19.4 13 C 19.5 12.7 19.5 12.3 19.5 12 C 19.5 11.7 19.5 11.3 19.4 11 L 21.5 9.4 C 21.7 9.2 21.8 8.9 21.6 8.7 L 19.6 5.2 C 19.5 5 19.2 4.9 19 5 L 16.5 6 C 16 5.6 15.4 5.3 14.8 5.1 L 14.4 2.4 C 14.4 2.2 14.2 2 13.9 2 L 10.1 2 C 9.8 2 9.6 2.2 9.6 2.4 L 9.2 5.1 C 8.6 5.3 8 5.6 7.5 6 L 5 5 C 4.8 4.9 4.5 5 4.4 5.2 L 2.4 8.7 C 2.2 8.9 2.3 9.2 2.5 9.4 L 4.6 11 C 4.5 11.3 4.5 11.7 4.5 12 C 4.5 12.3 4.5 12.7 4.6 13 L 2.5 14.6 C 2.3 14.8 2.2 15.1 2.4 15.3 L 4.4 18.8 C 4.5 19 4.8 19.1 5 19 L 7.5 18 C 8 18.4 8.6 18.7 9.2 18.9 L 9.6 21.6 C 9.6 21.8 9.8 22 10.1 22 L 13.9 22 C 14.2 22 14.4 21.8 14.4 21.6 L 14.8 18.9 C 15.4 18.7 16 18.4 16.5 18 L 19 19 C 19.2 19.1 19.5 19 19.6 18.8 L 21.6 15.3 C 21.8 15.1 21.7 14.8 21.5 14.6 L 19.4 13 Z")
        };
        if (miStyle != null) _settingsMenuItem.Style = miStyle;
        _settingsMenuItem.Click += (_, _) => _onOpenSettings?.Invoke();

        // 9. Help Submenu (Matching CyberFeeds standard)
        _helpMenuItem = new MenuItem
        {
            Icon = CreatePathIcon("M 12 22 A 10 10 0 1 0 12 2 A 10 10 0 0 0 12 22 M 9 9 A 3 3 0 0 1 12 6 A 3 3 0 0 1 15 9 C 15 11 12 11.5 12 14 M 12 18 H 12.01")
        };
        if (miStyle != null) _helpMenuItem.Style = miStyle;

        // Submenu: Online documentation
        _subDocsItem = new MenuItem
        {
            Icon = CreatePathIcon("M 12 22 A 10 10 0 1 0 12 2 A 10 10 0 0 0 12 22 M 9 9 A 3 3 0 0 1 12 6 A 3 3 0 0 1 15 9 C 15 11 12 11.5 12 14 M 12 18 H 12.01")
        };
        if (miStyle != null) _subDocsItem.Style = miStyle;
        _subDocsItem.Click += (_, _) => OpenUrl("https://github.com/CyberGems/CyberManager/wiki");

        // Submenu: Keyboard shortcuts
        _subShortcutsItem = new MenuItem
        {
            InputGestureText = "Ctrl+/",
            Icon = CreatePathIcon("M 3 6 H 21 V 18 H 3 Z M 7 10 H 7.01 M 11 10 H 11.01 M 15 10 H 15.01 M 18 10 H 18.01 M 7 14 H 7.01 M 17 14 H 17.01 M 10 14 H 14")
        };
        if (miStyle != null) _subShortcutsItem.Style = miStyle;
        _subShortcutsItem.Click += (_, _) => _onOpenShortcuts?.Invoke();

        // Submenu: FAQ
        _subFaqItem = new MenuItem
        {
            Icon = CreatePathIcon("M 21 15 A 2 2 0 0 1 19 17 H 7 L 3 21 V 5 A 2 2 0 0 1 5 3 H 19 A 2 2 0 0 1 21 5 Z")
        };
        if (miStyle != null) _subFaqItem.Style = miStyle;
        _subFaqItem.Click += (_, _) => OpenUrl("https://github.com/CyberGems/CyberManager/wiki/FAQ");

        // Submenu: Changelog
        _subChangelogItem = new MenuItem
        {
            Icon = CreatePathIcon("M 9 6 H 20 M 9 12 H 20 M 9 18 H 20 M 4 6 H 5 M 4 12 H 5 M 4 18 H 5")
        };
        if (miStyle != null) _subChangelogItem.Style = miStyle;
        _subChangelogItem.Click += (_, _) => OpenUrl("https://github.com/CyberGems/CyberManager/blob/main/CHANGELOG.md");

        // Submenu: Report an issue
        _subReportIssueItem = new MenuItem
        {
            Icon = CreatePathIcon("M 8 2 L 9.9 3.9 M 16 2 L 14.1 3.9 M 9 7.1 V 6 A 3 3 0 0 1 15 6 V 7.1 M 12 20 C 8.7 20 6 17.3 6 14 V 11 A 4 4 0 0 1 10 7 H 14 A 4 4 0 0 1 18 11 V 14 C 18 17.3 15.3 20 12 20 Z M 12 11 V 20 M 6.5 9 C 4.6 8.8 3 7.1 3 5 M 6 13 H 2 M 3 21 C 3 18.9 4.7 17.1 6.8 17 M 20.97 5 C 20.97 7.1 19.37 8.8 17.5 9 M 22 13 H 18 M 17.2 17 C 19.3 17.1 21 18.9 21 21")
        };
        if (miStyle != null) _subReportIssueItem.Style = miStyle;
        _subReportIssueItem.Click += (_, _) => OpenUrl("https://github.com/CyberGems/CyberManager/issues");

        // Submenu: Copy diagnostic info
        _subCopyDiagnosticsItem = new MenuItem
        {
            Icon = CreatePathIcon("M 9 2 H 15 A 1 1 0 0 1 16 3 V 5 A 1 1 0 0 1 15 6 H 9 A 1 1 0 0 1 8 5 V 3 A 1 1 0 0 1 9 2 Z M 16 4 H 18 A 2 2 0 0 1 20 6 V 20 A 2 2 0 0 1 18 22 H 6 A 2 2 0 0 1 4 20 V 6 A 2 2 0 0 1 6 4 H 8 M 8 11 H 16 M 8 15 H 14")
        };
        if (miStyle != null) _subCopyDiagnosticsItem.Style = miStyle;
        _subCopyDiagnosticsItem.Click += (_, _) => DiagnosticReport.TryCopy(_ownerWindow);

        // Submenu: Official website
        _subWebsiteItem = new MenuItem
        {
            Icon = CreatePathIcon("M 6 3 H 18 L 22 9 L 12 21 L 2 9 Z M 2 9 H 22 M 10 3 L 8 9 L 12 21 L 16 9 L 14 3")
        };
        if (miStyle != null) _subWebsiteItem.Style = miStyle;
        _subWebsiteItem.Click += (_, _) => OpenUrl("https://cybergems.org");

        // Submenu: Donate
        _subDonateItem = new MenuItem
        {
            Icon = CreatePathIcon("M 12 21.35 L 10.55 20.03 C 5.4 15.36 2 12.28 2 8.5 C 2 5.42 4.42 3 7.5 3 C 9.24 3 10.91 3.81 12 5.09 C 13.09 3.81 14.76 3 16.5 3 C 19.58 3 22 5.42 22 8.5 C 22 12.28 18.6 15.36 13.45 20.04 L 12 21.35 Z", Color.FromRgb(244, 63, 94))
        };
        if (miStyle != null) _subDonateItem.Style = miStyle;
        _subDonateItem.Click += (_, _) => OpenUrl("https://github.com/CyberGems/CyberManager#%EF%B8%8F-donate");

        // Submenu: About (opens the modal dialog)
        _subAboutItem = new MenuItem
        {
            Icon = CreatePathIcon("M 12 22 A 10 10 0 1 0 12 2 A 10 10 0 0 0 12 22 M 12 16 V 12 M 12 8 H 12.01")
        };
        if (miStyle != null) _subAboutItem.Style = miStyle;
        _subAboutItem.Click += (_, _) => _onOpenAbout?.Invoke();

        // Submenu: Keep visible in tray
        _subTrayPinItem = new MenuItem
        {
            Icon = CreatePathIcon("M 12 17 V 22 M 9 10.8 C 9 11.7 8.4 12.4 7.7 12.8 L 6 13.7 C 5.4 14 5 14.6 5 15.3 V 16 H 19 V 15.3 C 19 14.6 18.6 14 18 13.7 L 16.3 12.8 C 15.6 12.4 15 11.7 15 10.8 V 7 H 16 C 17.1 7 18 6.1 18 5 C 18 3.9 17.1 3 16 3 H 8 C 6.9 3 6 3.9 6 5 C 6 6.1 6.9 7 8 7 H 9 Z")
        };
        if (miStyle != null) _subTrayPinItem.Style = miStyle;
        _subTrayPinItem.Click += (_, _) => _onOpenTrayPinTip?.Invoke();

        // Submenu: Check for Updates
        _subCheckUpdateItem = new MenuItem
        {
            Icon = CreatePathIcon("M 12 4 V 15 M 7 10 L 12 15 L 17 10 M 5 20 H 19")
        };
        if (miStyle != null) _subCheckUpdateItem.Style = miStyle;
        _subCheckUpdateItem.Click += (_, _) => _onCheckForUpdates?.Invoke();

        _starItem = new MenuItem { Icon = CreatePathIcon("M 12 3 L 14.8 8.7 L 21 9.6 L 16.5 14 L 17.6 20.2 L 12 17.3 L 6.4 20.2 L 7.5 14 L 3 9.6 L 9.2 8.7 Z") };
        if (miStyle != null) _starItem.Style = miStyle;
        _starItem.Click += async (_, _) => await GitHubStarService.StarAsync();
        _helpMenuItem.Items.Add(_subShortcutsItem);
        _helpMenuItem.Items.Add(_subDocsItem);
        _helpMenuItem.Items.Add(_subFaqItem);
        _helpMenuItem.Items.Add(_subChangelogItem);
        _helpMenuItem.Items.Add(_subReportIssueItem);
        _helpMenuItem.Items.Add(_subCopyDiagnosticsItem);
        _helpMenuItem.Items.Add(new Separator { Style = sepStyle });
        _helpMenuItem.Items.Add(_starItem);
        _helpMenuItem.Items.Add(_subWebsiteItem);
        _helpMenuItem.Items.Add(_subDonateItem);
        _helpMenuItem.Items.Add(new Separator { Style = sepStyle });
        _helpMenuItem.Items.Add(_subTrayPinItem);
        _helpMenuItem.Items.Add(new Separator { Style = sepStyle });
        _helpMenuItem.Items.Add(_subCheckUpdateItem);
        _helpMenuItem.Items.Add(_subAboutItem);

        _suiteMenuItem = BuildSuiteMenu(miStyle, sepStyle);

        // 10. Exit Application
        var exitIcon = CreatePathIcon("M 18.36 6.64 A 9 9 0 1 1 5.63 6.64 M 12 2 V 12");
        exitIcon.SetResourceReference(Shape.StrokeProperty, "DangerBrush");
        _exitMenuItem = new MenuItem
        {
            Icon = exitIcon
        };
        if (miStyle != null) _exitMenuItem.Style = miStyle;
        _exitMenuItem.Click += (_, _) => _onExit?.Invoke();

        // Assemble Menu in CyberFeeds Standard Order
        _contextMenu.Items.Add(_headerMenuItem);
        _contextMenu.Items.Add(new Separator { Style = sepStyle });
        _contextMenu.Items.Add(_updateMenuItem);
        _contextMenu.Items.Add(_showMenuItem);
        _contextMenu.Items.Add(_sysInfoMenuItem);
        _contextMenu.Items.Add(_refreshMenuItem);
        _contextMenu.Items.Add(_widgetMenuItem);
        _contextMenu.Items.Add(new Separator { Style = sepStyle });
        _contextMenu.Items.Add(_settingsMenuItem);
        _contextMenu.Items.Add(_helpMenuItem);
        _contextMenu.Items.Add(_suiteMenuItem);
        _contextMenu.Items.Add(new Separator { Style = sepStyle });
        _contextMenu.Items.Add(_exitMenuItem);

        // One source of labels: UpdateLocalization fills every item header here as well as on
        // every menu open and language switch, so the build carries no second copy of the
        // menu's vocabulary that could drift out of sync with it.
        UpdateLocalization();
    }

    private static MenuItem BuildSuiteMenu(Style? menuItemStyle, Style? separatorStyle)
    {
        var suiteMenu = new MenuItem
        {
            Icon = CreatePathIcon("M 6 3 H 18 L 22 9 L 12 21 L 2 9 Z M 2 9 H 22 M 10 3 L 8 9 L 12 21 L 16 9 L 14 3"),
            Tag = "suite"
        };
        if (menuItemStyle != null) suiteMenu.Style = menuItemStyle;

        var headerItem = new MenuItem
        {
            Header = CreateSuiteBrandHeader(),
            Tag = "suite-home"
        };
        if (menuItemStyle != null) headerItem.Style = menuItemStyle;
        headerItem.Click += (_, _) => OpenUrl("https://cybergems.org");
        suiteMenu.Items.Add(headerItem);
        suiteMenu.Items.Add(new Separator { Style = separatorStyle });

        foreach (var app in SuiteCatalog.Others)
        {
            var appMenuItem = new MenuItem
            {
                Icon = CreateSuiteMenuIcon(app),
                Tag = app
            };
            if (menuItemStyle != null) appMenuItem.Style = menuItemStyle;
            appMenuItem.Click += (_, _) => OpenUrl(app.Site);
            suiteMenu.Items.Add(appMenuItem);
        }

        suiteMenu.Items.Add(new Separator { Style = separatorStyle });
        var moreItem = new MenuItem
        {
            Icon = CreatePathIcon("M 5 12 H 19 M 13 6 L 19 12 L 13 18"),
            Tag = "suite-more"
        };
        if (menuItemStyle != null) moreItem.Style = menuItemStyle;
        moreItem.Click += (_, _) => OpenUrl("https://cybergems.org/#apps");
        suiteMenu.Items.Add(moreItem);

        return suiteMenu;
    }

    private static StackPanel CreateSuiteMenuHeader(SuiteApp app)
    {
        var title = new TextBlock
        {
            Text = app.Name,
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

        var description = new TextBlock
        {
            Text = app.PitchFor(Strings.Current),
            FontSize = 10.5,
            Opacity = 0.78
        };
        description.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");

        var header = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        header.Children.Add(title);
        header.Children.Add(description);
        return header;
    }

    /// <summary>
    /// Suite brand header: logo + wordmark aligned to the right edge of the
    /// flyout in a neutral foreground, not the accent. A StackPanel header
    /// keeps the pair together; WPF's MenuItem.Icon slot is always left.
    /// </summary>
    private static StackPanel CreateSuiteBrandHeader()
    {
        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        header.Children.Add(CreateSuiteImage("cybergems-logo.png"));
        var wordmark = new TextBlock
        {
            Text = "CyberGems",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0)
        };
        wordmark.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
        header.Children.Add(wordmark);
        return header;
    }

    private static UIElement CreateSuiteMenuIcon(SuiteApp app) =>
        CreateSuiteImage($"Suite/{app.Slug}.png");

    private static UIElement CreateSuiteImage(string relativePath)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri($"pack://application:,,,/Assets/{relativePath}", UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            var image = new Image
            {
                Width = 18,
                Height = 18,
                Stretch = Stretch.Uniform,
                Source = bitmap
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            return image;
        }
        catch
        {
            // Fall back to the diamond path icon the suite entry uses, so a
            // failed decode never leaves a blank, unlabeled-looking row.
            return CreatePathIcon("M 6 3 H 18 L 22 9 L 12 21 L 2 9 Z M 2 9 H 22 M 10 3 L 8 9 L 12 21 L 16 9 L 14 3");
        }
    }

    private static void OpenUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch { }
    }

    private static System.Windows.Shapes.Path CreatePathIcon(string data, Color? strokeColor = null)
    {
        var icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(data),
            Stroke = strokeColor.HasValue ? new SolidColorBrush(strokeColor.Value) : null,
            StrokeThickness = 1.4,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Width = 14,
            Height = 14,
            Stretch = Stretch.Uniform,
            Fill = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (!strokeColor.HasValue)
        {
            // Rest state stays neutral, like the other tray menus; the icon
            // only takes the accent while its row is hovered or its flyout
            // is open. The handlers bind to the owning MenuItem, not to
            // the Path, so they fire regardless of template timing.
            icon.SetResourceReference(Shape.StrokeProperty, "SubTextBrush");
            icon.Loaded += (_, _) =>
            {
                var host = icon.Parent as FrameworkElement;
                while (host is not MenuItem && host?.Parent is FrameworkElement parent)
                {
                    host = parent;
                }
                if (host is not MenuItem menuItem) return;
                menuItem.MouseEnter += (_, _) => PaintIconStroke(icon, "AccentBrush");
                menuItem.MouseLeave += (_, _) => PaintIconStroke(icon, "SubTextBrush");
                menuItem.GotFocus += (_, _) => PaintIconStroke(icon, "AccentBrush");
                menuItem.LostFocus += (_, _) => PaintIconStroke(icon, "SubTextBrush");
            };
        }

        return icon;
    }

    private static void PaintIconStroke(System.Windows.Shapes.Path icon, string resourceKey)
    {
        // Fixed colours (donate heart, exit) pass a solid brush and never
        // reach this path; only resource-bound icons change with hover.
        icon.SetResourceReference(Shape.StrokeProperty, resourceKey);
    }

    /// <summary>
    /// Announces (or clears) an available update on the tray surfaces. The tray is the only
    /// surface left when the window is hidden or minimized to the tray, so without this the notice
    /// would never reach a user who runs the app minimized.
    /// </summary>
    public void SetUpdateAvailable(string? versionLabel)
    {
        _updateVersionLabel = string.IsNullOrEmpty(versionLabel) ? null : versionLabel;

        if (_updateMenuItem != null)
        {
            if (_updateVersionLabel is null)
            {
                _updateMenuItem.Visibility = Visibility.Collapsed;
            }
            else
            {
                _updateMenuItem.Header = Strings.T("UpdateAvailable", _updateVersionLabel);
                System.Windows.Automation.AutomationProperties.SetName(
                    _updateMenuItem, Strings.T("UpdateAvailable", _updateVersionLabel));
                _updateMenuItem.Visibility = Visibility.Visible;
            }
        }

        ApplyTooltip();
    }

    /// <summary>
    /// Hover text of the tray icon. The update notice is appended here as well, because hovering
    /// the icon is the one signal that needs no menu to be opened first.
    /// </summary>
    private string BuildTooltip()
    {
        string? segment = _updateVersionLabel is not null
            ? Strings.T("UpdateAvailable", _updateVersionLabel)
            : App.Settings.GlobalHotkey;
        return TrayTooltipFormatter.Format(segment);
    }

    private void ApplyTooltip()
    {
        if (!_isAdded) return;

        // The suite standard caps every tray tooltip at 63 characters with an ellipsis, so the
        // behaviour matches the other apps even though szTip could hold more.
        _nid.szTip = BuildTooltip();
        Shell_NotifyIcon(NIM_MODIFY, ref _nid);
    }

    public void UpdateLocalization()
    {
        if (_headerMenuItem != null)
        {
            var version = UpdateService.GetCurrentVersionLabel();
            _headerMenuItem.Header = CreateBrandingHeader(version);
            System.Windows.Automation.AutomationProperties.SetName(_headerMenuItem, $"CyberManager {version}");
        }
        if (_showMenuItem != null)
        {
            bool isVis = _ownerWindow?.IsVisible == true;
            _showMenuItem.Header = isVis ? Strings.T("HideCyberManager") : Strings.T("ShowCyberManager");
            _showMenuItem.InputGestureText = App.Settings.GlobalHotkey;
        }
        if (_sysInfoMenuItem != null)
        {
            _sysInfoMenuItem.Header = $"{Strings.T("SystemInformation")}...";
        }
        if (_refreshMenuItem != null)
        {
            _refreshMenuItem.Header = Strings.T("RefreshProcesses");
        }
        if (_widgetMenuItem != null)
        {
            _widgetMenuItem.Header = Strings.T("FloatingWidget");
            _widgetMenuItem.InputGestureText = App.Settings.WidgetHotkey;
        }
        if (_settingsMenuItem != null) _settingsMenuItem.Header = $"{Strings.T("Settings")}...";
        if (_helpMenuItem != null) _helpMenuItem.Header = Strings.T("Help");
        if (_starItem != null) _starItem.Header = Strings.T("GitHubStar");
        if (_subDocsItem != null) _subDocsItem.Header = Strings.T("OnlineDocs");
        if (_subShortcutsItem != null) _subShortcutsItem.Header = Strings.T("ShortcutsSheetTitle");
        if (_subFaqItem != null) _subFaqItem.Header = Strings.T("Faq");
        if (_subChangelogItem != null) _subChangelogItem.Header = Strings.T("Changelog");
        if (_subReportIssueItem != null) _subReportIssueItem.Header = Strings.T("ReportIssue");
        if (_subCopyDiagnosticsItem != null) _subCopyDiagnosticsItem.Header = Strings.T("DiagnosticInfo");
        if (_subWebsiteItem != null) _subWebsiteItem.Header = Strings.T("Website");
        if (_subDonateItem != null) _subDonateItem.Header = Strings.T("Donate");
        if (_subAboutItem != null) _subAboutItem.Header = Strings.T("AboutCyberManager");
        if (_subTrayPinItem != null) _subTrayPinItem.Header = Strings.T("TrayMenuPinTip");
        if (_subCheckUpdateItem != null) _subCheckUpdateItem.Header = Strings.T("CheckForUpdates");
        // Re-derives the notice from the stored version so a language switch relabels it instead
        // of leaving the previous language behind.
        SetUpdateAvailable(_updateVersionLabel);
        if (_suiteMenuItem != null)
        {
            _suiteMenuItem.Header = Strings.T("MoreFromCyberGems");
            System.Windows.Automation.AutomationProperties.SetName(_suiteMenuItem, Strings.T("MoreFromCyberGems"));
            _suiteMenuItem.Visibility = App.Settings.ShowSuiteRecommendations
                ? Visibility.Visible
                : Visibility.Collapsed;
            foreach (var item in _suiteMenuItem.Items)
            {
                if (item is not MenuItem suiteAppItem) continue;
                if (suiteAppItem.Tag is SuiteApp suiteApp)
                    suiteAppItem.Header = CreateSuiteMenuHeader(suiteApp);
                else if (Equals(suiteAppItem.Tag, "suite-more"))
                    suiteAppItem.Header = Strings.T("SuiteMoreOnline");
            }
        }
        if (_exitMenuItem != null) _exitMenuItem.Header = Strings.T("Exit");
    }

    /// <summary>Keeps the check mark on the floating widget entry in sync with the widget.</summary>
    public void SetWidgetChecked(bool isChecked)
    {
        _widgetChecked = isChecked;
        if (_widgetMenuItem != null) _widgetMenuItem.IsChecked = isChecked;
    }

    private static TextBlock CreateBrandingHeader(string version)
    {
        var prefix = new Run("Cyber") { FontWeight = FontWeights.Medium };
        prefix.SetResourceReference(TextElement.ForegroundProperty, BrandPalettes.WordmarkPrefixBrushKey);

        var suffix = new Run("Manager") { FontWeight = FontWeights.SemiBold };
        suffix.SetResourceReference(TextElement.ForegroundProperty, BrandPalettes.WordmarkSuffixBrushKey);

        var versionRun = new Run($" {version}") { FontSize = 11.5, FontWeight = FontWeights.Medium };
        versionRun.SetResourceReference(TextElement.ForegroundProperty, "SubTextBrush");

        var text = new TextBlock { FontSize = 13.5 };
        text.Inlines.Add(prefix);
        text.Inlines.Add(suffix);
        text.Inlines.Add(versionRun);
#if DEBUG
        var isLight = System.Windows.Application.Current?.TryFindResource("BgBrush") is SolidColorBrush bg
            && bg.Color.R > 180 && bg.Color.G > 180 && bg.Color.B > 180;
        var devText = Color.FromRgb(255, 183, 77);
        var devBorder = Color.FromArgb(102, 255, 183, 77);
        if (isLight)
        {
            devText = Color.FromRgb(180, 83, 9);
            devBorder = Color.FromArgb(90, 180, 83, 9);
        }
        var devChip = new Border
        {
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(5, 1, 5, 1),
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(devBorder),
            Child = new TextBlock
            {
                Text = "Dev",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(devText)
            }
        };
        text.Inlines.Add(new InlineUIContainer(devChip));
#endif
        return text;
    }

    public void UpdateTheme()
    {
        if (_contextMenu?.IsOpen == true)
        {
            _contextMenu.IsOpen = false;
        }

        // Recreate the menu so every item, icon, popup and template resolves
        // the complete current palette instead of retaining the previous one.
        BuildContextMenu();
    }

    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (_taskbarCreatedMessage != 0 && msg == _taskbarCreatedMessage)
        {
            _isAdded = AddTrayIcon();
            handled = true;
            return IntPtr.Zero;
        }

        if (msg == WM_TRAYICON)
        {
            var eventCode = lParam.ToInt32();
            if (eventCode == WM_LBUTTONUP)
            {
                handled = true;
                // The trailing button-up of a double click arrives after WM_LBUTTONDBLCLK;
                // ignoring it keeps the double click from undoing the show it just triggered.
                if (Environment.TickCount64 >= _suppressLeftUpUntil)
                    _onToggleShow?.Invoke();
            }
            else if (eventCode == WM_LBUTTONDBLCLK)
            {
                handled = true;
                _suppressLeftUpUntil = Environment.TickCount64 + GetDoubleClickTime();
                _onShow?.Invoke();
            }
            else if (eventCode == WM_RBUTTONUP)
            {
                handled = true;
                ShowContextMenu();
            }
        }
        return IntPtr.Zero;
    }

    private void ShowContextMenu()
    {
        if (_contextMenu == null) return;
        UpdateLocalization();

        SetForegroundWindow(_hwnd);
        // WPF creates the popup window on the monitor of the menu's placement target. With no
        // target the popup is built at (0,0), on the primary monitor, and the DPI change that
        // arrives when it opens elsewhere is ignored while the popup is visible: on a mixed-DPI
        // desktop the root menu kept the primary monitor's scale and looked smaller than its
        // submenus. A hidden anchor on the cursor's monitor gives WPF the right target monitor.
        AttachPlacementAnchor();
        var anchor = _menuPlacementAnchor;
        if (anchor != null && GetCursorPos(out var cursor))
        {
            // Position the menu at the cursor in the anchor's device-independent units. Absolute
            // placement keeps the popup on the anchor's monitor without asking WPF to convert
            // the mouse position through whichever window last received mouse input, which is
            // stale when the pointer sits on the taskbar. The style's shadow margins stay inside
            // the popup, so the visible border lands on the cursor and flips at screen edges.
            _contextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.AbsolutePoint;
            _contextMenu.HorizontalOffset = anchor.ToAnchorUnits(cursor.X);
            _contextMenu.VerticalOffset = anchor.ToAnchorUnits(cursor.Y);
        }
        else
        {
            _contextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        }
        _contextMenu.IsOpen = true;
    }

    private void AttachPlacementAnchor()
    {
        DetachPlacementAnchor();
        if (_contextMenu == null || !GetCursorPos(out var cursor)) return;

        _menuPlacementAnchor = TrayMenuPlacementAnchor.CreateForDevicePoint(cursor.X, cursor.Y);
        if (_menuPlacementAnchor != null)
        {
            _contextMenu.PlacementTarget = _menuPlacementAnchor.Target;
        }
    }

    private void DetachPlacementAnchor()
    {
        if (_contextMenu != null) _contextMenu.PlacementTarget = null;
        _menuPlacementAnchor?.Dispose();
        _menuPlacementAnchor = null;
    }

    private static IntPtr ExtractAppIcon()
    {
        try
        {
            var icon = AppIconHelper.CreateManagerIcon(32);
            if (icon != null && icon.Handle != IntPtr.Zero)
            {
#if DEBUG
                _devTrayIcon = DevTrayBadge.Apply(icon);
                return _devTrayIcon.Handle;
#else
                return icon.Handle;
#endif
            }
        }
        catch { }

        try
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exePath))
            {
                exePath = Process.GetCurrentProcess().MainModule?.FileName;
            }

            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                var hIcon = ExtractAssociatedIconHandle(exePath);
                if (hIcon != IntPtr.Zero) return hIcon;
            }
        }
        catch { }

        return LoadIcon(IntPtr.Zero, (IntPtr)32512); // IDI_APPLICATION
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ExtractIcon(
        IntPtr hInst,
        [MarshalAs(UnmanagedType.LPWStr)] string lpszExeFileName,
        int nIconIndex);

    private static IntPtr ExtractAssociatedIconHandle(string path)
    {
        try
        {
            var h = ExtractIcon(IntPtr.Zero, path, 0);
            if (h != IntPtr.Zero && h != (IntPtr)1) return h;
        }
        catch { }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        DetachPlacementAnchor();

        if (_isAdded)
        {
            Shell_NotifyIcon(NIM_DELETE, ref _nid);
            _isAdded = false;
        }

        if (_source != null)
        {
            try { _source.RemoveHook(HwndHook); } catch { }
            _source = null;
        }

        if (_hIcon != IntPtr.Zero)
        {
            try { DestroyIcon(_hIcon); } catch { }
            _hIcon = IntPtr.Zero;
        }
    }
}
