using System.Text.RegularExpressions;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The compact action bar mirrors the full toolbar's action order so muscle memory
/// carries between modes, and the icon-only surfaces carry keyboard activation and
/// accessible names instead of relying on hover tooltips. These tests read the
/// shipped XAML/source the way <see cref="MenuSwitchThemeTests"/> does, because the
/// order and the names are markup contracts screenshots cannot protect in CI.
/// </summary>
public class ToolbarAccessibilityTests
{
    [Fact]
    public void CompactToolbar_MirrorsTheFullToolbarActionOrder()
    {
        var full = ReadUiFile("MainWindow.xaml");
        var fullOrder = new[]
        {
            "SelectionCountBadge", "NewTaskBtn", "RefreshBtn", "PauseDetectionBtn",
            "HeavyFilterToggle", "GroupToggleBtn", "SystemFilterToggleBtn", "KillBtn", "RestartBtn",
        };
        var fullPositions = fullOrder.Select(name => full.IndexOf($"x:Name=\"{name}\"", StringComparison.Ordinal)).ToArray();
        Assert.True(fullPositions.All(p => p >= 0), "a full-toolbar action is missing from MainWindow.xaml");
        Assert.True(fullPositions.SequenceEqual(fullPositions.OrderBy(p => p)),
            "the full toolbar action order changed; update the compact mirror with it");

        var compact = ReadUiFile(Path.Combine("Controls", "CompactProcessView.xaml"));
        var expectedColumns = new[]
        {
            ("SelectionBadge", 1), ("NewTaskButton", 2), ("RefreshButton", 3), ("PauseDetectionButton", 4),
            ("HeavyFilterToggle", 5), ("GroupToggleButton", 6), ("SystemFilterToggleButton", 7),
            ("CategoryFilterButton", 8), ("EndTaskButton", 9), ("RestartButton", 10),
        };
        foreach (var (name, column) in expectedColumns)
        {
            Assert.Equal(column, GridColumnOf(compact, name));
        }

        // The actions both toolbars share keep the same relative order in each.
        var sharedFull = new[]
        {
            "NewTaskBtn", "RefreshBtn", "PauseDetectionBtn", "HeavyFilterToggle",
            "GroupToggleBtn", "SystemFilterToggleBtn", "KillBtn", "RestartBtn",
        };
        var sharedCompact = new[]
        {
            "NewTaskButton", "RefreshButton", "PauseDetectionButton", "HeavyFilterToggle",
            "GroupToggleButton", "SystemFilterToggleButton", "EndTaskButton", "RestartButton",
        };
        var compactColumns = sharedCompact.Select(name => GridColumnOf(compact, name)).ToArray();
        Assert.True(compactColumns.SequenceEqual(compactColumns.OrderBy(c => c)),
            "the compact toolbar no longer mirrors the full toolbar order");
        var fullShared = sharedFull.Select(name => full.IndexOf($"x:Name=\"{name}\"", StringComparison.Ordinal)).ToArray();
        Assert.True(fullShared.SequenceEqual(fullShared.OrderBy(p => p)));
    }

    [Fact]
    public void FloatingWidgetToggle_LivesInTheTitlebarLeftOfSettingsInBothModes()
    {
        var full = ReadUiFile("MainWindow.xaml");
        var titlebar = full.IndexOf("x:Name=\"TitlebarActions\"", StringComparison.Ordinal);
        var fullWidget = full.IndexOf("x:Name=\"WidgetToggleBtn\"", StringComparison.Ordinal);
        var fullSettings = full.IndexOf("x:Name=\"SettingsBtn\"", StringComparison.Ordinal);
        Assert.True(titlebar >= 0 && fullWidget > titlebar && fullSettings > fullWidget,
            "the full-mode widget toggle must sit in the titlebar, left of Settings");

        var compact = ReadUiFile(Path.Combine("Controls", "CompactProcessView.xaml"));
        var compactActions = compact.IndexOf("x:Name=\"CompactTitleBarActions\"", StringComparison.Ordinal);
        var compactWidget = compact.IndexOf("x:Name=\"WidgetToggleButton\"", StringComparison.Ordinal);
        Assert.True(compactActions >= 0 && compactWidget > compactActions,
            "the compact widget toggle must sit in the titlebar actions");
        Assert.True(GridColumnOf(compact, "WidgetToggleButton") < GridColumnOf(compact, "SettingsButton"),
            "the compact widget toggle must sit left of Settings");
        Assert.DoesNotContain("WidgetToggleBtn", compact);
    }

