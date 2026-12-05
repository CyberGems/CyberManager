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
public class AccentTintTests
{
    private static readonly string[] DarkSurfaces =
    {
        "#090D14", "#131A26", "#1A2535", "#20344A", "#1B2737", "#111A27",
    };

    private static readonly string[] GraySurfaces =
    {
        "#121214", "#1A1A1E", "#222228", "#282834", "#222229", "#16161A",
    };

    private static readonly string[] LightSurfaces =
    {
        "#F8FAFC", "#FFFFFF", "#F1F5F9", "#D7ECEF",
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
        Assert.Equal(AccentTints.All.Length, AccentTints.All.Select(t => t.Id).Distinct().Count());
    }

    [Fact]
    public void AnUnknownIdFallsBackToTheSignatureCyan()
    {
        foreach (var value in new[] { null, "", "   ", "magenta", "CYAN" })
        {
            Assert.Equal(AccentTints.DefaultId, AccentTints.Resolve(value).Id);
        }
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
            var (accentHex, inkHex) = AccentTints.For(theme, tint.Id);
            var accent = Parse(accentHex);
            var ink = Parse(inkHex);

            foreach (var surface in surfaces)
            {
                var ratio = Contrast(accent, surface);
                Assert.True(ratio >= 4.5, $"{tint.Id} on {face} is {ratio:F2}:1 as ink");
            }

            var label = Contrast(ink, accent);
            Assert.True(label >= 4.5, $"{tint.Id} on {face} carries its label at {label:F2}:1");
        }
    }

    [Fact]
    public void TheThreeFacesUseDifferentValues()
    {
        // The same brightness over navy, charcoal and off-white cannot work, so
        // a tint that shipped one value everywhere would fail above. This states
        // the reason, and catches a copy-paste that happens to pass.
        foreach (var tint in AccentTints.All)
        {
            Assert.NotEqual(tint.Dark, tint.Gray);
            Assert.NotEqual(tint.Gray, tint.Light);
            Assert.NotEqual(tint.Dark, tint.Light);
        }
    }

    [Fact]
    public void TheAccentPillUsesItsOwnInk()
    {
        // The regression that motivated the table: the pill filled with the old
        // #24A6B5 and put white on it, which measured 2.92:1.
        foreach (var theme in new[] { AppTheme.CyberManager, AppTheme.Gray, AppTheme.Light })
        {
            var (accent, ink) = AccentTints.For(theme, AccentTints.DefaultId);
            var ratio = Contrast(Parse(ink), Parse(accent));
            Assert.True(ratio >= 4.5, $"{theme} pill label is {ratio:F2}:1");
        }
    }
}
