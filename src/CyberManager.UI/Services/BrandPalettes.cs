using System.Windows;
using System.Windows.Media;
using CyberManager.Common.Settings;

namespace CyberManager.UI.Services;

/// <summary>
/// Three semantic icon colors decoupled from UI chrome text and button accents,
/// matching the global calibrated table in <c>_Branding/palette.json</c>.
/// </summary>
public readonly record struct BrandPalette(string Base, string Mid, string Bright);

/// <summary>
/// Provides calibrated adaptive branding palettes and derived wordmark brushes
/// across all three themes and ten accent tints.
/// </summary>
public static class BrandPalettes
{
    public const string IconBaseBrushKey = "BrandIconBaseBrush";
    public const string IconMidBrushKey = "BrandIconMidBrush";
    public const string IconBrightBrushKey = "BrandIconBrightBrush";
    public const string WordmarkPrefixBrushKey = "BrandWordmarkPrefixBrush";
    public const string WordmarkSuffixBrushKey = "BrandWordmarkSuffixBrush";

    private static readonly Dictionary<AppTheme, Dictionary<string, BrandPalette>> Table = new()
    {
        [AppTheme.CyberManager] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["cyan"]   = new("#11161f", "#249bb3", "#5fd4e8"),
            ["blue"]   = new("#11161f", "#4b83d6", "#7caef5"),
            ["violet"] = new("#11161f", "#8c6dc7", "#b89ced"),
            ["pink"]   = new("#11161f", "#c45b8f", "#e88cb8"),
            ["rose"]   = new("#11161f", "#c2526b", "#e88298"),
            ["red"]    = new("#11161f", "#c45454", "#eb8383"),
            ["coral"]  = new("#11161f", "#c76d50", "#eb977a"),
            ["amber"]  = new("#11161f", "#bf8b38", "#e5b865"),
            ["green"]  = new("#11161f", "#439c68", "#76cc98"),
            ["silver"] = new("#11161f", "#87919e", "#bcc5d1"),
        },
        [AppTheme.Gray] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["cyan"]   = new("#1c1c20", "#249bb3", "#5fd4e8"),
            ["blue"]   = new("#1c1c20", "#4b83d6", "#7caef5"),
            ["violet"] = new("#1c1c20", "#8c6dc7", "#b89ced"),
            ["pink"]   = new("#1c1c20", "#c45b8f", "#e88cb8"),
            ["rose"]   = new("#1c1c20", "#c2526b", "#e88298"),
            ["red"]    = new("#1c1c20", "#c45454", "#eb8383"),
            ["coral"]  = new("#1c1c20", "#c76d50", "#eb977a"),
            ["amber"]  = new("#1c1c20", "#bf8b38", "#e5b865"),
            ["green"]  = new("#1c1c20", "#439c68", "#76cc98"),
            ["silver"] = new("#1c1c1c", "#8e8e8e", "#c2c2c2"),
        },
        [AppTheme.Light] = new(StringComparer.OrdinalIgnoreCase)
        {
            ["cyan"]   = new("#1a2430", "#1f8499", "#1993ad"),
            ["blue"]   = new("#19202e", "#3b6fc2", "#3f78d1"),
            ["violet"] = new("#1e1a2b", "#7658b5", "#7e5ec2"),
            ["pink"]   = new("#241821", "#b0487c", "#bd4d85"),
            ["rose"]   = new("#24181e", "#b0405a", "#bd4560"),
            ["red"]    = new("#241818", "#b04545", "#bd4a4a"),
            ["coral"]  = new("#211c1e", "#b55b3e", "#c46243"),
            ["amber"]  = new("#241e16", "#a67326", "#b87e28"),
            ["green"]  = new("#18241e", "#338556", "#37945e"),
            ["silver"] = new("#1f242c", "#7a8391", "#626c7a"),
        },
    };

    /// <summary>
    /// Resolves the calibrated icon palette for the requested theme and tint id.
    /// Unknown tint ids fall back to the default cyan tint.
    /// </summary>
    public static BrandPalette Resolve(AppTheme theme, string? tintId)
    {
        var themeTable = Table.TryGetValue(theme, out var found) ? found : Table[AppTheme.CyberManager];
        var resolvedId = AccentTints.Resolve(tintId).Id;
        return themeTable.TryGetValue(resolvedId, out var palette) ? palette : themeTable[AccentTints.DefaultId];
    }

    /// <summary>
    /// Computes the suite-standard wordmark suffix color: 55% <paramref name="bright"/>
    /// blended with 45% <paramref name="text"/> in sRGB.
    /// </summary>
    public static Color MixWordmarkSuffix(Color bright, Color text) => Color.FromRgb(
        (byte)Math.Round(bright.R * 0.55 + text.R * 0.45),
        (byte)Math.Round(bright.G * 0.55 + text.G * 0.45),
        (byte)Math.Round(bright.B * 0.55 + text.B * 0.45));

    /// <summary>
    /// Computes the suite-standard wordmark prefix color: primary text at 80% opacity.
    /// Used as a brush because WPF <c>Run</c> does not expose an <c>Opacity</c> property.
    /// </summary>
    public static Color PrefixColor(Color text) => Color.FromArgb(0xCC, text.R, text.G, text.B);

    internal static void ApplyTo(ResourceDictionary res, AppTheme theme, string? tintId, string textHex)
    {
        var palette = Resolve(theme, tintId);
        var brightColor = ParseColor(palette.Bright);
        var textColor = ParseColor(textHex);

        res[IconBaseBrushKey] = Freeze(ParseColor(palette.Base));
        res[IconMidBrushKey] = Freeze(ParseColor(palette.Mid));
        res[IconBrightBrushKey] = Freeze(brightColor);
        res[WordmarkPrefixBrushKey] = Freeze(PrefixColor(textColor));
        res[WordmarkSuffixBrushKey] = Freeze(MixWordmarkSuffix(brightColor, textColor));
    }

    private static Color ParseColor(string hex) => (Color)ColorConverter.ConvertFromString(hex)!;

    private static SolidColorBrush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
