using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ConfirmationPreferencesTests
{
    [Fact]
    public void ListCoversEverySuppressibleActionAndKeepsPreferencesIndependent()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src/CyberManager.UI"))) directory = directory.Parent;
        Assert.NotNull(directory);
        var source = File.ReadAllText(Path.Combine(directory.FullName, "src/CyberManager.UI/MainWindow.ProcessCommands.cs")) +
            File.ReadAllText(Path.Combine(directory.FullName, "src/CyberManager.UI/Views/StartupView.xaml.cs"));
        var used = Regex.Matches(source, "\"(?:process|startup)\\.[a-z-]+\"").Select(m => m.Value.Trim('"')).ToHashSet(StringComparer.Ordinal);
        var registered = ConfirmationPreferences.All.SelectMany(p => p.Keys).ToArray();
        Assert.Equal(registered.Length, registered.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(used.Order(StringComparer.Ordinal), registered.Where(k => !k.StartsWith(CloseWindowDialog.RememberedActionKeyPrefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        foreach (var preference in ConfirmationPreferences.All)
        {
            var settings = new AppSettings();
            foreach (var key in registered) settings.SetConfirmationSuppressed(key, true);
            settings.SetConfirmationSuppressed("future.action", true);
            preference.AskAgain(settings);
            Assert.False(preference.IsSuppressed(settings));
            foreach (var other in registered.Except(preference.Keys, StringComparer.Ordinal)) Assert.True(settings.IsConfirmationSuppressed(other));
            Assert.True(settings.IsConfirmationSuppressed("future.action"));
        }
        var close = ConfirmationPreferences.All.Single(p => p.Keys.Contains(CloseWindowDialog.RememberedActionKeyPrefix + "quit"));
        var closeSettings = new AppSettings();
        closeSettings.SetConfirmationSuppressed(CloseWindowDialog.RememberedActionKeyPrefix + "quit", true);
        close.AskAgain(closeSettings);
        Assert.Null(CloseWindowDialog.ReadRememberedAction(closeSettings));
    }

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task ReactivationButtonChangesOnlyItsActionAndNotifiesTheHost(AppTheme theme)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var settings = new AppSettings();
                settings.SetConfirmationSuppressed("startup.disable", true);
                settings.SetConfirmationSuppressed("process.kill", true);
                var control = new ConfirmationPreferencesControl();
                ThemeManager.FillResources(control.Resources, theme, AccentTints.DefaultId);
                var changed = 0;
                control.PreferencesChanged += (_, _) => changed++;
                control.LoadPreferences(settings);
                Assert.Equal(ConfirmationPreferences.All.Count, control.Children.Count);
                var rows = control.Children.Cast<Border>().Select(b => Assert.IsType<Grid>(b.Child)).ToArray();
                var index = ConfirmationPreferences.All.ToList().FindIndex(p => p.Keys.Contains("startup.disable"));
                var button = Assert.IsType<Button>(rows[index].Children[2]);
                Assert.True(button.IsEnabled);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.False(button.IsEnabled);
                Assert.False(settings.IsConfirmationSuppressed("startup.disable"));
                Assert.True(settings.IsConfirmationSuppressed("process.kill"));
                Assert.Equal(1, changed);
                Assert.Single(rows.Select(r => Assert.IsType<Button>(r.Children[2])), b => b.IsEnabled);
                completion.SetResult();
            }
            catch (Exception exception) { completion.SetException(exception); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
