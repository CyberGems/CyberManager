using System.Windows.Media;
using CyberManager.Common.Settings;

namespace CyberManager.UI.Services;

/// <summary>
/// The accent tints the app can be painted in.
///
/// CyberManager used to keep one hardcoded accent per theme, and the signature
/// one was picked as a stroke, not as ink: at #24A6B5 it measured 4.36:1 as
/// text and only 2.92:1 under a white label, which is the label the accent
/// pill actually carries. Each tint now carries one value per face, plus the
/// ink that face paints on top of it.
///
/// <para>The values are not free. Every one was found by moving lightness until
/// it cleared 4.5:1 in both roles: as text on every surface of its face, and
/// as a fill behind that face's accent ink. <c>AccentTintTests</c> measures all
/// of them, so a tint can be added or nudged only if it spends that budget.</para>
///
/// <para>The two roles do not have to share a value. Red is the case that
/// forced them apart: a red bright enough to read as text on navy is too
/// close to rose, and a red deep enough to look red cannot carry the near-black
/// label the other tints use. So the text value and the fill value are stored
/// separately, and red fills deep with a white label while every other tint
/// keeps the same value in both roles.</para>
/// </summary>
public static class AccentTints
{
    public const string DefaultId = "cyan";

    /// <summary>
    /// One tint: the accent as text per face, the accent as a fill per face,
    /// and the label ink painted on each fill.
    /// </summary>
    public readonly record struct Tint(
        string Id,
        string Dark, string Gray, string Light,
        string DarkFill, string GrayFill, string LightFill,
        string DarkInk, string GrayInk, string LightInk);

    // The gray face is a dark variant, so it needs its own value: the same
    // brightness over a lighter charcoal reads worse.
    private const string DarkInk = "#090D14";
    private const string GrayInk = "#121214";
    private const string LightInk = "#FFFFFF";

    public static readonly Tint[] All =
    [
        // Cyan keeps the signature hue; it is the value the old accent became
        // once it had to be readable as ink.
        Entry("cyan",   "#31ABB9", "#09A1AE", "#066972"),
        Entry("blue",   "#539FF6", "#3D93F5", "#0A5BB9"),
        Entry("violet", "#BA83F8", "#B275F8", "#7C14F3"),
        // Pink sits on the magenta side so it stays apart from rose, which is
        // the warm red-pink right below it.
        Entry("pink",   "#F471C8", "#F25FC1", "#AA0E76"),
        Entry("rose",   "#F7708B", "#F65A79", "#BE0A2E"),
        // Red is the one tint whose text and fill differ. The text stays light
        // enough to read on navy; the fill is a deep red that is clearly not
        // rose or coral, so it carries a white label instead.
        Entry("red",    "#EE8F85", "#EE8F85", "#B01D2A",
                        "#8F2A1F", "#8F2A1F", "#6F2020",
                        "#FFFFFF", "#FFFFFF", "#FFFFFF"),
        Entry("coral",  "#FB7B54", "#F9754E", "#A43616"),
        Entry("amber",  "#D88D0B", "#C9830B", "#825506"),
        Entry("green",  "#0AB654", "#09A74D", "#066D33"),
        Entry("silver", "#AEB6C2", "#A6ACB6", "#4B5563"),
    ];

    private static Tint Entry(string id, string dark, string gray, string light) =>
        new(id, dark, gray, light, dark, gray, light, DarkInk, GrayInk, LightInk);

    private static Tint Entry(
        string id,
        string dark, string gray, string light,
        string darkFill, string grayFill, string lightFill,
        string darkInk, string grayInk, string lightInk) =>
        new(id, dark, gray, light, darkFill, grayFill, lightFill, darkInk, grayInk, lightInk);

