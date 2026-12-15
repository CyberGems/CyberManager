using System.Windows;
using System.Windows.Media;

namespace CyberManager.UI.Services;

/// <summary>
/// The main window uses opaque composition by default. Keep the legacy layered
/// path available for diagnostics without migrating dialogs, popups or the widget.
/// Apply the override before the window's native handle is created.
/// </summary>
internal static class MainWindowComposition
{
    internal const string EnvironmentVariable = "CM_OPAQUE_MAIN_WINDOW";

    internal static void Apply(Window window) => Apply(window, Environment.GetEnvironmentVariable(EnvironmentVariable));

    internal static void Apply(Window window, string? value)
    {
        if (!string.Equals(value, "0", StringComparison.Ordinal)) return;
        window.AllowsTransparency = true;
        window.Background = Brushes.Transparent;
    }
}