    [Fact]
    public void EndTaskIcons_UseTheStopGlyphEverywhere()
    {
        const string stopGlyph = "M 7,4 H 17 A 3,3 0 0 1 20,7 V 17 A 3,3 0 0 1 17,20 H 7 A 3,3 0 0 1 4,17 V 7 A 3,3 0 0 1 7,4 Z";
        var full = ReadUiFile("MainWindow.xaml");
        var compact = ReadUiFile(Path.Combine("Controls", "CompactProcessView.xaml"));
        foreach (var xaml in new[] { full, compact })
        {
            Assert.DoesNotContain("M 4 4 L 20 20 M 20 4 L 4 20", xaml);
            Assert.Contains(stopGlyph, xaml);
        }

        // The toolbar kill buttons and both single and batch context-menu items share the
        // same rounded stop square, so the destructive glyph is identical across surfaces.
        Assert.True(CountOf(full, stopGlyph) >= 3, "MainWindow.xaml must reuse the stop glyph for the context-menu kill items");
        Assert.DoesNotContain("M 4,4 H 12 V 12 H 4 Z", full);
        Assert.DoesNotContain("M 3,3 H 8 V 8 H 3 Z M 12,3 H 17 V 8 H 12 Z", full);
    }

    private static int CountOf(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0;
             index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    [Fact]
    public void ToolbarActionIcons_UseNeutralInkExceptTheDestructiveStop()
    {
        var full = ReadUiFile("MainWindow.xaml");
        var first = full.IndexOf("x:Name=\"NewTaskBtn\"", StringComparison.Ordinal);
        var kill = full.IndexOf("x:Name=\"KillBtn\"", StringComparison.Ordinal);
        var restart = full.IndexOf("x:Name=\"RestartBtn\"", StringComparison.Ordinal);
        var restartEnd = full.IndexOf("</Button>", restart, StringComparison.Ordinal);
        Assert.True(first >= 0 && kill > first && restart > kill && restartEnd > restart,
            "the full toolbar action block changed shape; update this guard");

        // Every non-destructive action icon inherits the button's Foreground (neutral at
        // rest, accent on hover), matching the compact action bar.
        var neutral = full[first..kill] + full[restart..restartEnd];
        Assert.DoesNotContain("AccentBrush", neutral);
        Assert.DoesNotContain("DangerBrush", neutral);
        Assert.Contains("Binding Foreground", neutral);

        // The kill button keeps the danger fill on the stop glyph.
        var destructive = full[kill..restart];
        Assert.Contains("DangerBrush", destructive);
        Assert.DoesNotContain("AccentBrush", destructive);
    }

    [Fact]
    public void AboutFooterIconButtons_EveryOneHasAnAccessibleName()
    {
        var source = ReadUiFile(Path.Combine("Views", "AboutView.xaml.cs"));
        var buttons = new[]
        {
            "AboutFooterWebsiteBtn", "AboutFooterDocsBtn", "AboutFooterGithubBtn", "AboutFooterStarBtn",
            "AboutFooterIssuesBtn", "AboutFooterReleasesBtn", "AboutFooterDonateBtn", "AboutFooterDiagBtn",
        };
        foreach (var button in buttons)
        {
            Assert.Contains($"AutomationProperties.SetName({button}", source);
        }
    }

    [Fact]
    public void BrandingPanels_AreFocusableAndKeyboardActivatable()
    {
        var main = ReadUiFile("MainWindow.xaml");
        var compact = ReadUiFile(Path.Combine("Controls", "CompactProcessView.xaml"));
        var about = ReadUiFile(Path.Combine("Views", "AboutView.xaml"));

        AssertTagActivatable(main, "FullBrandingPanel");
        AssertTagActivatable(compact, "BrandingPanel");
        AssertTagActivatable(about, "AboutFooterCopyright");
    }

    private static void AssertTagActivatable(string xaml, string name)
    {
        var tag = Regex.Match(xaml, $"<(?:Border|TextBlock)\\b[^>]*x:Name=\"{name}\"[^>]*>");
        Assert.True(tag.Success, $"{name} tag not found");
        Assert.Contains("Focusable=\"True\"", tag.Value);
        Assert.Contains("IsTabStop=\"True\"", tag.Value);
        Assert.Contains("KeyDown=", tag.Value);
    }

    private static int GridColumnOf(string xaml, string name)
    {
        var tag = Regex.Match(xaml, $"<(?:Button|ToggleButton|Border)\\b[^>]*x:Name=\"{name}\"[^>]*>");
        Assert.True(tag.Success, $"{name} element not found");
        var column = Regex.Match(tag.Value, "Grid\\.Column=\"(\\d+)\"");
        Assert.True(column.Success, $"{name} has no Grid.Column");
        return int.Parse(column.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string ReadUiFile(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            var candidate = Path.Combine(directory.FullName, "src", "CyberManager.UI", relativePath);
            if (File.Exists(candidate)) return File.ReadAllText(candidate);
            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Could not locate {relativePath} from the test output folder.");
    }
}
