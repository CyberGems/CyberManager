using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace CyberManager.UI.Services;

/// <summary>
/// Builds the diagnostic report shared by the About dialog and the Help menus,
/// and copies it to the clipboard on behalf of the caller.
/// </summary>
public static class DiagnosticReport
{
    public static string Build(Window? ownerWindow = null)
    {
        var dpiLine = "Unknown";
        try
        {
            if (ownerWindow is { } win)
            {
                var dpi = VisualTreeHelper.GetDpi(win);
                dpiLine = $"{SystemParameters.PrimaryScreenWidth:0}x{SystemParameters.PrimaryScreenHeight:0}, DPI {dpi.PixelsPerInchX:0} ({dpi.DpiScaleX * 100:0}%)";
            }
        }
        catch { }

        return string.Join(Environment.NewLine,
            "CyberManager diagnostic report",
            "",
            $"- Version: {UpdateService.GetCurrentVersionLabel()}",
            $"- Install: {DescribeInstall()}",
            $"- OS: {RuntimeInformation.OSDescription}",
            $"- Display: {dpiLine}",
            $"- Language: {App.Settings.Language}",
            $"- Theme: {App.Settings.Theme}",
            $"- Check for updates on startup: {OnOff(App.Settings.AutoCheckForUpdates)}",
            $"- Suite suggestions: {OnOff(App.Settings.ShowSuiteRecommendations)}",
            $"- Global hotkey: {DescribeHotkey(App.Settings.GlobalHotkey)}",
            $"- Widget hotkey: {DescribeHotkey(App.Settings.WidgetHotkey)}",
            $"- Refresh interval: {App.Settings.RefreshIntervalMs:0} ms",
            $"- Runtime: {RuntimeInformation.FrameworkDescription}",
            $"- Local time: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz} ({TimeZoneInfo.Local.DisplayName})");
    }

    public static bool TryCopy(Window? ownerWindow = null)
    {
        try
        {
            Clipboard.SetText(Build(ownerWindow));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string DescribeHotkey(string hotkey) =>
        string.IsNullOrWhiteSpace(hotkey) ? "not set" : hotkey;

    private static string OnOff(bool value) => value ? "on" : "off";

    private static string DescribeInstall()
    {
        try
        {
            var dir = AppContext.BaseDirectory;
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            var installed =
                (!string.IsNullOrEmpty(programFiles) && dir.StartsWith(programFiles, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(programFilesX86) && dir.StartsWith(programFilesX86, StringComparison.OrdinalIgnoreCase));
            return installed ? "installed" : "portable or development";
        }
        catch
        {
            return "unknown";
        }
    }
}
