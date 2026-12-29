using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Builds the real tray menu without the native shell icon and checks the behaviour the suite
/// tray standard promises: the Help submenu order and separator groups, localized labels on a
/// language switch, wired actions, the inline widget switch row and the update notice row.
/// </summary>
[Collection("StringsSequential")]
public class TrayMenuStructureTests
{
    private const BindingFlags InstanceFlags = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly string[] HelpFields =
    [
        "_subShortcutsItem", "_subDocsItem", "_subFaqItem", "_subChangelogItem",
        "_subReportIssueItem", "_subCopyDiagnosticsItem", null!,
        "_starItem", "_subWebsiteItem", "_subDonateItem", null!,
        "_subTrayPinItem", null!,
        "_subCheckUpdateItem", "_subAboutItem",
    ];

    private static readonly Dictionary<string, string> HelpLabelKeys = new()
    {
        ["_subShortcutsItem"] = "ShortcutsSheetTitle",
        ["_subDocsItem"] = "OnlineDocs",
        ["_subFaqItem"] = "Faq",
        ["_subChangelogItem"] = "Changelog",
        ["_subReportIssueItem"] = "ReportIssue",
        ["_subCopyDiagnosticsItem"] = "DiagnosticInfo",
        ["_starItem"] = "GitHubStar",
        ["_subWebsiteItem"] = "Website",
        ["_subDonateItem"] = "Donate",
        ["_subTrayPinItem"] = "TrayMenuPinTip",
        ["_subCheckUpdateItem"] = "CheckForUpdates",
        ["_subAboutItem"] = "AboutCyberManager",
    };

    [Fact]
    public Task TrayMenu_BuildsTheStandardHelpSubmenuWithLocalizedLabelsAndWiredActions() => OnSta(() =>
    {
        var settingsField = typeof(App).GetField("<Settings>k__BackingField", BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("App.Settings backing field not found.");
        var previousSettings = settingsField.GetValue(null);
        var previousLanguage = Strings.Current;
        settingsField.SetValue(null, new AppSettings
        {
            GlobalHotkey = "Ctrl+Alt+M",
            WidgetHotkey = "Ctrl+Alt+W",
            ShowSuiteRecommendations = true,
        });

        try
        {
            using var tray = new TrayIconService();
            tray.UpdateTheme();

            var help = GetField<MenuItem>(tray, "_helpMenuItem");
            var items = help.Items.Cast<object>().ToArray();
            Assert.Equal(HelpFields.Length, items.Length);
            for (var index = 0; index < HelpFields.Length; index++)
            {
                if (HelpFields[index] is null)
                    Assert.IsType<Separator>(items[index]);
                else
                    Assert.Same(GetField<MenuItem>(tray, HelpFields[index]), items[index]);
            }

            foreach (var language in Languages.All)
            {
                using var scope = Strings.UseLanguage(language);
                tray.UpdateLocalization();
                Assert.Equal(Strings.T("Help"), help.Header);
                foreach (var (field, key) in HelpLabelKeys)
                    Assert.Equal(Strings.T(key), GetField<MenuItem>(tray, field).Header);
            }

            var website = GetField<MenuItem>(tray, "_subWebsiteItem");
            var websiteIcon = Assert.IsType<System.Windows.Shapes.Path>(website.Icon);
            const string diamond = "M 6 3 H 18 L 22 9 L 12 21 L 2 9 Z M 2 9 H 22 M 10 3 L 8 9 L 12 21 L 16 9 L 14 3";
            Assert.Equal(
                Geometry.Parse(diamond).ToString(CultureInfo.InvariantCulture),
                websiteIcon.Data.ToString(CultureInfo.InvariantCulture));

            var calls = new List<string>();
            SetField(tray, "_onOpenShortcuts", (Action)(() => calls.Add("shortcuts")));
            SetField(tray, "_onOpenTrayPinTip", (Action)(() => calls.Add("tray-pin")));
            SetField(tray, "_onCheckForUpdates", (Action)(() => calls.Add("check-updates")));
            SetField(tray, "_onOpenAbout", (Action)(() => calls.Add("about")));
            SetField(tray, "_onExit", (Action)(() => calls.Add("exit")));

            Click(GetField<MenuItem>(tray, "_subShortcutsItem"));
            Click(GetField<MenuItem>(tray, "_subTrayPinItem"));
            Click(GetField<MenuItem>(tray, "_subCheckUpdateItem"));
            Click(GetField<MenuItem>(tray, "_subAboutItem"));
            Click(GetField<MenuItem>(tray, "_headerMenuItem"));
            Click(GetField<MenuItem>(tray, "_exitMenuItem"));
            Assert.Equal(["shortcuts", "tray-pin", "check-updates", "about", "about", "exit"], calls);

            var widget = GetField<MenuItem>(tray, "_widgetMenuItem");
            Assert.True(widget.IsCheckable);
            Assert.Equal(MenuRowTags.SwitchRow, widget.Tag);
            Assert.True(widget.StaysOpenOnClick);
            tray.SetWidgetChecked(true);
            Assert.True(widget.IsChecked);

            var update = GetField<MenuItem>(tray, "_updateMenuItem");
            Assert.Equal(Visibility.Collapsed, update.Visibility);
            tray.SetUpdateAvailable("v9.9.9");
            Assert.Equal(Visibility.Visible, update.Visibility);
            Assert.Equal(Strings.T("UpdateAvailable", "v9.9.9"), update.Header);
            Assert.Equal(Strings.T("UpdateAvailable", "v9.9.9"), AutomationProperties.GetName(update));
        }
        finally
        {
            Strings.Current = previousLanguage;
            settingsField.SetValue(null, previousSettings);
        }
    });

    private static T GetField<T>(TrayIconService tray, string name) =>
        (T)typeof(TrayIconService).GetField(name, InstanceFlags)!.GetValue(tray)!;

    private static void SetField(TrayIconService tray, string name, Action value) =>
        typeof(TrayIconService).GetField(name, InstanceFlags)!.SetValue(tray, value);

    private static void Click(MenuItem item) => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
