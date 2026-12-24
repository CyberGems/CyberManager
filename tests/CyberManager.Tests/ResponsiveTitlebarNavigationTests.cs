using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml.Linq;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ResponsiveTitlebarNavigationTests
{
    private static readonly double[] Widths = [900, 1100, 900, 1400];
    private static readonly double[] CycleWidths = [1400, 700, 1400, 600, 1200];
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public Task NarrowTitlebarsKeepAllFourTabsAccessibleAndRestoreTheWideLayout()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); grid.ColumnDefinitions.Add(new()); grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
                grid.RowDefinitions.Add(new() { Height = GridLength.Auto }); grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
                var branding = new Border { Width = 250, Height = 40 };
                var navigation = new Border { Width = 420, Height = 40 };
                var actions = new Border { Width = 280, Height = 40 };
                Grid.SetColumn(navigation, 1); Grid.SetColumn(actions, 2);
                grid.Children.Add(branding); grid.Children.Add(navigation); grid.Children.Add(actions);
                foreach (var width in Widths)
                {
                    grid.Measure(new Size(width, 200)); grid.Arrange(new Rect(0, 0, width, 200));
                    ResponsiveTitlebarNavigation.Arrange(grid, branding, navigation, actions);
                    grid.Measure(new Size(width, 200)); grid.Arrange(new Rect(0, 0, width, 200));
                    Assert.Equal(width < 966 ? 1 : 0, Grid.GetRow(navigation));
                    var bounds = navigation.TransformToAncestor(grid).TransformBounds(new Rect(navigation.RenderSize));
                    Assert.InRange(bounds.Left, 0, width); Assert.InRange(bounds.Right, 0, width);
                    Assert.Equal(420, bounds.Width);
                    Assert.Equal(HorizontalAlignment.Center, navigation.HorizontalAlignment);
                }
                completion.SetResult();
            }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); return completion.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }

    [Fact]
    public Task ArrangeFixesColumnAndAlignmentEvenWhenRowAlreadyMatches() => OnSta(() =>
    {
        var grid = NewHostGrid();
        var branding = new Border { Width = 250, Height = 40 };
        // Starts in the right row but with a drifted column and left alignment, which used
        // to survive Arrange's early return on row alone.
        var navigation = new Border { Width = 420, Height = 40, HorizontalAlignment = HorizontalAlignment.Left };
        var actions = new Border { Width = 280, Height = 40 };
        Grid.SetRow(navigation, 0);
        Grid.SetColumn(navigation, 0);
        Grid.SetColumn(actions, 2);
        grid.Children.Add(branding);
        grid.Children.Add(navigation);
        grid.Children.Add(actions);

        MeasureArrange(grid, branding, navigation, actions, 1400);

        Assert.Equal(0, Grid.GetRow(navigation));
        Assert.Equal(1, Grid.GetColumn(navigation));
        Assert.Equal(1, Grid.GetColumnSpan(navigation));
        Assert.Equal(HorizontalAlignment.Center, navigation.HorizontalAlignment);
        Assert.Equal(new Thickness(0), navigation.Margin);
    });

    [Fact]
    public Task WideNarrowWideCycleKeepsBrandingOnTheLeftAndRestoresCenteredTabs() => OnSta(() =>
    {
        var (grid, branding, navigation, actions) = LoadShippedTitleBar();

        foreach (var width in CycleWidths)
        {
            MeasureArrange(grid, branding, navigation, actions, width);
            var narrow = Grid.GetRow(navigation) == 1;
            var label = string.Create(CultureInfo.InvariantCulture, $"width={width}");

            Assert.Equal(0, Grid.GetRow(branding));
            Assert.Equal(0, Grid.GetColumn(branding));

            var brandBounds = BoundsIn(grid, branding);
            var navBounds = BoundsIn(grid, navigation);
            Assert.True(brandBounds.Left < 20, $"{label}: branding left edge moved away from the left side: {brandBounds.Left}");
            Assert.True(brandBounds.Left < navBounds.Left, $"{label}: branding must sit left of the navigation tabs");

            if (narrow)
            {
                Assert.Equal(0, Grid.GetColumn(navigation));
                Assert.Equal(3, Grid.GetColumnSpan(navigation));
                Assert.True(navBounds.Top > brandBounds.Bottom - 1, $"{label}: stacked tabs belong below branding");
            }
            else
            {
                Assert.Equal(1, Grid.GetColumn(navigation));
                Assert.Equal(1, Grid.GetColumnSpan(navigation));
                Assert.Equal(HorizontalAlignment.Center, navigation.HorizontalAlignment);
                Assert.True(Math.Abs(CenterY(navBounds) - CenterY(brandBounds)) < 12,
                    string.Create(CultureInfo.InvariantCulture, $"{label}: branding and wide tabs should share the top row band (brand Y={CenterY(brandBounds):F1}, nav Y={CenterY(navBounds):F1})"));

                // Column 1 is the star-sized middle column after the Auto column 0 that holds branding.
                var col0Width = grid.ColumnDefinitions[0].ActualWidth;
                var col1Width = grid.ColumnDefinitions[1].ActualWidth;
                var expectedCenter = col0Width + col1Width / 2;
                Assert.True(Math.Abs(CenterX(navBounds) - expectedCenter) < 2,
                    string.Create(CultureInfo.InvariantCulture, $"{label}: wide tabs are not centered in column 1 (center={CenterX(navBounds):F1}, expected={expectedCenter:F1})"));
            }
        }
    });

    [Fact]
    public Task ShippedTitlebarXamlStartsBrandingInFirstRowFirstColumn() => OnSta(() =>
    {
        var (grid, branding, navigation, actions) = LoadShippedTitleBar();
        // Before responsive Arrange ever runs, the shipped markup itself must place branding
        // on the left of row 0 and tabs centered in row 0 column 1 (PR #142 violated both).
        Assert.Equal(0, Grid.GetRow(branding));
        Assert.Equal(0, Grid.GetColumn(branding));
        Assert.NotEqual(HorizontalAlignment.Center, branding.HorizontalAlignment);
        Assert.Equal(0, Grid.GetRow(navigation));
        Assert.Equal(1, Grid.GetColumn(navigation));
        Assert.Equal(HorizontalAlignment.Center, navigation.HorizontalAlignment);

        MeasureArrange(grid, branding, navigation, actions, 1400);
        var brandBounds = BoundsIn(grid, branding);
        Assert.True(brandBounds.Left < 20, string.Create(CultureInfo.InvariantCulture, $"shipped wide layout left branding at {brandBounds.Left:F1}"));
    });

    private static Grid NewHostGrid()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new());
        grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        return grid;
    }

    private static (Grid grid, FrameworkElement branding, FrameworkElement navigation, FrameworkElement actions) LoadShippedTitleBar()
    {
        var xamlPath = Path.Combine(FindRepoRoot(), "src", "CyberManager.UI", "MainWindow.xaml");
        var document = XDocument.Load(xamlPath);
        var titleBar = document.Descendants(Presentation + "Grid")
            .SingleOrDefault(e => (string?)e.Attribute(XamlNamespace + "Name") == "FullTitleBar")
            ?? throw new InvalidOperationException("FullTitleBar is missing from MainWindow.xaml");

        var clone = new XElement(titleBar);

        // Drop event handlers so XamlReader.Parse has no code-behind methods to bind to.
        var eventNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Click", "Checked", "KeyDown", "PreviewMouseLeftButtonDown", "PreviewMouseLeftButtonUp",
            "PreviewMouseMove", "LostMouseCapture", "UpdateRequested", "Opened", "Closed"
        };
        foreach (var el in clone.DescendantsAndSelf())
        {
            foreach (var attr in el.Attributes().Where(a => !a.IsNamespaceDeclaration && eventNames.Contains(a.Name.LocalName)).ToList())
            {
                attr.Remove();
            }
        }

        // Window-scoped menu flyout and styles are not needed to measure titlebar cells.
        foreach (var contextMenu in clone.Descendants(Presentation + "Button.ContextMenu").ToList())
        {
            contextMenu.Remove();
        }
        foreach (var el in clone.DescendantsAndSelf())
        {
            foreach (var attr in el.Attributes().Where(a =>
                a.Name.LocalName is "Style" or "FocusVisualStyle"
                && a.Value.Contains("StaticResource", StringComparison.Ordinal)).ToList())
            {
                attr.Remove();
            }
        }

        // XDocument stores implicit clr-namespace URIs without ;assembly=. Point them at the
        // UI assembly explicitly so the test parser resolves custom controls.
        foreach (var el in clone.DescendantsAndSelf())
        {
            var ns = el.Name.NamespaceName;
            if (ns.StartsWith("clr-namespace:", StringComparison.Ordinal) && !ns.Contains(";assembly=", StringComparison.Ordinal))
            {
                el.Name = XName.Get(el.Name.LocalName, ns + ";assembly=CyberManager");
            }
        }

        var standalone = new XElement(
            Presentation + "Grid",
            new XAttribute(XNamespace.Xmlns + "x", XamlNamespace.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "i18n", "clr-namespace:CyberManager.UI.Localization;assembly=CyberManager"),
            clone.Attributes(),
            clone.Nodes());

        var grid = (Grid)XamlReader.Parse(standalone.ToString());
        grid.Resources["SuiteFocusVisual"] = new Style(typeof(Control));
        ThemeManager.FillResources(grid.Resources, AppTheme.CyberManager, AccentTints.DefaultId);

        var branding = (FrameworkElement)grid.FindName("FullBrandingPanel")!;
        var navigation = (FrameworkElement)grid.FindName("NavTabBarBorder")!;
        var actions = (FrameworkElement)grid.FindName("TitlebarActions")!;
        Grid.SetColumn(actions, 2);
        return (grid, branding, navigation, actions);
    }

    private static double CenterX(Rect r) => r.X + r.Width / 2;
    private static double CenterY(Rect r) => r.Y + r.Height / 2;

    private static Rect BoundsIn(Visual relativeTo, FrameworkElement element) =>
        element.TransformToAncestor(relativeTo).TransformBounds(new Rect(element.RenderSize));

    private static void MeasureArrange(Grid grid, FrameworkElement branding, FrameworkElement navigation, FrameworkElement actions, double width)
    {
        grid.Measure(new Size(width, 400));
        grid.Arrange(new Rect(0, 0, width, 400));
        grid.UpdateLayout();
        ResponsiveTitlebarNavigation.Arrange(grid, branding, navigation, actions);
        grid.Measure(new Size(width, 400));
        grid.Arrange(new Rect(0, 0, width, 400));
        grid.UpdateLayout();
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "src", "CyberManager.UI", "MainWindow.xaml")))
            {
                return directory.FullName;
            }
            directory = directory.Parent!;
        }
        throw new FileNotFoundException("Could not locate MainWindow.xaml from the test output folder.");
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
