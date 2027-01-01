namespace CyberManager.UI.Controls;

internal static class KeyboardShortcuts
{
    internal const string About = "F1";
    internal const string Processes = "Ctrl+1";
    internal const string Performance = "Ctrl+2";
    internal const string Disks = "Ctrl+4";
    internal const string Startup = "Ctrl+5";
    internal const string SettingsTooltip = "Ctrl+3 / Ctrl+,";
    internal const string SettingsComma = "Ctrl+,";
    internal const string SettingsPeriod = "Ctrl+.";
    internal const string Search = "Ctrl+F";
    internal const string SearchAlternate = "Ctrl+E";
    internal const string Update = "Alt+U";
    internal const string ToggleCompact = "Alt+C";
    internal const string More = "Alt+M";
    internal const string TogglePin = "Alt+P";
    // The Windows gestures: Win+Down restores a maximized window or minimizes a
    // normal one, Win+Up maximizes, and Win+Left/Right snap. The app repeats
    // Up/Down only when the shell does not take them, which is the case for this
    // window's transparent surface.
    internal const string Minimize = "Win+↓";
    internal const string Restore = "Win+↓";
    internal const string Maximize = "Win+↑";
    internal const string Close = "Alt+F4";

    internal const string Refresh = "F5";
    internal const string PauseDetection = "Ctrl+P";
    internal const string RestartProcess = "Ctrl+R";
    internal const string RunNewTask = "Ctrl+N";
    internal const string CopyPath = "Ctrl+C";
    // Moved off Ctrl+Shift+C (a local action must not adopt a two-modifier chord). Takes
    // over Ctrl+I, whose old handler opened the Performance tab that Ctrl+2 already owns.
    internal const string CopyProcessInfo = "Ctrl+I";
    internal const string CopyProcessInfoWindow = "Ctrl+C";
    internal const string GroupByApp = "Ctrl+G";
    internal const string HideSystemProcesses = "Ctrl+H";
    internal const string DiskHeaderMenu = "Alt+H";
}
