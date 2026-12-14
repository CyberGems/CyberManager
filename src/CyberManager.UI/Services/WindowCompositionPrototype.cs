using System.Windows;

namespace CyberManager.UI.Services;

/// <summary>
/// Opt-in A/B experiment for the main HWND only. Keep the normal profile, existing
/// WindowChrome and content unchanged; do not migrate dialogs, popups or the widget.
/// The choice must be applied before the window's native handle is created.
/// </summary>
internal static class WindowCompositionPrototype
{
    internal const string EnvironmentVariable = "CM_OPAQUE_MAIN_WINDOW";

    internal static void Apply(Window window) => Apply(window,
        string.Equals(Environment.GetEnvironmentVariable(EnvironmentVariable), "1", StringComparison.Ordinal));

    internal static void Apply(Window window, bool enabled)
    {
        if (!enabled) return;
        window.AllowsTransparency = false;
        window.SetResourceReference(Window.BackgroundProperty, "BgBrush");
    }
}