    /// <summary>Resolves a stored id; unknown or empty falls back to the default.</summary>
    public static Tint Resolve(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            foreach (var tint in All)
            {
                if (string.Equals(tint.Id, id, StringComparison.OrdinalIgnoreCase))
                    return tint;
            }
        }
        return All[0];
    }

    /// <summary>Intensity 100 paints the certified tints unchanged; lower values mute saturation.</summary>
    public const int DefaultIntensity = 100;

    /// <summary>Softest saturation multiplier at intensity 0: the reviewed suite floor.</summary>
    public const double MinIntensityMultiplier = 0.35;

    public static int NormalizeIntensity(int intensity) =>
        Math.Clamp((int)Math.Round(intensity / 5.0) * 5, 0, 100);

    private static double IntensityMultiplier(int intensity) =>
        MinIntensityMultiplier + (NormalizeIntensity(intensity) / 100.0) * (1 - MinIntensityMultiplier);

    private static (byte R, byte G, byte B) ParseHex(string hex) => (
        Convert.ToByte(hex.Substring(1, 2), 16),
        Convert.ToByte(hex.Substring(3, 2), 16),
        Convert.ToByte(hex.Substring(5, 2), 16));

    private static string ToHex(byte r, byte g, byte b) => $"#{r:X2}{g:X2}{b:X2}";

    private static double Luminance(byte r, byte g, byte b)
    {
        static double Channel(byte value)
        {
            var channel = value / 255.0;
            return channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);
    }

    private static double Contrast((byte R, byte G, byte B) a, (byte R, byte G, byte B) b)
    {
        var high = Math.Max(Luminance(a.R, a.G, a.B), Luminance(b.R, b.G, b.B));
        var low = Math.Min(Luminance(a.R, a.G, a.B), Luminance(b.R, b.G, b.B));
        return (high + 0.05) / (low + 0.05);
    }

    private static (double H, double S, double L) ToHsl(byte r, byte g, byte b)
    {
        double red = r / 255.0, green = g / 255.0, blue = b / 255.0;
        var max = Math.Max(red, Math.Max(green, blue));
        var min = Math.Min(red, Math.Min(green, blue));
        var l = (max + min) / 2;
        if (Math.Abs(max - min) < 1e-9) return (0, 0, l * 100);
        var delta = max - min;
        var s = l > 0.5 ? delta / (2 - max - min) : delta / (max + min);
        double h;
        if (max == red) h = ((green - blue) / delta + (green < blue ? 6 : 0)) * 60;
        else if (max == green) h = ((blue - red) / delta + 2) * 60;
        else h = ((red - green) / delta + 4) * 60;
        return (h, s * 100, l * 100);
    }

    private static (byte R, byte G, byte B) FromHsl(double h, double s, double l)
    {
        static double Channel(double t, double p, double q)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6) return p + (q - p) * 6 * t;
            if (t < 0.5) return q;
            if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
            return p;
        }
        var hue = ((h % 360) + 360) % 360 / 360.0;
        var sat = Math.Clamp(s, 0, 100) / 100.0;
        var light = Math.Clamp(l, 0, 100) / 100.0;
        if (sat == 0)
        {
            var grey = (byte)Math.Round(light * 255);
            return (grey, grey, grey);
        }
        var q = light < 0.5 ? light * (1 + sat) : light + sat - light * sat;
        var p = 2 * light - q;
        return (
            (byte)Math.Round(Channel(hue + 1.0 / 3, p, q) * 255),
            (byte)Math.Round(Channel(hue, p, q) * 255),
            (byte)Math.Round(Channel(hue - 1.0 / 3, p, q) * 255));
    }

    /// <summary>
    /// Mutes a hex colour by scaling HSL saturation while keeping its relative
    /// luminance. Contrast depends on luminance alone, so every certified text
    /// and fill ratio survives any intensity unchanged.
    /// </summary>
    public static string MuteHex(string hex, int intensity)
    {
        if (NormalizeIntensity(intensity) == DefaultIntensity) return hex;
        if (hex.Length != 7 || hex[0] != '#') return hex;
        var rgb = ParseHex(hex);
        var hsl = ToHsl(rgb.R, rgb.G, rgb.B);
        if (hsl.S == 0) return hex;
        var multiplier = IntensityMultiplier(intensity);
        var newS = Math.Clamp(Math.Round(hsl.S * multiplier), 5, 100);
        var target = Luminance(rgb.R, rgb.G, rgb.B);
        double low = 0, high = 100;
        for (var step = 0; step < 24; step++)
        {
            var middle = (low + high) / 2;
            var candidate = FromHsl(hsl.H, newS, middle);
            if (Luminance(candidate.R, candidate.G, candidate.B) < target) low = middle;
            else high = middle;
        }
        var muted = FromHsl(hsl.H, newS, (low + high) / 2);
        return ToHex(muted.R, muted.G, muted.B);
    }

    /// <summary>The deep fill for selected pills, darkened until white ink clears 4.5:1.</summary>
    public static string DeepFill(string accentHex)
    {
        var rgb = ParseHex(accentHex);
        for (var factor = 0.62; factor > 0; factor -= 0.04)
        {
            (byte R, byte G, byte B) candidate = (
                (byte)Math.Round(rgb.R * factor),
                (byte)Math.Round(rgb.G * factor),
                (byte)Math.Round(rgb.B * factor));
            if (Contrast(candidate, (255, 255, 255)) >= 4.5) return ToHex(candidate.R, candidate.G, candidate.B);
        }
        return "#000000";
    }

    /// <summary>The accent as ink on a face's surfaces.</summary>
    public static string TextFor(AppTheme theme, string? id, int intensity = DefaultIntensity)
    {
        var tint = Resolve(id);
        var hex = theme switch
        {
            AppTheme.Gray => tint.Gray,
            AppTheme.Light => tint.Light,
            _ => tint.Dark,
        };
        return MuteHex(hex, intensity);
    }

    /// <summary>The accent as a fill, and the label ink painted on it.</summary>
    public static (string Fill, string Ink) ForFill(AppTheme theme, string? id, int intensity = DefaultIntensity)
    {
        var tint = Resolve(id);
        var (fill, ink) = theme switch
        {
            AppTheme.Gray => (tint.GrayFill, tint.GrayInk),
            AppTheme.Light => (tint.LightFill, tint.LightInk),
            _ => (tint.DarkFill, tint.DarkInk),
        };
        return (MuteHex(fill, intensity), ink);
    }

    /// <summary>
    /// Hover fill for primary buttons: never darker than the base fill and
    /// never below 4.5:1 under its label ink. Returns the base fill when no
    /// lighter step keeps that contrast.
    /// </summary>
    public static string HoverFill(AppTheme theme, string? id, int intensity = DefaultIntensity)
    {
        var (fill, ink) = ForFill(theme, id, intensity);
        var baseRgb = ParseHex(fill);
        var inkRgb = ParseHex(ink);
        var baseLuminance = Luminance(baseRgb.R, baseRgb.G, baseRgb.B);
        for (var mix = 0.04; mix <= 0.40; mix += 0.02)
        {
            (byte R, byte G, byte B) candidate = (
                (byte)Math.Round(baseRgb.R + (255 - baseRgb.R) * mix),
                (byte)Math.Round(baseRgb.G + (255 - baseRgb.G) * mix),
                (byte)Math.Round(baseRgb.B + (255 - baseRgb.B) * mix));
            if (Luminance(candidate.R, candidate.G, candidate.B) >= baseLuminance
                && Contrast(candidate, inkRgb) >= 4.5)
            {
                return ToHex(candidate.R, candidate.G, candidate.B);
            }
        }
        return fill;
    }
}
