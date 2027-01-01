using System.Windows.Media;
using System.Windows.Controls;
using System.Windows;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Measures every accent tint on the three faces it can be painted on.
///
/// The accent is used in two roles at once: it is text in 63 places and the
/// fill of pills and switches, with the accent ink on top of it. It therefore
/// has to clear 4.5:1 both as ink and under its own label, on every surface of
/// every face. The signature cyan failed that when the tints shipped, which is
/// why these tests exist.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class AccentTintTests
{
    private static readonly string[] DarkSurfaces =
    {
        "#090D14", "#131A26", "#1A2535", "#20344A", "#1B2737", "#0D1521", "#111A27",
    };

    private static readonly string[] GraySurfaces =
    {
        "#121214", "#1A1A1E", "#222228", "#282834", "#222229", "#16161A",
    };

    private static readonly string[] LightSurfaces =
    {
        "#E0E9EB", "#EEF5F7", "#D7E2E5", "#C0E3EC",
    };

    private static (byte R, byte G, byte B) Parse(string hex) => (
        Convert.ToByte(hex.Substring(1, 2), 16),
        Convert.ToByte(hex.Substring(3, 2), 16),
        Convert.ToByte(hex.Substring(5, 2), 16));

    private static double Luminance((byte R, byte G, byte B) color)
    {
        static double Channel(byte value)
        {
            var channel = value / 255.0;
            return channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    private static double Contrast((byte R, byte G, byte B) a, (byte R, byte G, byte B) b)
    {
        var high = Math.Max(Luminance(a), Luminance(b));
        var low = Math.Min(Luminance(a), Luminance(b));
        return (high + 0.05) / (low + 0.05);
    }

    public static TheoryData<string> TintIds()
    {
        var data = new TheoryData<string>();
        foreach (var tint in AccentTints.All) data.Add(tint.Id);
        return data;
    }

    [Fact]
    public void EveryTintIdIsUniqueAndTheDefaultIsFirst()
    {
        Assert.Equal(AccentTints.DefaultId, AccentTints.All[0].Id);
        Assert.Contains(AccentTints.All, t => t.Id == "silver");
        Assert.Equal(AccentTints.All.Length, AccentTints.All.Select(t => t.Id).Distinct().Count());
    }

    [Fact]
    public void AboutBrandWordmarkAdaptsAcrossTints()
    {
        foreach (var theme in new[] { AppTheme.CyberManager, AppTheme.Gray, AppTheme.Light })
        {
            var resources = new ResourceDictionary();
            ThemeManager.FillResources(resources, theme, "rose");
            var suffixBrush = Assert.IsType<SolidColorBrush>(resources[BrandPalettes.WordmarkSuffixBrushKey]);
            var palette = BrandPalettes.Resolve(theme, "rose");
            var bright = (Color)ColorConverter.ConvertFromString(palette.Bright)!;
            var text = (Color)ColorConverter.ConvertFromString(ThemeManager.Get(theme).Text)!;
            Assert.Equal(BrandPalettes.MixWordmarkSuffix(bright, text), suffixBrush.Color);

            var brandBrush = Assert.IsType<SolidColorBrush>(resources["BrandAccentBrush"]);
            var expectedHex = AccentTints.TextFor(theme, AccentTints.DefaultId);
            Assert.Equal(ColorConverter.ConvertFromString(expectedHex), brandBrush.Color);
        }

        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var aboutXaml = File.ReadAllText(Path.Combine(root, "src", "CyberManager.UI", "Views", "AboutView.xaml"));
        Assert.Contains("Foreground=\"{DynamicResource BrandWordmarkSuffixBrush}\"", aboutXaml);
        Assert.DoesNotContain("<Run Text=\"Manager\" Foreground=\"{DynamicResource AccentBrush}\"/>", aboutXaml);
    }

    [Fact]
    public void AnUnknownIdFallsBackToTheSignatureCyan()
    {
        foreach (var value in new[] { null, "", "   ", "magenta", "teal", "CYAN" })
        {
            Assert.Equal(AccentTints.DefaultId, AccentTints.Resolve(value).Id);
        }
        Assert.Contains(AccentTints.All, t => t.Id == "coral");
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("gray")]
    [InlineData("light")]
    public void EveryTintReadsAsInkAndUnderItsOwnLabel(string face)
    {
        var theme = face switch
        {
            "gray" => AppTheme.Gray,
            "light" => AppTheme.Light,
            _ => AppTheme.CyberManager,
        };
        var surfaces = (face switch
        {
            "gray" => GraySurfaces,
            "light" => LightSurfaces,
            _ => DarkSurfaces,
        }).Select(Parse).ToArray();

        foreach (var tint in AccentTints.All)
        {
            var textHex = AccentTints.TextFor(theme, tint.Id);
            var (accentHex, inkHex) = AccentTints.ForFill(theme, tint.Id);
            var text = Parse(textHex);
            var accent = Parse(accentHex);
            var ink = Parse(inkHex);

            foreach (var surface in surfaces)
            {
                var ratio = Contrast(text, surface);
                Assert.True(ratio >= 4.5, $"{tint.Id} on {face} is {ratio:F2}:1 as ink");
            }

            var label = Contrast(ink, accent);
            Assert.True(label >= 4.5, $"{tint.Id} on {face} carries its label at {label:F2}:1");
        }
    }

    [Fact]
    public void IntensityDefaultsToOneHundredAndOnlyMutes()
    {
        Assert.Equal(100, AccentTints.DefaultIntensity);
        Assert.Equal(100, AccentTints.NormalizeIntensity(100));
        Assert.Equal(60, AccentTints.NormalizeIntensity(62));
        Assert.Equal(100, AccentTints.NormalizeIntensity(140));
        Assert.Equal(0, AccentTints.NormalizeIntensity(-5));
        foreach (var theme in new[] { AppTheme.CyberManager, AppTheme.Gray, AppTheme.Light })
        {
            foreach (var tint in AccentTints.All)
            {
                Assert.Equal(AccentTints.TextFor(theme, tint.Id), AccentTints.TextFor(theme, tint.Id, 100));
                Assert.Equal(AccentTints.ForFill(theme, tint.Id), AccentTints.ForFill(theme, tint.Id, 100));
                Assert.NotEqual(AccentTints.TextFor(theme, tint.Id), AccentTints.TextFor(theme, tint.Id, 0));
            }
        }
    }

    [Theory]
    [InlineData("dark")]
    [InlineData("gray")]
    [InlineData("light")]
    public void EveryTintKeepsItsContrastAtEveryIntensity(string face)
    {
        var theme = face switch
        {
            "gray" => AppTheme.Gray,
            "light" => AppTheme.Light,
            _ => AppTheme.CyberManager,
        };
        var surfaces = (face switch
        {
            "gray" => GraySurfaces,
            "light" => LightSurfaces,
            _ => DarkSurfaces,
        }).Select(Parse).ToArray();

        foreach (var tint in AccentTints.All)
        {
            foreach (var intensity in new[] { 0, 50, 100 })
            {
                var text = Parse(AccentTints.TextFor(theme, tint.Id, intensity));
                foreach (var surface in surfaces)
                {
                    var ratio = Contrast(text, surface);
                    Assert.True(ratio >= 4.5, $"{tint.Id}/{intensity} on {face} is {ratio:F2}:1 as ink");
                }
                var (accentHex, inkHex) = AccentTints.ForFill(theme, tint.Id, intensity);
                var label = Contrast(Parse(inkHex), Parse(accentHex));
                Assert.True(label >= 4.5, $"{tint.Id}/{intensity} on {face} carries its label at {label:F2}:1");
                var deep = Parse(AccentTints.DeepFill(AccentTints.TextFor(theme, tint.Id, intensity)));
                var deepRatio = Contrast((255, 255, 255), deep);
                Assert.True(deepRatio >= 4.5, $"{tint.Id}/{intensity} deep on {face} carries white at {deepRatio:F2}:1");
            }
        }
    }

    [Fact]
    public void TheThreeFacesUseDifferentValues()
    {
        // The same brightness over navy, charcoal and off-white cannot work, so
        // a tint that shipped one value everywhere would fail above. This states
        // the reason, and catches a copy-paste that happens to pass. Dark and
        // Gray are both dark faces and may share a value (red does); the pale
        // face never can.
        foreach (var tint in AccentTints.All)
        {
            Assert.NotEqual(tint.Dark, tint.Light);
            Assert.NotEqual(tint.Gray, tint.Light);
            Assert.NotEqual(tint.DarkFill, tint.LightFill);
        }
    }

    /// <summary>
    /// Two swatches that differ only in name are a trap: the colour is the whole
    /// control, so every pair is measured in CIE Lab and must clear the floor
    /// SUITE-TINTS.md sets (20). Pink and rose were 14 apart when pink landed.
    /// </summary>
    [Fact]
    public void EveryPairOfTintsIsVisiblyApart()
    {
        static (double L, double A, double B) Lab(string hex)
        {
            static double Linear(byte value)
            {
                var channel = value / 255.0;
                return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
            }
            var (r8, g8, b8) = Parse(hex);
            var r = Linear(r8);
            var g = Linear(g8);
            var b = Linear(b8);
            var x = (0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.95047;
            var y = 0.2126 * r + 0.7152 * g + 0.0722 * b;
            var z = (0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.08883;
            static double F(double t) => t > 0.008856 ? Math.Cbrt(t) : 7.787 * t + 16 / 116.0;
            return (116 * F(y) - 16, 500 * (F(x) - F(y)), 200 * (F(y) - F(z)));
        }

        static double DeltaE(string a, string b)
        {
            var (l1, a1, b1) = Lab(a);
            var (l2, a2, b2) = Lab(b);
            return Math.Sqrt((l1 - l2) * (l1 - l2) + (a1 - a2) * (a1 - a2) + (b1 - b2) * (b1 - b2));
        }

        const double min = 20;
        for (var i = 0; i < AccentTints.All.Length; i++)
        {
            for (var j = i + 1; j < AccentTints.All.Length; j++)
            {
                var a = AccentTints.All[i];
                var b = AccentTints.All[j];
                var (aDark, _) = AccentTints.ForFill(AppTheme.CyberManager, a.Id);
                var (bDark, _) = AccentTints.ForFill(AppTheme.CyberManager, b.Id);
                var (aLight, _) = AccentTints.ForFill(AppTheme.Light, a.Id);
                var (bLight, _) = AccentTints.ForFill(AppTheme.Light, b.Id);
                var dark = DeltaE(aDark, bDark);
                var light = DeltaE(aLight, bLight);
                Assert.True(dark >= min, $"{a.Id}/{b.Id} on dark is only {dark:F1} apart");
                Assert.True(light >= min, $"{a.Id}/{b.Id} on light is only {light:F1} apart");
            }
        }
    }

    [Fact]
    public void TheAccentPillUsesItsOwnInk()
    {
        // The regression that motivated the table: the pill filled with the old
        // #24A6B5 and put white on it, which measured 2.92:1.
        foreach (var theme in new[] { AppTheme.CyberManager, AppTheme.Gray, AppTheme.Light })
        {
            var (accent, ink) = AccentTints.ForFill(theme, AccentTints.DefaultId);
            var ratio = Contrast(Parse(ink), Parse(accent));
            Assert.True(ratio >= 4.5, $"{theme} pill label is {ratio:F2}:1");
        }
    }

    /// <summary>
    /// The deep accent behind filled selected states (the main tab pill) must
    /// carry its white label on every tint and face: the face values are tuned
    /// bright to read as ink, so the deep shade is what keeps the fill calm
    /// without dropping the label below readable.
    /// </summary>
    [Fact]
    public void TheDeepAccentCarriesWhiteOnEveryTintAndFace()
    {
        foreach (var theme in new[] { AppTheme.CyberManager, AppTheme.Gray, AppTheme.Light })
        {
            foreach (var tint in AccentTints.All)
            {
                foreach (var intensity in new[] { 0, 50, 100 })
                {
                var resources = new ResourceDictionary();
                ThemeManager.FillResources(resources, theme, tint.Id, intensity);
                var deepBrush = Assert.IsType<SolidColorBrush>(resources["AccentDeepBrush"]);
                var ratio = Contrast((255, 255, 255), (deepBrush.Color.R, deepBrush.Color.G, deepBrush.Color.B));
                Assert.True(ratio >= 4.5, $"{tint.Id}/{intensity} deep on {theme} carries white at {ratio:F2}:1");
                Assert.Equal(
                    ColorConverter.ConvertFromString(AccentTints.TextFor(theme, tint.Id, intensity)),
                    Assert.IsType<SolidColorBrush>(resources["AccentBrush"]).Color);
                var baseFill = (Color)ColorConverter.ConvertFromString(AccentTints.ForFill(theme, tint.Id, intensity).Fill);
                Assert.Equal(baseFill, Assert.IsType<SolidColorBrush>(resources["AccentFillBrush"]).Color);

                var hoverFill = Assert.IsType<SolidColorBrush>(resources["AccentFillHoverBrush"]).Color;
                var baseLuminance = Luminance((baseFill.R, baseFill.G, baseFill.B));
                var hoverLuminance = Luminance((hoverFill.R, hoverFill.G, hoverFill.B));
                Assert.True(hoverLuminance >= baseLuminance - 1e-9,
                    $"{tint.Id}/{intensity} hover fill on {theme} is darker than the base fill");
                var ink = Assert.IsType<SolidColorBrush>(resources["AccentFgBrush"]).Color;
                var hoverRatio = Contrast((hoverFill.R, hoverFill.G, hoverFill.B), (ink.R, ink.G, ink.B));
                Assert.True(hoverRatio >= 4.5,
                    $"{tint.Id}/{intensity} hover fill on {theme} carries its label at {hoverRatio:F2}:1");

                // Switch controls follow the chosen tint but never mute with the slider.
                var switchColor = Assert.IsType<SolidColorBrush>(resources["SwitchActiveBrush"]).Color;
                Assert.Equal(
                    ColorConverter.ConvertFromString(AccentTints.ForFill(theme, tint.Id, 100).Fill),
                    switchColor);
                }
            }
        }
    }

    /// <summary>
    /// Picking a swatch has to clear the ring on the previous one. The control
    /// only listened to Checked at first, so every swatch a user clicked kept
    /// its ring and the row looked like all colours were selected at once.
    /// </summary>
    [Fact]
    public Task PickingASwatchClearsThePreviousRing() => OnSta(() =>
    {
        // No Application here on purpose: creating one breaks the onboarding
        // fixture, and the control falls back to white when no resources exist.
        var host = new StackPanel();
        var first = new CyberManager.UI.Controls.TintSwatchControl { Tag = "cyan", GroupName = "RingTest" };
        var second = new CyberManager.UI.Controls.TintSwatchControl { Tag = "rose", GroupName = "RingTest" };
        host.Children.Add(first);
        host.Children.Add(second);

        first.IsChecked = true;
        Assert.True(first.IsRingVisible, "the chosen swatch shows its ring");
        Assert.True(first.IsCheckVisible, "the chosen swatch shows a check mark");
        Assert.False(second.IsRingVisible, "an unchosen swatch shows no ring");
        Assert.False(second.IsCheckVisible, "an unchosen swatch hides its check mark");

        second.IsChecked = true;
        Assert.False(first.IsRingVisible, "the previous ring clears when another swatch is picked");
        Assert.True(second.IsRingVisible, "the newly chosen swatch shows its ring");
        Assert.False(first.IsCheckVisible, "the previous check clears when another swatch is picked");
        Assert.True(second.IsCheckVisible, "the newly chosen swatch shows its check mark");

        // And the group really is exclusive, so only one can end up checked.
        Assert.NotEqual(true, first.IsChecked);
        Assert.Equal(true, second.IsChecked);

        // The check sits centered over the fill circle and the fill follows live intensity.
        host.Measure(new Size(200, 60));
        host.Arrange(new Rect(0, 0, 200, 60));
        host.UpdateLayout();
        var fillCenter = second.FillGlyph.TranslatePoint(
            new Point(second.FillGlyph.ActualWidth / 2, second.FillGlyph.ActualHeight / 2), second);
        var checkCenter = second.CheckGlyph.TranslatePoint(
            new Point(second.CheckGlyph.ActualWidth / 2, second.CheckGlyph.ActualHeight / 2), second);
        Assert.InRange(Math.Abs(fillCenter.X - checkCenter.X), 0, 0.5);
        Assert.InRange(Math.Abs(fillCenter.Y - checkCenter.Y), 0, 0.5);

        second.Refresh(AppTheme.CyberManager, 100);
        var bright = second.FillColor;
        second.Refresh(AppTheme.CyberManager, 0);
        Assert.NotEqual(bright, second.FillColor);
        Assert.Equal(
            ColorConverter.ConvertFromString(AccentTints.ForFill(AppTheme.CyberManager, "rose", 0).Fill),
            second.FillColor);
    });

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
