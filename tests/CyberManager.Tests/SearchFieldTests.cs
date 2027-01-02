using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml.Linq;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The suite search highlight: App.xaml owns the SearchField template (layered accent
/// veils, top highlight and the 2px underline that opens from the centre) and every
/// search surface hosts its TextBox inside it. These tests load the real styles out of
/// App.xaml, so the checks follow the shipped markup instead of a copy.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class SearchFieldTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    // In App.xaml the prefix maps without an assembly because the styles live in that same
    // assembly. The extracted dictionary is parsed from the test process, so the prefix has to
    // name the assembly; elements are re-namespaced to match when the styles are copied.
    private static readonly XNamespace ControlsNamespace = "clr-namespace:CyberManager.UI.Controls";
    private static readonly XNamespace ControlsWithAssembly = "clr-namespace:CyberManager.UI.Controls;assembly=CyberManager";

    private static readonly string[] TemplateParts =
    {
        "Container", "HoverBorder", "HoverSurface", "FocusBorder", "FocusSurface", "TopHighlight", "UnderlineTrack"
    };

    [Fact]
    public Task TemplateAppliesWithItsPartsAndStartsHidden() => OnSta(() =>
    {
        var resources = LoadSearchStyles(AppTheme.CyberManager);
        var host = new Grid { Resources = resources };
        var field = new SearchField { Content = new TextBox(), Width = 300, Height = 38 };
        host.Children.Add(field);
        host.Measure(new Size(320, 60));
        host.Arrange(new Rect(0, 0, 320, 60));
        host.UpdateLayout();

        Assert.NotNull(field.Template);
        foreach (var part in TemplateParts)
            Assert.NotNull(field.Template.FindName(part, field));

        var underline = Assert.IsAssignableFrom<FrameworkElement>(field.Template.FindName("UnderlineTrack", field));
        Assert.Equal(0d, underline.Opacity);
        var scale = Assert.IsType<ScaleTransform>(underline.RenderTransform);
        Assert.Equal(0d, scale.ScaleX);
        Assert.False(scale.IsFrozen, "the underline transform must stay animatable");

        Assert.Equal(0d, ((Border)field.Template.FindName("FocusBorder", field)).Opacity);
        Assert.Equal(0d, ((Border)field.Template.FindName("HoverBorder", field)).Opacity);
    });

    [Fact]
    public Task FocusRevealsTheAccentBorderUnderlineAndIcon() => OnSta(() =>
    {
        var resources = LoadSearchStyles(AppTheme.CyberManager);
        var icon = new System.Windows.Shapes.Path { Width = 14, Height = 14, Stretch = Stretch.Uniform };
        icon.Style = (Style)resources["SearchFieldIconStyle"];
        var glyph = new TextBlock { Text = "⌕" };
        glyph.Style = (Style)resources["SearchFieldGlyphStyle"];
        var box = new TextBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        var content = new Grid();
        content.Children.Add(box);
        content.Children.Add(icon);
        content.Children.Add(glyph);
        var field = new SearchField { Content = content, Width = 300, Height = 38 };
        var root = new Grid { Resources = resources };
        root.Children.Add(field);

        var window = new Window
        {
            Content = root, Width = 400, Height = 120, Left = -10000, Top = -10000,
            Opacity = 0, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual
        };
        try
        {
            window.Show();
            window.UpdateLayout();

            Color ColorOf(Brush brush) => ((SolidColorBrush)brush).Color;
            var subText = ColorOf((Brush)resources["SubTextBrush"]);
            var accent = ColorOf((Brush)resources["AccentBrush"]);
            Assert.Equal(subText, ColorOf(icon.Stroke));
            Assert.Equal(subText, ColorOf(glyph.Foreground));

            WpfTestFocus.Activate(window);
            box.Focus();
            WpfTestFocus.WaitUntil(() => field.IsKeyboardFocusWithin, "search field focus");

            var focusBorder = (Border)field.Template.FindName("FocusBorder", field);
            var focusSurface = (Border)field.Template.FindName("FocusSurface", field);
            var topHighlight = (Border)field.Template.FindName("TopHighlight", field);
            var underline = (FrameworkElement)field.Template.FindName("UnderlineTrack", field);
            WpfTestFocus.WaitUntil(
                () => focusBorder.Opacity >= 0.41 && focusSurface.Opacity >= 0.05 &&
                      topHighlight.Opacity >= 0.13 && underline.Opacity >= 0.99 &&
                      ((ScaleTransform)underline.RenderTransform).ScaleX >= 0.99,
                "search field focus layers");

            Assert.Equal(accent, ColorOf(focusBorder.BorderBrush));
            Assert.Equal(accent, ColorOf(focusSurface.Background));
            Assert.Equal(accent, ColorOf(topHighlight.Background));
            Assert.Equal(accent, ColorOf(icon.Stroke));
            Assert.Equal(accent, ColorOf(glyph.Foreground));
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public void TemplateUsesThemeTokensInEveryTheme(AppTheme theme) => OnSta(() =>
    {
        var resources = LoadSearchStyles(theme);
        var host = new Grid { Resources = resources };
        var field = new SearchField { Content = new TextBox(), Width = 300, Height = 38 };
        host.Children.Add(field);
        host.Measure(new Size(320, 60));
        host.Arrange(new Rect(0, 0, 320, 60));
        host.UpdateLayout();

        Color ColorOf(string key) => ((SolidColorBrush)resources[key]).Color;
        var container = (Border)field.Template.FindName("Container", field);
        var focusBorder = (Border)field.Template.FindName("FocusBorder", field);
        var underlineTrack = (Grid)field.Template.FindName("UnderlineTrack", field);

        Assert.Equal(ColorOf("SearchBgBrush"), ((SolidColorBrush)container.Background).Color);
        Assert.Equal(ColorOf("BorderBrush"), ((SolidColorBrush)container.BorderBrush).Color);
        Assert.Equal(ColorOf("AccentBrush"), ((SolidColorBrush)focusBorder.BorderBrush).Color);
        Assert.All(underlineTrack.Children.OfType<Border>(), layer =>
            Assert.Equal(ColorOf("AccentBrush"), ((SolidColorBrush)layer.Background).Color));
        Assert.Equal(2, underlineTrack.Children.OfType<Border>().Count());
    });

    [Theory]
    [InlineData("src/CyberManager.UI/MainWindow.xaml", "controls:SearchField x:Name=\"FullSearchBar\"")]
    [InlineData("src/CyberManager.UI/Controls/CompactProcessView.xaml", "controls:SearchField x:Name=\"CompactSearchBar\"")]
    [InlineData("src/CyberManager.UI/Views/ServicesView.xaml", "<controls:SearchField")]
    [InlineData("src/CyberManager.UI/Views/StartupView.xaml", "<controls:SearchField")]
    [InlineData("src/CyberManager.UI/Views/SettingsView.xaml", "controls:SearchField x:Name=\"SettingsSearchField\"")]
    [InlineData("src/CyberManager.UI/Dialogs/KeyboardShortcutsWindow.xaml", "<controls:SearchField")]
    public void EachSearchSurfaceUsesTheSharedSearchField(string relativePath, string marker)
    {
        var text = File.ReadAllText(FindRepositoryFile(relativePath.Replace('/', Path.DirectorySeparatorChar)));
        Assert.Contains(marker, text, StringComparison.Ordinal);
        // The inner TextBox must not add a second focus ring on top of the underline:
        // either FocusVisualStyle="{x:Null}" on the element or in its local box style.
        Assert.Contains("FocusVisualStyle", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("src/CyberManager.UI/MainWindow.xaml")]
    [InlineData("src/CyberManager.UI/Controls/CompactProcessView.xaml")]
    [InlineData("src/CyberManager.UI/Views/ServicesView.xaml")]
    [InlineData("src/CyberManager.UI/Views/StartupView.xaml")]
    [InlineData("src/CyberManager.UI/Views/SettingsView.xaml")]
    [InlineData("src/CyberManager.UI/Dialogs/KeyboardShortcutsWindow.xaml")]
    public void EachSearchSurfaceShowsAMagnifier(string relativePath)
    {
        // Every search box carries a magnifier that stays muted at rest and takes the
        // accent while the field has focus. SearchFieldIconStyle covers the Path glyph
        // and SearchFieldGlyphStyle the font glyph, both keyed on the SearchField ancestor.
        var text = File.ReadAllText(FindRepositoryFile(relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var start = text.IndexOf("<controls:SearchField", StringComparison.Ordinal);
        Assert.True(start >= 0, $"SearchField not found in {relativePath}");
        var end = text.IndexOf("</controls:SearchField>", start, StringComparison.Ordinal);
        Assert.True(end > start, $"SearchField block is not closed in {relativePath}");
        var block = text[start..end];
        Assert.True(
            block.Contains("SearchFieldIconStyle", StringComparison.Ordinal) ||
            block.Contains("SearchFieldGlyphStyle", StringComparison.Ordinal),
            $"{relativePath} search field has no magnifier icon");
    }

    [Fact]
    public void ServicesStartupAndShortcutsHostTheirBoxInsideASearchField() => OnSta(() =>
    {
        using var language = Strings.UseLanguage(Languages.English);
        var views = new (string Label, FrameworkElement View)[]
        {
            ("services", new CyberManager.UI.Views.ServicesView()),
            ("startup", new CyberManager.UI.Views.StartupView()),
            ("shortcuts", new CyberManager.UI.Dialogs.KeyboardShortcutsWindow())
        };
        foreach (var (label, view) in views)
        {
            var box = Assert.IsAssignableFrom<DependencyObject>(view.FindName("SearchBox"));
            Assert.True(FindAncestor<SearchField>(box) is not null, $"{label} SearchBox is not inside a SearchField");
        }
    });

    /// <summary>
    /// Reads the shared search styles straight out of the shipped App.xaml and merges the
    /// theme palette into the same dictionary, so the tests observe the real template.
    /// </summary>
    private static ResourceDictionary LoadSearchStyles(AppTheme theme)
    {
        var document = XDocument.Load(FindRepositoryFile(Path.Combine("src", "CyberManager.UI", "App.xaml")));
        var styles = document
            .Descendants(Presentation + "Style")
            .Where(style =>
            {
                var key = (string?)style.Attribute(Xaml + "Key");
                var target = (string?)style.Attribute("TargetType");
                return key is "SearchFieldIconStyle" or "SearchFieldGlyphStyle"
                    || (key is null && (target == "{x:Type controls:SearchField}" || target == "TextBlock"));
            })
            .ToList();
        Assert.Equal(4, styles.Count);

        foreach (var element in styles.SelectMany(style => style.DescendantsAndSelf()))
        {
            if (element.Name.Namespace == ControlsNamespace)
                element.Name = ControlsWithAssembly + element.Name.LocalName;
        }

        var dictionary = new XDocument(
            new XElement(
                Presentation + "ResourceDictionary",
                new XAttribute(XNamespace.Xmlns + "x", Xaml),
                new XAttribute(XNamespace.Xmlns + "controls", ControlsWithAssembly),
                styles.Select(style => new XElement(style))));

        var resources = (ResourceDictionary)XamlReader.Parse(dictionary.ToString());
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
        return resources;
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

    private static T? FindAncestor<T>(object? node) where T : DependencyObject
    {
        var current = node as DependencyObject;
        while (current != null)
        {
            if (current is T match) return match;
            current = LogicalTreeHelper.GetParent(current) ?? VisualTreeHelper.GetParent(current);
        }
        return null;
    }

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
