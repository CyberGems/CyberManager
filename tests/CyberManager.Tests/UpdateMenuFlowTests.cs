using Xunit;

namespace CyberManager.Tests;

public class UpdateMenuFlowTests
{
    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static string ReadUiSource(params string[] parts) =>
        File.ReadAllText(Path.Combine([RepoRoot, "src", "CyberManager.UI", .. parts]));

    [Fact]
    public void MenuUpdateRowsOpenTheAboutDialogInsteadOfAnUpToDateModal()
    {
        // Both "Check for updates" rows (More menu and tray menu) go through
        // CheckForUpdatesFromShell. Like CyberWall, a pending update opens its notice and
        // otherwise the About dialog opens and runs the check in place; the small
        // confirmation dialog that only announced "you're up to date" must not come back.
        var updates = ReadUiSource("MainWindow.Updates.cs");
        var start = updates.IndexOf("private void CheckForUpdatesFromShell()", StringComparison.Ordinal);
        Assert.True(start >= 0, "CheckForUpdatesFromShell must stay the shared menu entry point.");
        var nextMember = updates.IndexOf("private void UpdatePill_UpdateRequested", start, StringComparison.Ordinal);
        Assert.True(nextMember > start);
        var block = updates[start..nextMember];

        Assert.Contains("if (_pendingUpdate is not null)", block);
        Assert.Contains("ShowUpdateNotice(activate: true);", block);
        Assert.Contains("ShowFromTray();", block);
        Assert.Contains("ShowAboutDialog(checkUpdatesNow: true);", block);
        Assert.DoesNotContain("ConfirmDialog.Show", block);
        Assert.DoesNotContain("ConfirmDialog.Show", updates);

        var shell = ReadUiSource("MainWindow.xaml.cs");
        Assert.Contains("private void MoreCheckUpdates_Click(object sender, RoutedEventArgs e) =>\n        CheckForUpdatesFromShell();", shell.Replace("\r\n", "\n"));

        var tray = ReadUiSource("Services", "TrayIconService.cs");
        Assert.Contains("_updateMenuItem.Click += (_, _) => _onCheckForUpdates?.Invoke();", tray);
        Assert.Contains("_subCheckUpdateItem.Click += (_, _) => _onCheckForUpdates?.Invoke();", tray);
    }

    [Fact]
    public void AboutRunsTheRequestedUpdateCheckInPlace()
    {
        // ShowAboutDialog(bool checkUpdatesNow) forwards the request to AboutView both when the
        // dialog is created and when it is already open, and AboutView exposes CheckUpdatesNow
        // as the single way to start the check from the button or from the menu flow.
        var about = ReadUiSource("MainWindow.About.cs");
        Assert.Contains("private void ShowAboutDialog(bool checkUpdatesNow = false)", about);
        Assert.Contains("if (checkUpdatesNow) _aboutWindow.AboutContent.CheckUpdatesNow();", about);
        Assert.Contains("if (checkUpdatesNow) dialog.Loaded += (_, _) => dialog.AboutContent.CheckUpdatesNow();", about);

        var view = ReadUiSource("Views", "AboutView.xaml.cs");
        Assert.Contains("public void CheckUpdatesNow()", view);
        Assert.Contains("UpdateCheckButton_Click(UpdateBtn, new RoutedEventArgs());", view);
    }
}
