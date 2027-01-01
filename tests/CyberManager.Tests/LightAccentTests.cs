using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The light theme took its accent from #2563EB, a royal blue, which read as a
/// different product beside the rest of the suite. It is cyan now, and these
/// tests keep it cyan and readable on every surface that face paints behind
/// text, including the blue-tinted selection row.
/// </summary>
public class LightAccentTests
{
    private static readonly (string Name, string Hex)[] LightSurfaces =
    {
        ("app background", "#E0E9EB"),
        ("card", "#EEF5F7"),
        ("raised card", "#D7E2E5"),
        ("selection", "#C0E3EC"),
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

    private static double Hue((byte R, byte G, byte B) color)
    {
        var r = color.R / 255.0;
        var g = color.G / 255.0;
        var b = color.B / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;
        if (delta == 0) return 0;
        double degrees;
        if (max == r) degrees = 60 * (((g - b) / delta) % 6);
        else if (max == g) degrees = 60 * ((b - r) / delta + 2);
        else degrees = 60 * ((r - g) / delta + 4);
        return degrees < 0 ? degrees + 360 : degrees;
    }

    [Fact]
    public void TheLightAccentIsCyanRatherThanBlue()
    {
        var accent = Parse(ThemeManager.Get(AppTheme.Light).Accent);
        Assert.True(
            Hue(accent) is > 180 and < 200,
            $"the light accent has hue {Hue(accent):F1}, which is not cyan");
    }

    [Fact]
    public void TheLightSurfacesFollowTheCyberPastePatternAndNeverPureWhite()
    {
        // The light face is the CyberPaste/CyberSnap cyan-tinted paper, adapted
        // token for token: #E0E9EB background under #EEF5F7 cards, #D7E2E5 raised
        // surfaces. Every surface keeps the cool cast (blue >= red) and none of
        // them is the #FFFFFF the old slate face painted its cards with.
        var palette = ThemeManager.Get(AppTheme.Light);
        Assert.Equal("#E0E9EB", palette.Bg);
        Assert.Equal("#EEF5F7", palette.Card);
        var surfaces = new[]
        {
            palette.Bg, palette.Card, palette.CardSecondary, palette.SelectionBg,
            palette.Border, palette.BorderLight, palette.GridAlt, palette.HeaderBg,
            palette.GridHeaderBg, palette.SearchBg, palette.InputBg,
        };
        foreach (var hex in surfaces)
        {
            var (r, _, b) = Parse(hex);
            Assert.True(b >= r, $"{hex} lost the cyan cast of the light face");
            Assert.NotEqual("#FFFFFF", hex);
        }
    }

    [Fact]
    public void TheLightAccentClearsTheContrastOnEveryLightSurface()
    {
        var accent = Parse(ThemeManager.Get(AppTheme.Light).Accent);
        foreach (var (name, hex) in LightSurfaces)
        {
            var ratio = Contrast(accent, Parse(hex));
            Assert.True(ratio >= 4.5, $"the light accent is {ratio:F2}:1 on the {name}");
        }
    }

    [Fact]
    public void TheAccentForegroundCarriesTheAccentFill()
    {
        var palette = ThemeManager.Get(AppTheme.Light);
        var ratio = Contrast(Parse(palette.AccentFg), Parse(palette.Accent));
        Assert.True(ratio >= 4.5, $"the label on an accent fill is {ratio:F2}:1");
    }

    [Fact]
    public void OnlyTheLightFaceMoved()
    {
        // The signature face was already a teal cyan and keeps it. The gray
        // face keeps its own indigo: this change is about the light face, and
        // a test that pinned gray to a neutral would be asserting a design
        // decision nobody made.
        var signature = Parse(ThemeManager.Get(AppTheme.CyberManager).Accent);
        Assert.True(Hue(signature) is > 170 and < 200, "the signature face left the cyan family");
        var gray = Parse(ThemeManager.Get(AppTheme.Gray).Accent);
        Assert.Equal("#6366F1", $"#{gray.R:X2}{gray.G:X2}{gray.B:X2}");
    }

    /// <summary>
    /// The CPU and RAM series colours are painted as text in the sparkline
    /// headers, the system-info values and the disk legend, yet they were
    /// picked as chart strokes: the red measured 3.38:1 on the signature face
    /// and 3.92:1 on the light one. They are lightened or darkened just enough
    /// to clear 4.5:1 as ink, on every surface each face paints behind text.
    /// </summary>
    private static readonly Dictionary<AppTheme, string[]> InkSurfaces = new()
    {
        [AppTheme.CyberManager] = new[]
        {
            "#090D14", "#131A26", "#1A2535", "#20344A", "#101824", "#1B2737", "#0D1521", "#111A27",
        },
        [AppTheme.Gray] = new[]
        {
            "#121214", "#1A1A1E", "#222228", "#161619", "#16161A", "#14141A",
        },
        [AppTheme.Light] = new[]
        {
            "#E0E9EB", "#EEF5F7", "#D7E2E5", "#C0E3EC", "#CCD4D6",
        },
    };

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public void TheSeriesInkReadsOnEverySurfaceOfItsFace(AppTheme theme)
    {
        var palette = ThemeManager.Get(theme);
        var surfaces = InkSurfaces[theme];
        foreach (var (name, hex) in new[] { ("cpu secondary", palette.CpuSecondary), ("ram secondary", palette.RamSecondary) })
        {
            var worst = surfaces.Min(surface => Contrast(Parse(hex), Parse(surface)));
            Assert.True(worst >= 4.5, $"the {name} ink on {theme} is {worst:F2}:1");
        }
    }

    [Fact]
    public void TheSeriesInkKeepsItsMeaning()
    {
        // Lightening for contrast must not turn the red pink or the purple grey.
        var light = ThemeManager.Get(AppTheme.Light);
        var danger = Parse(light.CpuSecondary);
        var purple = Parse(light.RamSecondary);
        Assert.True(danger.R > danger.G && danger.R > danger.B, "the danger series is not red");
        Assert.True(purple.B > purple.G && purple.B > purple.R, "the secondary series is not purple");
    }
}
