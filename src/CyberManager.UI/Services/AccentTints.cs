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

    /// <summary>The accent as ink on a face's surfaces.</summary>
    public static string TextFor(AppTheme theme, string? id)
    {
        var tint = Resolve(id);
        return theme switch
        {
            AppTheme.Gray => tint.Gray,
            AppTheme.Light => tint.Light,
            _ => tint.Dark,
        };
    }

    /// <summary>The accent as a fill, and the label ink painted on it.</summary>
    public static (string Fill, string Ink) ForFill(AppTheme theme, string? id)
    {
        var tint = Resolve(id);
        return theme switch
        {
            AppTheme.Gray => (tint.GrayFill, tint.GrayInk),
            AppTheme.Light => (tint.LightFill, tint.LightInk),
            _ => (tint.DarkFill, tint.DarkInk),
        };
    }
}
