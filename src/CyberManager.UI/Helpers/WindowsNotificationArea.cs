using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace CyberManager.UI.Helpers;

/// <summary>
/// Opens the Windows tray-icon settings page. On Windows 10, Settings lands on the
/// parent Taskbar page, so this invokes its nested icon-list link. On Windows 11,
/// try to expand and bring the tray-icon section into view instead. Navigation only:
/// never toggle an app's pin preference. UI Automation runs on a bounded STA worker.
/// </summary>
internal static class WindowsNotificationArea
{
    private const string TaskbarSettingsUri = "ms-settings:taskbar";
    private const string SettingsFrameClass = "ApplicationFrameWindow";
    private const string CoreWindowClass = "Windows.UI.Core.CoreWindow";

    // These are external Windows labels, independent of CyberManager's selected language.
    private static readonly string[] TraySectionFragments =
    [
        "other system tray icons", "taskbar corner overflow",
        "otros iconos de bandeja del sistema", "otros iconos de la bandeja del sistema",
        "desbordamiento de la esquina de la barra de tareas",
        "andere taskleistensymbole", "andere symbole der taskleiste", "überlauf in der taskleistenecke",
        "autres icônes de la barre d’état système", "autres icônes de la barre d'état système",
        "dépassement de capacité de l’angle de la barre des tâches",
        "altre icone della barra delle applicazioni", "overflow dell'angolo della barra delle applicazioni",
        "outros ícones da bandeja do sistema", "estouro do canto da barra de tarefas",
    ];

    private static readonly string[] IconListLinkFragments =
    [
        "icons appear on the taskbar",
        "iconos que aparecen",
        "iconos que aparecer",
        "seleccionar qué iconos",
        "seleccionar que iconos",
        "seleccionar los iconos",
        "symbole in der taskleiste",
        "icônes qui s'affichent",
        "icones qui s'affichent",
        "icone da visualizzare sulla barra",
        "ícones que aparecem na barra",
        "icones que aparecem na barra",
        "タスク",
        "选择哪些图标",
        "選擇哪些圖示",
    ];

    private static readonly string[] IconListPageFragments =
    [
        "always show all icons in the notification area",
        "mostrar siempre todos los iconos",
        "alle symbole im infobereich",
        "toujours afficher toutes les icônes",
        "toujours afficher toutes les icones",
        "mostra sempre tutte le icone nell'area di notifica",
        "sempre mostrar todos os ícones na área de notificação",
        "sempre mostrar todos os icones na area de notificacao",
        "通知領域",
        "始终在通知区域",
        "始終在通知區域",
    ];

    private static readonly string[] SettingsWindowTitles =
    [
        "Settings",
        "Configuración",
        "Einstellungen",
        "Paramètres",
        "Impostazioni",
        "Configurações",
        "設定",
        "设置",
    ];

