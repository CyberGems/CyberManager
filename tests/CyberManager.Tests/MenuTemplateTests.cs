using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Xml.Linq;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The tray widget row renders the shared pill switch instead of a check glyph. These tests
/// load the real styles out of App.xaml (no copy in the test), apply them to a MenuItem, and
/// assert both halves of that contract: a SwitchRow shows the switch and hides the check, and
/// any other row keeps the check glyph with no switch. The template is what a screenshot cannot
/// protect in CI.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class MenuTemplateTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    // In App.xaml the prefix maps without an assembly because the styles live in that same
    // assembly. The extracted dictionary is parsed from the test process, so the prefix has to
    // name the assembly; elements are re-namespaced to match when the style is copied.
    private static readonly XNamespace ControlsNamespace = "clr-namespace:CyberManager.UI.Controls";
    private static readonly XNamespace ControlsWithAssembly = "clr-namespace:CyberManager.UI.Controls;assembly=CyberManager";

    [Fact]
    public Task SwitchRow_RendersTheInlineSwitchAndHidesTheCheckGlyph() => OnSta(() =>
        Inspect(isChecked: true, tag: "SwitchRow", (toggle, check) =>
        {
            Assert.Equal(Visibility.Visible, toggle.Visibility);
            Assert.Equal(Visibility.Collapsed, check.Visibility);
            Assert.True(toggle.IsChecked, "the switch reflects the checked state");
        }));

    [Fact]
    public Task PlainCheckableRow_KeepsTheCheckGlyphAndNoSwitch() => OnSta(() =>
        Inspect(isChecked: true, tag: null, (toggle, check) =>
        {
            Assert.Equal(Visibility.Collapsed, toggle.Visibility);
            Assert.Equal(Visibility.Visible, check.Visibility);
        }));

    [Fact]
    public Task SwitchRow_Unchecked_RendersTheSwitchOff() => OnSta(() =>
        Inspect(isChecked: false, tag: "SwitchRow", (toggle, check) =>
        {
            Assert.Equal(Visibility.Visible, toggle.Visibility);
            Assert.Equal(Visibility.Collapsed, check.Visibility);
            Assert.False(toggle.IsChecked, "an unchecked row shows the switch off");
        }));

    /// <summary>
    /// All four widget rows must read the same: the tray entry and the three metrics-card context
    /// menus. The card menus live in MainWindow.xaml, so this reads that file and checks the
    /// rows by name, which is cheap and catches a row that drops back to a plain check mark.
    /// </summary>
    [Fact]
    public void MetricsCardMenus_CarryTheSwitchRowTag()
    {
        var mainXaml = FindRepositoryFile(Path.Combine("src", "CyberManager.UI", "MainWindow.xaml"));
        var document = XDocument.Load(mainXaml);

        foreach (var name in new[] { "CpuMenuWidgetItem", "RamMenuWidgetItem", "DiskMenuWidgetItem" })
        {
            var element = document.Descendants()
                .SingleOrDefault(e => (string?)e.Attribute(Xaml + "Name") == name);
            Assert.True(element != null, $"{name} is missing from MainWindow.xaml");
            Assert.Equal("SwitchRow", (string?)element!.Attribute("Tag"));
        }
    }

    private static readonly string[] HelpMenuRowKeys =
    [
        "ShortcutsSheetTitle",
        "OnlineDocs",
        "Faq",
        "Changelog",
        "ReportIssue",
        "DiagnosticInfo",
        "GitHubStar",
        "Website",
        "Donate",
        "TrayMenuPinTip",
        "CheckForUpdates",
        "AboutCyberManager",
    ];

    private static readonly string[] ExpectedMoreHelpRows =
    [
        "MoreShortcutsItem", "MoreDocsItem", "MoreFaqItem", "MoreChangelogItem", "MoreReportIssueItem",
        "MoreCopyDiagnosticsItem", "Separator", "MoreStarItem", "MoreWebsiteItem", "Separator", "MoreTrayPinItem", "Separator",
        "MoreCheckUpdatesItem", "MoreAboutItem",
    ];

    /// <summary>
    /// The Help submenu of the in-app More menu follows the suite standard: Donate stays as the
    /// first row of the menu itself, Star on GitHub moves into Help, and every row keeps the
    /// fixed order and binding keys from SUITE-TRAY-HELP.md.
    /// </summary>
    [Fact]
    public void MoreMenu_HelpSubmenuMatchesTheSuiteStandard()
    {
        var mainXaml = FindRepositoryFile(Path.Combine("src", "CyberManager.UI", "MainWindow.xaml"));
        var document = XDocument.Load(mainXaml);
        var moreMenu = document.Descendants(Presentation + "ContextMenu")
            .Single(e => (string?)e.Attribute(Xaml + "Name") == "MoreOptionsMenu");
        var topRows = moreMenu.Elements()
            .Where(e => e.Name == Presentation + "MenuItem" || e.Name == Presentation + "Separator")
            .ToList();
        Assert.Equal("MoreDonateItem", (string?)topRows[0].Attribute(Xaml + "Name"));
        Assert.DoesNotContain(topRows, e => (string?)e.Attribute(Xaml + "Name") == "MoreStarItem");

        var helpItem = topRows.Single(e => (string?)e.Attribute(Xaml + "Name") == "MoreHelpItem");
        Assert.Contains("[Help]", (string?)helpItem.Attribute("Header") ?? "");
        var helpRows = helpItem.Elements()
            .Where(e => e.Name == Presentation + "MenuItem" || e.Name == Presentation + "Separator")
            .ToList();
        Assert.Equal(ExpectedMoreHelpRows, helpRows.Select(e => e.Name == Presentation + "Separator"
            ? "Separator"
            : (string?)e.Attribute(Xaml + "Name") ?? "?"));

        var expectedBindings = new Dictionary<string, string>
        {
            ["MoreShortcutsItem"] = "ShortcutsSheetTitle",
            ["MoreDocsItem"] = "OnlineDocs",
            ["MoreFaqItem"] = "Faq",
            ["MoreChangelogItem"] = "Changelog",
            ["MoreReportIssueItem"] = "ReportIssue",
            ["MoreCopyDiagnosticsItem"] = "DiagnosticInfo",
            ["MoreStarItem"] = "GitHubStar",
            ["MoreWebsiteItem"] = "Website",
            ["MoreTrayPinItem"] = "TrayMenuPinTip",
            ["MoreCheckUpdatesItem"] = "CheckForUpdates",
            ["MoreAboutItem"] = "AboutCyberManager",
        };
        foreach (var (name, key) in expectedBindings)
        {
            var row = helpRows.Single(e => (string?)e.Attribute(Xaml + "Name") == name);
            Assert.Contains($"[{key}]", (string?)row.Attribute("Header") ?? "");
        }

        // The website row shares the suite diamond glyph used by More from CyberGems.
        var websiteRow = helpRows.Single(e => (string?)e.Attribute(Xaml + "Name") == "MoreWebsiteItem");
        var websitePath = websiteRow.Descendants(Presentation + "Path").First();
        Assert.Equal(
            "M 6 3 H 18 L 22 9 L 12 21 L 2 9 Z M 2 9 H 22 M 10 3 L 8 9 L 12 21 L 16 9 L 14 3",
            (string?)websitePath.Attribute("Data"));

        // Language switches relabel the rows through code-behind, so the same keys must be used there.
        var shell = File.ReadAllText(FindRepositoryFile(Path.Combine("src", "CyberManager.UI", "MainWindow.xaml.cs")));
        foreach (var (name, key) in expectedBindings.Where(pair => pair.Key != "MoreShortcutsItem"))
        {
            Assert.Contains($"{name}.Header = Strings.T(\"{key}\")", shell);
        }
    }

    [Fact]
    public void HelpMenuLabels_MatchTheSuiteStandard()
    {
        var catalogs = ReadLocaleCatalogs();
        Assert.Equal("Help", catalogs["en"]["Help"]);
        Assert.Equal("Keyboard shortcuts", catalogs["en"]["ShortcutsSheetTitle"]);
        Assert.Equal("Online documentation", catalogs["en"]["OnlineDocs"]);
        Assert.Equal("FAQ", catalogs["en"]["Faq"]);
        Assert.Equal("Changelog", catalogs["en"]["Changelog"]);
        Assert.Equal("Report an issue", catalogs["en"]["ReportIssue"]);
        Assert.Equal("Copy diagnostic info", catalogs["en"]["DiagnosticInfo"]);
        Assert.Equal("Star on GitHub", catalogs["en"]["GitHubStar"]);
        Assert.Equal("Official website", catalogs["en"]["Website"]);
        Assert.Equal("Donate", catalogs["en"]["Donate"]);
        Assert.Equal("Keep visible in tray...", catalogs["en"]["TrayMenuPinTip"]);
        Assert.Equal("Check for updates...", catalogs["en"]["CheckForUpdates"]);
        Assert.Equal("About CyberManager...", catalogs["en"]["AboutCyberManager"]);

        Assert.Equal("Ayuda", catalogs["es"]["Help"]);
        Assert.Equal("Atajos de teclado", catalogs["es"]["ShortcutsSheetTitle"]);
        Assert.Equal("Documentación online", catalogs["es"]["OnlineDocs"]);
        Assert.Equal("Preguntas frecuentes", catalogs["es"]["Faq"]);
        Assert.Equal("Registro de cambios", catalogs["es"]["Changelog"]);
        Assert.Equal("Reportar un problema", catalogs["es"]["ReportIssue"]);
        Assert.Equal("Copiar info de diagnóstico", catalogs["es"]["DiagnosticInfo"]);
        Assert.Equal("Dar una estrella en GitHub", catalogs["es"]["GitHubStar"]);
        Assert.Equal("Sitio web oficial", catalogs["es"]["Website"]);
        Assert.Equal("Donar", catalogs["es"]["Donate"]);
        Assert.Equal("Mantener visible en la bandeja...", catalogs["es"]["TrayMenuPinTip"]);
        Assert.Equal("Buscar actualizaciones...", catalogs["es"]["CheckForUpdates"]);
        Assert.Equal("Acerca de CyberManager...", catalogs["es"]["AboutCyberManager"]);

        foreach (var (language, catalog) in catalogs)
        {
            foreach (var key in HelpMenuRowKeys)
            {
                Assert.True(catalog.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value),
                    $"{language}: {key} is missing or empty");
                Assert.DoesNotContain('\n', value!);
                Assert.DoesNotContain('\r', value!);
            }
        }
    }

    /// <summary>
    /// No Help row may clip its label. The rows are measured with the shipped ModernMenuItem style
    /// and every translated label the app ships, in all three themes.
    /// </summary>
    [Fact]
    public Task HelpMenuRows_FitTheirFullLocalizedLabelsInEveryTheme() => OnSta(() =>
    {
        var labels = ReadLocaleCatalogs()
            .SelectMany(pair => HelpMenuRowKeys.Select(key => pair.Value[key]))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        foreach (var theme in new[]
        {
            CyberManager.Common.Settings.AppTheme.CyberManager,
            CyberManager.Common.Settings.AppTheme.Gray,
            CyberManager.Common.Settings.AppTheme.Light,
        })
        {
            var resources = LoadMenuStyles();
            CyberManager.UI.Services.ThemeManager.FillResources(
                resources, theme, CyberManager.UI.Services.AccentTints.DefaultId);
            var stack = new StackPanel();
            var items = labels
                .Select(label => new MenuItem { Header = label, Style = (Style)resources["ModernMenuItem"] })
                .ToList();
            foreach (var item in items) stack.Children.Add(item);
            var window = new Window
            {
                Left = -10000,
                Top = -10000,
                Width = 1200,
                Height = 900,
                ShowActivated = false,
                ShowInTaskbar = false,
                Content = stack,
                Resources = resources,
            };
            try
            {
                window.Show();
                window.UpdateLayout();
                foreach (var item in items)
                {
                    item.ApplyTemplate();
                    item.UpdateLayout();
                    var text = FindTextBlock(item)
                        ?? throw new InvalidOperationException($"no TextBlock rendered for '{item.Header}'");
                    Assert.Equal(item.Header, text.Text);
                    Assert.Equal(TextTrimming.None, text.TextTrimming);
                    Assert.Equal(TextWrapping.NoWrap, text.TextWrapping);
                    Assert.True(text.DesiredSize.Width > 0, $"{theme}: '{text.Text}' has no measured width");
                    Assert.True(text.ActualWidth + 0.5 >= text.DesiredSize.Width,
                        $"{theme}: '{text.Text}' is clipped ({text.ActualWidth:F1} < {text.DesiredSize.Width:F1})");
                    Assert.True(item.ActualWidth + 0.5 >= item.DesiredSize.Width,
                        $"{theme}: row '{text.Text}' is clipped ({item.ActualWidth:F1} < {item.DesiredSize.Width:F1})");
                }
            }
            finally
            {
                window.Close();
            }
        }
    });

    private static Dictionary<string, Dictionary<string, string>> ReadLocaleCatalogs()
    {
        var enPath = FindRepositoryFile(Path.Combine("src", "CyberManager.Common", "I18n", "Locales", "en.json"));
        var directory = Path.GetDirectoryName(enPath)!;
        return Directory.GetFiles(directory, "*.json")
            .ToDictionary(
                path => Path.GetFileNameWithoutExtension(path),
                path => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!);
    }

    private static TextBlock? FindTextBlock(DependencyObject root)
    {
        for (var index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, index);
            if (child is TextBlock block) return block;
            var nested = FindTextBlock(child);
            if (nested != null) return nested;
        }
        return null;
    }

    /// <summary>
    /// Builds the real row, shows it offscreen so the template is applied and its triggers run,
    /// hands both named indicators to the assertions, then closes the window.
    /// </summary>
    [Theory]
    [InlineData(CyberManager.Common.Settings.AppTheme.CyberManager)]
    [InlineData(CyberManager.Common.Settings.AppTheme.Gray)]
    [InlineData(CyberManager.Common.Settings.AppTheme.Light)]
    public Task PopupShadowsLeaveTransparentCorners(CyberManager.Common.Settings.AppTheme theme) => OnSta(() =>
    {
        var resources = LoadMenuStyles();
        CyberManager.UI.Services.ThemeManager.FillResources(resources, theme, CyberManager.UI.Services.AccentTints.DefaultId);
        var button = new Button { Content = "Menu" };
        var window = new Window { Content = button, Resources = resources, Width = 300, Height = 200,
            Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        var menu = new ContextMenu { Style = (Style)resources["ModernContextMenu"], Resources = resources, PlacementTarget = button };
        var parent = new MenuItem { Header = "Parent", Style = (Style)resources["ModernMenuItem"] };
        parent.Items.Add(new MenuItem { Header = "Child", Style = (Style)resources["ModernMenuItem"] });
        menu.Items.Add(parent);
        try
        {
            window.Show();
            menu.IsOpen = true;
            menu.UpdateLayout();
            Assert.False(menu.HasDropShadow);
            Assert.Equal(byte.MaxValue, Assert.IsType<System.Windows.Media.SolidColorBrush>(menu.Background).Color.A);
            InspectSurface(Assert.IsType<Grid>(System.Windows.Media.VisualTreeHelper.GetChild(menu, 0)));
            parent.IsSubmenuOpen = true;
            var popup = Assert.IsType<System.Windows.Controls.Primitives.Popup>(parent.Template.FindName("PART_Popup", parent));
            var child = Assert.IsType<Grid>(popup.Child);
            child.UpdateLayout();
            InspectSurface(child);
        }
        finally { menu.IsOpen = false; window.Close(); }
    });

    private static void InspectSurface(Grid surface)
    {
        var border = Assert.IsType<Border>(surface.Children[0]);
        var shadow = Assert.IsType<System.Windows.Media.Effects.DropShadowEffect>(border.Effect);
        Assert.True(border.Margin.Left >= shadow.BlurRadius / 2);
        Assert.True(border.Margin.Bottom >= shadow.BlurRadius / 2 + shadow.ShadowDepth);
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(surface.ActualWidth),
            (int)Math.Ceiling(surface.ActualHeight), 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(surface);
        var corner = new byte[4];
        bitmap.CopyPixels(new Int32Rect(0, 0, 1, 1), corner, 4, 0);
        Assert.Equal(0, corner[3]);

        // The shadow margin is visual only. A hit-testable transparent surface there would
        // swallow clicks aimed at a short owner button (the compact More button) that sits under
        // the margin, so the menu could not be closed by pressing that button again.
        Assert.Null(surface.InputHitTest(new Point(2, 2)));
    }

    private static void Inspect(bool isChecked, string? tag, Action<CheckBox, FrameworkElement> assert)
    {
        var resources = LoadMenuStyles();
        var item = new MenuItem
        {
            Header = "Floating Widget",
            IsCheckable = true,
            IsChecked = isChecked,
            InputGestureText = "Alt+Shift+F1",
            Style = (Style)resources["ModernMenuItem"]
        };
        if (tag != null) item.Tag = tag;

        var window = new Window
        {
            Left = -10000,
            Top = -10000,
            Width = 420,
            Height = 220,
            ShowInTaskbar = false,
            Content = item,
            Resources = resources
        };

        try
        {
            window.Show();
            item.ApplyTemplate();
            window.UpdateLayout();

            var template = item.Template ?? throw new InvalidOperationException("the item has no template");
            var toggle = template.FindName("InlineToggle", item) as CheckBox
                         ?? throw new InvalidOperationException("InlineToggle is missing from the menu template");
            var check = template.FindName("CheckGlyph", item) as FrameworkElement
                        ?? throw new InvalidOperationException("CheckGlyph is missing from the menu template");

            assert(toggle, check);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Reads the two styles the row depends on straight out of the shipped App.xaml and wraps
    /// them in a throwaway dictionary. Loading the file, instead of rebuilding the template in
    /// the test, keeps the test honest: it fails when the real XAML stops mapping SwitchRow.
    /// </summary>
    private static ResourceDictionary LoadMenuStyles()
    {
        var appXamlPath = FindRepositoryFile(Path.Combine("src", "CyberManager.UI", "App.xaml"));
        var document = XDocument.Load(appXamlPath);

        var styles = document
            .Descendants(Presentation + "Style")
            .Where(style => (string?)style.Attribute(Xaml + "Key") is "SuiteToggleSwitch" or "ModernMenuItem" or "ModernContextMenu")
            .ToList();
        Assert.Equal(3, styles.Count);

        foreach (var element in styles.SelectMany(style => style.DescendantsAndSelf()))
        {
            if (element.Name.Namespace == ControlsNamespace)
            {
                element.Name = ControlsWithAssembly + element.Name.LocalName;
            }
        }

        var dictionary = new XDocument(
            new XElement(
                Presentation + "ResourceDictionary",
                new XAttribute(XNamespace.Xmlns + "x", Xaml),
                new XAttribute(XNamespace.Xmlns + "controls", ControlsWithAssembly),
                styles.Select(style => new XElement(style))));

        return (ResourceDictionary)XamlReader.Parse(dictionary.ToString());
    }

    private static string FindRepositoryFile(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            var candidate = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(candidate)) return candidate;
            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Could not locate {relativePath} from the test output folder.");
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action();
                completion.SetResult();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
