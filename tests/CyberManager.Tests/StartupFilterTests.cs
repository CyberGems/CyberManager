using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Xml.Linq;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using CyberManager.UI.Views;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class StartupFilterTests
{
    [Fact]
    public Task RestoringOrLocalizingTheFilterDoesNotWritePreferences() => OnSta(() =>
    {
        var view = new StartupView();
        var settings = new AppSettings { StartupFilter = StartupEntryFilter.Missing };
        var changes = 0;
        view.FilterPreferenceChanged += filter => { settings.StartupFilter = filter; changes++; };
        view.RestoreFilterPreference(settings.StartupFilter);
        var selector = (ComboBox)view.FindName("StateFilter");
        Assert.Equal(3, selector.SelectedIndex); Assert.Equal(0, changes);
        view.RefreshLocalization(); Assert.Equal(0, changes);
        selector.SelectedIndex = 2;
        Assert.Equal(StartupEntryFilter.Disabled, settings.StartupFilter); Assert.Equal(1, changes);
        view.RestoreFilterPreference(StartupEntryFilter.All);
        Assert.Equal(0, selector.SelectedIndex); Assert.Equal(1, changes);
        view.RestoreFilterPreference((StartupEntryFilter)99);
        Assert.Equal(0, selector.SelectedIndex); Assert.Equal(1, changes);
    });

    private static StartupAppInfo Entry(string name, bool enabled, bool missing = false) =>
        new(name, "CyberGems", @"C:\CyberGems Samples\app.exe", StartupEntrySource.RegistryUser, enabled, "Run", name)
        { MissingTargetPath = missing ? @"C:\CyberGems Samples\missing.exe" : null };

    private static readonly StartupAppInfo[] Entries =
    [Entry("Alpha", true), Entry("Beta", false), Entry("Gamma", true, true), Entry("Delta", false, true), Entry("UnknownTarget", true)];

    [Fact]
    public void StateAndMissingFiltersIntersectSearchInEveryShippedLanguage()
    {
        foreach (var language in Languages.All)
        {
            using var scope = Strings.UseLanguage(language);
            var rows = Entries.Select(entry => new StartupRowViewModel(entry, entry.Publisher,
                Strings.T("StartupSourceRegistryUser"), Strings.T(entry.IsEnabled ? "StartupEnabled" : "StartupDisabled"))).ToArray();
            string[] Names(string query, StartupEntryFilter filter) => rows.Where(row => row.Matches(query, filter)).Select(row => row.Name).Order().ToArray();
            Assert.Equal(["Alpha", "Beta", "Delta", "Gamma", "UnknownTarget"], Names("", StartupEntryFilter.All));
            Assert.Equal(["Alpha", "Gamma", "UnknownTarget"], Names("", StartupEntryFilter.Enabled));
            Assert.Equal(["Beta", "Delta"], Names("", StartupEntryFilter.Disabled));
            Assert.Equal(["Delta", "Gamma"], Names("", StartupEntryFilter.Missing));
            Assert.Equal(["Gamma"], Names(" gAmMa ", StartupEntryFilter.Missing));
            Assert.Equal(["Delta"], Names(Strings.T("StartupDisabled"), StartupEntryFilter.Missing));
            Assert.Equal(["Delta", "Gamma"], Names("CyberGems", StartupEntryFilter.Missing));
            Assert.Equal(["Delta", "Gamma"], Names(Strings.T("StartupSourceRegistryUser"), StartupEntryFilter.Missing));
            Assert.Empty(Names("UnknownTarget", StartupEntryFilter.Missing));
            Assert.Empty(Names("Alpha", StartupEntryFilter.Disabled));
        }
    }

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task FilterSurvivesLocalizationAndReloadAndSwitchesExposeTheirState(AppTheme theme) => OnSta(() =>
    {
        var view = new StartupView();
        ThemeManager.FillResources(view.Resources, theme, AccentTints.DefaultId);
        view.ApplyEntries(Entries);
        var stateTemplate = LoadStateTemplate();
        var filter = (ComboBox)view.FindName("StateFilter");
        var search = (TextBox)view.FindName("SearchBox");
        var grid = (DataGrid)view.FindName("StartupGrid");
        Assert.Equal(4, filter.Items.Count);
        filter.SelectedIndex = 3;
        Assert.Equal(2, grid.Items.Count);
        search.Text = " gamma "; Assert.Single(grid.Items.Cast<object>());
        ((Button)view.FindName("ClearSearch")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Empty(search.Text); Assert.Equal(2, grid.Items.Count); Assert.Equal(3, filter.SelectedIndex);
        search.Text = "nothing matches";
        Assert.Empty(grid.Items.Cast<object>());
        Assert.Equal(Strings.T("StartupNoMatches"), ((TextBlock)view.FindName("EmptyStateText")).Text);
        Assert.Equal(Strings.T("StartupCount", 0), ((TextBlock)view.FindName("CountText")).Text);
        search.Clear();

        foreach (var language in Languages.All)
        {
            using var scope = Strings.UseLanguage(language);
            view.RefreshLocalization();
            Assert.Equal(3, filter.SelectedIndex); Assert.Equal(2, grid.Items.Count);
            Assert.Equal(Strings.T("StartupFilterMissing"), filter.SelectedItem);
            view.ApplyEntries(Entries); Assert.Equal(3, filter.SelectedIndex); Assert.Equal(2, grid.Items.Count);
            var column = Assert.IsType<DataGridTemplateColumn>(grid.Columns[0]);
            Assert.Same(view.FindName("StatusColumn"), column);
            foreach (var row in grid.Items.Cast<StartupRowViewModel>())
            {
                var cell = Assert.IsType<Viewbox>(stateTemplate.LoadContent());
                ThemeManager.FillResources(cell.Resources, theme, AccentTints.DefaultId);
                cell.DataContext = row;
                cell.Measure(new Size(72, 32)); cell.Arrange(new Rect(0, 0, 38, 21)); cell.UpdateLayout();
                var toggle = Assert.IsType<CheckBox>(cell.Child);
                Assert.Equal(row.Status, toggle.ToolTip);
                var peer = Assert.IsType<CheckBoxAutomationPeer>(UIElementAutomationPeer.CreatePeerForElement(toggle));
                Assert.Equal(row.ToggleAutomationName, peer.GetName());
                var provider = Assert.IsAssignableFrom<IToggleProvider>(peer.GetPattern(PatternInterface.Toggle));
                Assert.Equal(row.IsEnabled ? ToggleState.On : ToggleState.Off, provider.ToggleState);
            }
        }
    });

    private static DataTemplate LoadStateTemplate()
    {
        var directory = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !System.IO.File.Exists(System.IO.Path.Combine(directory.FullName, "src/CyberManager.UI/App.xaml"))) directory = directory.Parent;
        Assert.NotNull(directory);
        XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        var document = XDocument.Load(System.IO.Path.Combine(directory.FullName, "src/CyberManager.UI/App.xaml"));
        var style = document.Descendants(presentation + "Style").Single(element => (string?)element.Attribute(xaml + "Key") == "SuiteToggleSwitch");
        var view = XDocument.Load(System.IO.Path.Combine(directory.FullName, "src/CyberManager.UI/Views/StartupView.xaml"));
        var column = view.Descendants(presentation + "DataGridTemplateColumn").Single(element => (string?)element.Attribute(xaml + "Name") == "StatusColumn");
        var template = new XElement(column.Descendants(presentation + "DataTemplate").Single());
        var toggle = template.Descendants(presentation + "CheckBox").Single();
        // A detached XAML template has no code-behind. Verify the real handler
        // before removing only that event from the copy used for peer inspection.
        Assert.Equal("StartupToggleSwitch_Click", (string?)toggle.Attribute("Click"));
        toggle.Attribute("Click")!.Remove();
        template.SetAttributeValue(xaml + "Key", "StartupStateCell");
        var wrapper = new XElement(presentation + "ResourceDictionary", new XAttribute(XNamespace.Xmlns + "x", xaml), new XElement(style), template);
        return (DataTemplate)((ResourceDictionary)XamlReader.Parse(wrapper.ToString()))["StartupStateCell"];
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() => { try { action(); completion.SetResult(); } catch (Exception error) { completion.SetException(error); } }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