    public static void OpenIconSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo(TaskbarSettingsUri) { UseShellExecute = true });
            var windows11 = GetWindowsBuildNumber() >= 22000;
            var worker = new Thread(() => TryOpenIconListPage(windows11))
            {
                IsBackground = true,
                Name = "cybermanager-tray-icon-settings",
            };
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to open Windows taskbar settings: {ex}");
        }
    }

    internal static bool IsIconListLink(string? name) => ContainsAny(name, IconListLinkFragments);

    internal static bool IsIconListPage(string? name) => ContainsAny(name, IconListPageFragments);

    internal static bool IsTrayIconSection(string? name) => ContainsAny(name, TraySectionFragments);

    internal static bool IsSettingsWindowTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return false;
        foreach (var candidate in SettingsWindowTitles)
        {
            if (title.Contains(candidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static void TryOpenIconListPage(bool windows11)
    {
        try
        {
            var deadline = DateTime.UtcNow.AddSeconds(12);
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    var window = FindSettingsWindow();
                    if (window != null && (windows11 ? TryRevealTrayIconSection(window)
                        : HasNamedFragment(window, IconListPageFragments) || TryInvokeIconListLink(window)))
                    {
                        return;
                    }
                }
                catch (ElementNotAvailableException)
                {
                    // Settings can replace its page while it is still opening.
                }

                Thread.Sleep(250);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Unable to navigate Windows tray icon settings: {ex}");
        }
    }

    private static AutomationElement? FindSettingsWindow()
    {
        var hwnd = FindSystemSettingsHwnd();
        if (hwnd == IntPtr.Zero) return null;

        var core = FindDescendantByClass(hwnd, CoreWindowClass);
        return AutomationElement.FromHandle(core != IntPtr.Zero ? core : hwnd);
    }

    private static IntPtr FindSystemSettingsHwnd()
    {
        foreach (var title in SettingsWindowTitles)
        {
            var hwnd = FindWindow(SettingsFrameClass, title);
            if (hwnd != IntPtr.Zero && IsWindowVisible(hwnd))
            {
                return hwnd;
            }
        }

        IntPtr found = IntPtr.Zero;
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || !IsSettingsWindowTitle(GetWindowTitle(hwnd)))
            {
                return true;
            }
            if (ClassNameEquals(hwnd, SettingsFrameClass) || IsSystemSettingsProcess(hwnd))
            {
                found = hwnd;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static bool IsSystemSettingsProcess(IntPtr hwnd)
    {
        try
        {
            _ = GetWindowThreadProcessId(hwnd, out var processId);
            using var process = Process.GetProcessById((int)processId);
            return string.Equals(process.ProcessName, "SystemSettings", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private static bool TryRevealTrayIconSection(AutomationElement window)
    {
        // Prefer the expander itself over a similarly named child TextBlock.
        var expanders = window.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.IsExpandCollapsePatternAvailableProperty, true));
        foreach (AutomationElement node in expanders)
        {
            if (!IsTrayIconSection(node.Current.Name)) continue;
            if (node.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out var pattern)
                && pattern is ExpandCollapsePattern expander)
            {
                if (expander.Current.ExpandCollapseState == ExpandCollapseState.Collapsed) expander.Expand();
                BringSectionIntoView(node);
                return true;
            }
        }

        // Some Settings builds expose only a focusable header. Focus/scroll it,
        // but do not Invoke or Toggle an unknown control and risk collapsing it.
        var nodes = window.FindAll(TreeScope.Descendants, Condition.TrueCondition);
        foreach (AutomationElement node in nodes)
        {
            if (IsTrayIconSection(node.Current.Name) && BringSectionIntoView(node)) return true;
        }
        return false;
    }

    private static bool BringSectionIntoView(AutomationElement node)
    {
        var navigated = false;
        if (node.TryGetCurrentPattern(ScrollItemPattern.Pattern, out var pattern) && pattern is ScrollItemPattern item)
        {
            item.ScrollIntoView();
            navigated = true;
        }
        if (node.Current.IsKeyboardFocusable)
        {
            node.SetFocus();
            navigated = true;
        }
        return navigated;
    }

    private static IntPtr FindDescendantByClass(IntPtr parent, string className)
    {
        var direct = FindWindowEx(parent, IntPtr.Zero, className, null);
        if (direct != IntPtr.Zero) return direct;

        var child = IntPtr.Zero;
        while (true)
        {
            child = FindWindowEx(parent, child, null, null);
            if (child == IntPtr.Zero) break;
            var nested = FindDescendantByClass(child, className);
            if (nested != IntPtr.Zero) return nested;
        }
        return IntPtr.Zero;
    }

    private static bool TryInvokeIconListLink(AutomationElement window)
    {
        if (InvokeMatching(window, ControlType.Hyperlink)) return true;
        if (InvokeMatching(window, ControlType.Button)) return true;
        return InvokeMatching(window, null);
    }

    private static bool InvokeMatching(AutomationElement window, ControlType? controlType)
    {
        Condition condition = controlType != null
            ? new PropertyCondition(AutomationElement.ControlTypeProperty, controlType)
            : Condition.TrueCondition;

        var nodes = window.FindAll(TreeScope.Descendants, condition);
        foreach (AutomationElement node in nodes)
        {
            string name;
            try
            {
                name = node.Current.Name;
            }
            catch
            {
                continue;
            }

            if (!IsIconListLink(name)) continue;
            if (node.TryGetCurrentPattern(InvokePattern.Pattern, out var pattern)
                && pattern is InvokePattern invoke)
            {
                invoke.Invoke();
                return true;
            }
        }
        return false;
    }

    private static bool HasNamedFragment(AutomationElement window, string[] fragments)
    {
        var nodes = window.FindAll(TreeScope.Descendants, Condition.TrueCondition);
        foreach (AutomationElement node in nodes)
        {
            string name;
            try
            {
                name = node.Current.Name;
            }
            catch
            {
                continue;
            }

            if (ContainsAny(name, fragments))
            {
                return true;
            }
        }
        return false;
    }

    private static bool ContainsAny(string? text, string[] fragments)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        foreach (var fragment in fragments)
        {
            if (text.Contains(fragment, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static int GetWindowsBuildNumber()
    {
        try
        {
            var version = new RtlOsVersionInfoEx { Size = Marshal.SizeOf<RtlOsVersionInfoEx>() };
            if (RtlGetVersion(ref version) == 0)
            {
                return version.BuildNumber;
            }
        }
        catch
        {
            // Fall back to Environment.OSVersion below.
        }
        return Environment.OSVersion.Version.Build;
    }

    private static string GetWindowTitle(IntPtr hwnd)
    {
        var buffer = new char[256];
        var len = GetWindowText(hwnd, buffer, buffer.Length);
        return len > 0 ? new string(buffer, 0, len) : string.Empty;
    }

    private static bool ClassNameEquals(IntPtr hwnd, string className)
    {
        var buffer = new char[256];
        var len = GetClassName(hwnd, buffer, buffer.Length);
        return len > 0 && MemoryExtensions.Equals(buffer.AsSpan(0, len), className.AsSpan(), StringComparison.Ordinal);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RtlOsVersionInfoEx
    {
        public int Size;
        public int MajorVersion;
        public int MinorVersion;
        public int BuildNumber;
        public int PlatformId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string ServicePack;
        public short ServicePackMajor;
        public short ServicePackMinor;
        public short SuiteMask;
        public byte ProductType;
        public byte Reserved;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("ntdll.dll")]
    private static extern int RtlGetVersion(ref RtlOsVersionInfoEx versionInfo);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, [Out] char[] lpClassName, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, [Out] char[] lpString, int nMaxCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
}
