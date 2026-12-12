using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Dialogs;

namespace CyberManager.UI.Services;

internal sealed record ConfirmationPreference(string? GroupKey, string LabelKey, params string[] Keys)
{
    internal string DisplayName => GroupKey is null ? Strings.T(LabelKey)
        : Strings.T("ConfirmationActionLabel", Strings.T(GroupKey), Strings.T(LabelKey));

    internal bool IsSuppressed(AppSettings settings) => Keys.Any(settings.IsConfirmationSuppressed);

    internal void AskAgain(AppSettings settings)
    {
        foreach (var key in Keys) settings.SetConfirmationSuppressed(key, false);
    }
}

/// <summary>Each remembered action is restored independently; unknown preferences are preserved.</summary>
internal static class ConfirmationPreferences
{
    internal static IReadOnlyList<ConfirmationPreference> All { get; } =
    [
        new("NavProcesses", "Kill", "process.kill"),
        new("NavProcesses", "ConfirmationEndSelection", "process.kill-selection"),
        new("NavProcesses", "KillTree", "process.kill-tree"),
        new("NavProcesses", "Suspend", "process.suspend"),
        new("NavProcesses", "Resume", "process.resume"),
        new("NavProcesses", "Restart", "process.restart"),
        new("NavStartup", "StartupActionEnable", "startup.enable"),
        new("NavStartup", "StartupActionDisable", "startup.disable"),
        new("NavStartup", "StartupActionUndo", "startup.undo"),
        new("NavStartup", "StartupActionRemove", "startup.remove"),
        new("NavStartup", "StartupUndoRemoval", "startup.undo-removal"),
        new(null, "CloseWindowTitle", CloseWindowDialog.RememberedActionKeyPrefix + "tray", CloseWindowDialog.RememberedActionKeyPrefix + "quit"),
    ];
}
