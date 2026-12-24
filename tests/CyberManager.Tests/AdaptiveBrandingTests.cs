using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;
using PathShape = System.Windows.Shapes.Path;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class AdaptiveBrandingTests
{
    private static readonly string[] RequiredKeys =
    [
        BrandPalettes.IconBaseBrushKey,
        BrandPalettes.IconMidBrushKey,
        BrandPalettes.IconBrightBrushKey,
        BrandPalettes.IconTabBrushKey,
        BrandPalettes.IconLineBrushKey,
        BrandPalettes.WordmarkPrefixBrushKey,
        BrandPalettes.WordmarkSuffixBrushKey,
    ];

    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static bool IsHex(string value) =>
        value.Length == 7 && value[0] == '#' && value[1..].All(Uri.IsHexDigit);

    private static bool IsMonochrome(string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex)!;
        return color.R == color.G && color.G == color.B;
    }

    [Fact]
    public void BrandPalettesCoversEveryThemeAndTintWithMonochromeGraySilver()
    {
        var themes = new[] { AppTheme.CyberManager, AppTheme.Gray, AppTheme.Light };
        foreach (var theme in themes)
        {
            foreach (var tint in AccentTints.All)
            {
                var palette = BrandPalettes.Resolve(theme, tint.Id);
                Assert.True(IsHex(palette.Base), $"{theme}/{tint.Id} base invalid: {palette.Base}");
                Assert.True(IsHex(palette.Mid), $"{theme}/{tint.Id} mid invalid: {palette.Mid}");
                Assert.True(IsHex(palette.Bright), $"{theme}/{tint.Id} bright invalid: {palette.Bright}");
                Assert.True(IsHex(palette.Tab), $"{theme}/{tint.Id} tab invalid: {palette.Tab}");
                Assert.True(IsHex(palette.Line), $"{theme}/{tint.Id} line invalid: {palette.Line}");
            }
        }

        var graySilver = BrandPalettes.Resolve(AppTheme.Gray, "silver");
        Assert.True(IsMonochrome(graySilver.Base));
        Assert.True(IsMonochrome(graySilver.Mid));
        Assert.True(IsMonochrome(graySilver.Bright));
        Assert.True(IsMonochrome(graySilver.Tab));
        Assert.True(IsMonochrome(graySilver.Line));

        // Unknown tint ids resolve to default cyan
        Assert.Equal(BrandPalettes.Resolve(AppTheme.CyberManager, "cyan"), BrandPalettes.Resolve(AppTheme.CyberManager, "unknown"));
    }

    [Fact]
    public void FillResourcesSeedsAllFrozenBrandingBrushes()
    {
        foreach (var theme in new[] { AppTheme.CyberManager, AppTheme.Gray, AppTheme.Light })
        {
            foreach (var tint in AccentTints.All)
            {
                var resources = new ResourceDictionary();
                ThemeManager.FillResources(resources, theme, tint.Id);

                foreach (var key in RequiredKeys)
                {
                    var brush = Assert.IsType<SolidColorBrush>(resources[key]);
                    Assert.True(brush.IsFrozen, $"{key} should be frozen for {theme}/{tint.Id}");
                }

                var palette = BrandPalettes.Resolve(theme, tint.Id);
                var bright = (Color)ColorConverter.ConvertFromString(palette.Bright)!;
                var text = (Color)ColorConverter.ConvertFromString(ThemeManager.Get(theme).Text)!;

                Assert.Equal(
                    BrandPalettes.PrefixColor(text),
                    Assert.IsType<SolidColorBrush>(resources[BrandPalettes.WordmarkPrefixBrushKey]).Color);
                Assert.Equal(
                    BrandPalettes.MixWordmarkSuffix(bright, text),
                    Assert.IsType<SolidColorBrush>(resources[BrandPalettes.WordmarkSuffixBrushKey]).Color);
            }
        }
    }

    [Fact]
    public Task BrandIconRendersSevenVectorPathsAcrossThemes() => OnSta(() =>
    {
        foreach (var theme in new[] { AppTheme.CyberManager, AppTheme.Gray, AppTheme.Light })
        {
            var icon = new BrandIcon { Width = 32, Height = 32 };
            ThemeManager.FillResources(icon.Resources, theme, "violet");

            // Ensure no local brush key shadows the host dictionary
            var iconXaml = File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", "Controls", "BrandIcon.xaml"));
            Assert.DoesNotContain("x:Key=\"BrandIcon", iconXaml);

            var viewbox = Assert.IsType<Viewbox>(icon.Content);
            var outerCanvas = Assert.IsType<Canvas>(viewbox.Child);
            var innerCanvas = Assert.Single(outerCanvas.Children.OfType<Canvas>());
            var paths = innerCanvas.Children.OfType<PathShape>().ToList();
            Assert.Equal(7, paths.Count);
            foreach (var path in paths)
            {
                Assert.NotNull(path.Data);
                Assert.False(path.Data.Bounds.IsEmpty);
            }
        }
    });

    private static readonly double[] BorderCheckDpis = [96d, 120d];

    [Fact]
    public Task BrandIconRendersAllFourBordersWithoutClippingAt76Dip() => OnSta(() =>
    {
        var palette = BrandPalettes.Resolve(AppTheme.CyberManager, "rose");
        var mid = (Color)ColorConverter.ConvertFromString(palette.Mid)!;

        foreach (var dpi in BorderCheckDpis)
        {
            var icon = new BrandIcon { Width = 76, Height = 76 };
            var host = new Border
            {
                Width = 76,
                Height = 76,
                UseLayoutRounding = true,
                SnapsToDevicePixels = true,
                Child = icon,
            };
            ThemeManager.FillResources(host.Resources, AppTheme.CyberManager, "rose");
            host.Background = Assert.IsType<SolidColorBrush>(host.Resources["BgBrush"]);

            host.Measure(new Size(76, 76));
            host.Arrange(new Rect(0, 0, 76, 76));
            host.UpdateLayout();

            var scale = dpi / 96d;
            var pxWidth = (int)Math.Ceiling(76 * scale);
            var pxHeight = (int)Math.Ceiling(76 * scale);
            var bitmap = new RenderTargetBitmap(pxWidth, pxHeight, dpi, dpi, PixelFormats.Pbgra32);
            bitmap.Render(host);

            var pixels = new byte[pxWidth * pxHeight * 4];
            bitmap.CopyPixels(pixels, pxWidth * 4, 0);

            bool HasMidNear(int xStart, int xEnd, int yStart, int yEnd)
            {
                for (var y = Math.Max(0, yStart); y < Math.Min(pxHeight, yEnd); y++)
                {
                    for (var x = Math.Max(0, xStart); x < Math.Min(pxWidth, xEnd); x++)
                    {
                        var i = (y * pxWidth + x) * 4;
                        var b = pixels[i];
                        var g = pixels[i + 1];
                        var r = pixels[i + 2];
                        var distance = Math.Abs(r - mid.R) + Math.Abs(g - mid.G) + Math.Abs(b - mid.B);
                        if (distance < 120) return true;
                    }
                }
                return false;
            }

            var midX = pxWidth / 2;
            var midY = pxHeight / 2;
            var band = Math.Max(4, (int)Math.Ceiling(6 * scale));

            Assert.True(HasMidNear(midX - 4, midX + 4, 0, band), $"Top border missing at {dpi} DPI");
            Assert.True(HasMidNear(midX - 4, midX + 4, pxHeight - band, pxHeight), $"Bottom border clipped at {dpi} DPI");
            Assert.True(HasMidNear(0, band, midY - 4, midY + 4), $"Left border missing at {dpi} DPI");
            Assert.True(HasMidNear(pxWidth - band, pxWidth, midY - 4, midY + 4), $"Right border missing at {dpi} DPI");
        }
    });

    [Fact]
    public void InternalSurfacesUseBrandIconWhileOsAndTutorialStayFixedCyan()
    {
        string[] adaptedXamlFiles =
        [
            Path.Combine("src", "CyberManager.UI", "MainWindow.xaml"),
            Path.Combine("src", "CyberManager.UI", "Controls", "CompactProcessView.xaml"),
            Path.Combine("src", "CyberManager.UI", "Controls", "ProcessLoaderOverlay.xaml"),
            Path.Combine("src", "CyberManager.UI", "Views", "AboutView.xaml"),
            Path.Combine("src", "CyberManager.UI", "Views", "SettingsView.xaml"),
            Path.Combine("src", "CyberManager.UI", "Dialogs", "OnboardingWindow.xaml"),
            Path.Combine("src", "CyberManager.UI", "Dialogs", "TrayPinTipWindow.xaml"),
            Path.Combine("src", "CyberManager.UI", "Dialogs", "FloatingMetricsWindow.xaml"),
            Path.Combine("src", "CyberManager.UI", "Dialogs", "SystemInfoWindow.xaml"),
            Path.Combine("src", "CyberManager.UI", "Dialogs", "UpdateNoticeWindow.xaml"),
        ];

        foreach (var rel in adaptedXamlFiles)
        {
            var content = File.ReadAllText(Path.Combine(RepoRoot, rel));
            Assert.Contains("<controls:BrandIcon", content);
            Assert.DoesNotContain("Assets/CyberManager.png", content);
        }

        var trayService = File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", "Services", "TrayIconService.cs"));
        Assert.Contains("new BrandIcon", trayService);
        Assert.Contains("BrandPalettes.WordmarkPrefixBrushKey", trayService);
        Assert.Contains("BrandPalettes.WordmarkSuffixBrushKey", trayService);

        // Fixed official cyan surfaces must remain untouched
        var pinAnim = File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", "Controls", "TrayPinAnimationControl.xaml"));
        Assert.Contains("Assets/CyberManager.png", pinAnim);

        var mainXaml = File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", "MainWindow.xaml"));
        Assert.Contains("Icon=\"pack://application:,,,/Assets/CyberManager.ico\"", mainXaml);

        var iconHelper = File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", "Services", "AppIconHelper.cs"));
        Assert.Contains("Assets/CyberManager.ico", iconHelper);

        var aboutCodeBehind = File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", "Views", "AboutView.xaml.cs"));
        Assert.Contains("Assets/Suite/{app.Slug}.png", aboutCodeBehind);
        Assert.Contains("Assets/{relativePath}", trayService);
        Assert.Contains("Suite/{app.Slug}.png", trayService);
    }

    [Fact]
    public Task ClickingWordmarkRunWalksUpToBrandingContainerWithoutThrowing() => OnSta(() =>
    {
        var prefix = new Run("Cyber");
        var suffix = new Run("Manager");
        var text = new TextBlock();
        text.Inlines.Add(prefix);
        text.Inlines.Add(suffix);
        var container = new Border { Child = text };

        foreach (var run in new[] { prefix, suffix })
        {
            DependencyObject? current = run;
            var visited = new List<DependencyObject>();
            while (current != null)
            {
                visited.Add(current);
                current = VisualTreeWalk.GetParent(current);
            }

            Assert.Contains(text, visited);
            Assert.Contains(container, visited);
        }
    });

    [Fact]
    public void NoUnguardedVisualTreeHelperGetParentInUi()
    {
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "VisualTreeWalk.cs",
            "SearchHistoryInput.cs",
            "ProcessListScrollBehavior.cs",
        };

        var uiRoot = Path.Combine(RepoRoot, "src", "CyberManager.UI");
        var violations = new List<string>();
        foreach (var file in Directory.EnumerateFiles(uiRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileName = Path.GetFileName(file);
            if (allowed.Contains(fileName)) continue;

            var content = File.ReadAllText(file);
            if (content.Contains("VisualTreeHelper.GetParent(", StringComparison.Ordinal))
            {
                violations.Add(Path.GetRelativePath(RepoRoot, file));
            }
        }

        Assert.Empty(violations);
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception exception) { completion.SetException(exception); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
