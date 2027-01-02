using WApp = System.Windows.Application;
using CyberManager.Common.Settings;

namespace CyberManager.UI.Services;

public static class ThemeManager
{
    public record Palette(
        string Bg, string Card, string CardSecondary, string SelectionBg, string Border, string BorderLight,
        string Text, string SubText, string Accent, string AccentGlow, string AccentFg,
        string GridAlt, string HeaderBg, string GridHeaderBg, string SearchBg, string InputBg, string SwitchActive, string SwitchTrack,
        string Ram, string RamFill, string Cpu,
        string CpuFill, string CpuSecondary, string CpuSecondaryFill, string RamSecondary, string TrayMenuBg,
        string MenuGlassBg, string MenuGlassBorder, string MenuSeparator, Semantic Sem);

    /// <summary>
    /// The three semantic inks plus the fills they paint: success, warning and
    /// danger. They sit apart from the surface palette because a screen should
    /// never pick its own green, amber or red, and each face has to answer for
    /// all three at once.
    /// </summary>
    public record Semantic(
        string Success, string SuccessSoft, string SuccessBorder, string SuccessGlow,
        string Warning, string WarningSoft, string WarningBorder,
        string Danger, string DangerSoft, string DangerBorder, string DangerGlow);

    /// <summary>
    /// The inks the history graphs paint around their series: plot panel, border,
    /// grid lines, meter title and value, hover line and tooltip glass. They sit
    /// apart from the surface palette because the graphs draw them in code, where
    /// a DynamicResource cannot reach, so each face has to answer for all of them.
    /// </summary>
    public record GraphChrome(
        string PlotBackground, string PlotBorder, string Grid,
        string MeterTitle, string MeterValue, string HoverLine, string TooltipBackground);

    /// <summary>
    /// The only copy of the palette: App.xaml declares none of these keys, Apply() writes
    /// them into the application resources before the first window is created.
    /// Every value is written with its argument name: a positional list this long invites
    /// a misalignment the compiler cannot see, and a swapped colour renders correctly in
    /// the wrong face instead of failing.
    /// </summary>
    private static readonly Dictionary<AppTheme, Palette> Palettes = new()
    {
        [AppTheme.CyberManager] = new Palette(
            Bg: "#090D14", Card: "#131A26", CardSecondary: "#1A2535",
            SelectionBg: "#20344A", Border: "#29394D", BorderLight: "#42566B",
            Text: "#F0F6FC", SubText: "#93A2B4",
            Accent: "#24A6B5", AccentGlow: "#3324A6B5", AccentFg: "#FFFFFF",
            GridAlt: "#101824", HeaderBg: "#1B2737", GridHeaderBg: "#0D1521", SearchBg: "#111A27", InputBg: "#111A27",
            SwitchActive: "#24A6B5", SwitchTrack: "#29394D",
            Ram: "#24A6B5", RamFill: "#2024A6B5",
            Cpu: "#10B981", CpuFill: "#2010B981", CpuSecondary: "#F37575", CpuSecondaryFill: "#40F37575",
            RamSecondary: "#BE80F9",
            TrayMenuBg: "#FA0F1623", MenuGlassBg: "#C40F1623", MenuGlassBorder: "#403DB5C5", MenuSeparator: "#1EFFFFFF",
            Sem: new Semantic(
                Success: "#10B981", SuccessSoft: "#1510B981", SuccessBorder: "#3010B981", SuccessGlow: "#3310B981",
                Warning: "#F59E0B", WarningSoft: "#20F59E0B", WarningBorder: "#40F59E0B",
                Danger: "#EF4444", DangerSoft: "#25EF4444", DangerBorder: "#50EF4444", DangerGlow: "#33EF4444")),
        [AppTheme.Gray] = new Palette(
            Bg: "#121214", Card: "#1A1A1E", CardSecondary: "#222228",
            SelectionBg: "#282834", Border: "#2E2E38", BorderLight: "#424250",
            Text: "#EDEDF0", SubText: "#9E9EA8",
            Accent: "#6366F1", AccentGlow: "#336366F1", AccentFg: "#FFFFFF",
            GridAlt: "#161619", HeaderBg: "#222229", GridHeaderBg: "#222229", SearchBg: "#16161A", InputBg: "#16161A",
            SwitchActive: "#6366F1", SwitchTrack: "#2E2E38",
            Ram: "#00E5FF", RamFill: "#2000E5FF",
            Cpu: "#10B981", CpuFill: "#2010B981", CpuSecondary: "#F05555", CpuSecondaryFill: "#40F05555",
            RamSecondary: "#B166F8",
            TrayMenuBg: "#FA14141A", MenuGlassBg: "#C414141A", MenuGlassBorder: "#30FFFFFF", MenuSeparator: "#1EFFFFFF",
            Sem: new Semantic(
                Success: "#10B981", SuccessSoft: "#1510B981", SuccessBorder: "#3010B981", SuccessGlow: "#3310B981",
                Warning: "#F59E0B", WarningSoft: "#20F59E0B", WarningBorder: "#40F59E0B",
                Danger: "#EF4444", DangerSoft: "#25EF4444", DangerBorder: "#50EF4444", DangerGlow: "#33EF4444")),
        // The CyberPaste/CyberSnap light pattern, adapted token for token: a
        // cyan-tinted paper the suite already ships there (#E0E9EB background,
        // #EEF5F7 card, #D7E2E5 raised, #1A1A1A ink, #516267 muted),
        // never pure white. Colder than the warm ivory face it replaces, by
        // explicit preference for that shared pattern. Selection is the one
        // deliberate deviation: a saturated cyan tint (#C0E3EC), because sharing
        // the raised/hover tone made the selected row indistinguishable at a
        // glance. The series and semantic inks sit one step darker than the old
        // slate face needed, because these surfaces are a touch darker than the
        // white they replaced.
        [AppTheme.Light] = new Palette(
            Bg: "#E0E9EB", Card: "#EEF5F7", CardSecondary: "#D7E2E5",
            SelectionBg: "#C0E3EC", Border: "#CCD4D6", BorderLight: "#A6B9BF",
            Text: "#1A1A1A", SubText: "#516267",
            Accent: "#0B6A84", AccentGlow: "#220B6A84", AccentFg: "#FFFFFF",
            GridAlt: "#E0E9EB", HeaderBg: "#D7E2E5", GridHeaderBg: "#D7E2E5", SearchBg: "#EEF5F7", InputBg: "#EEF5F7",
            SwitchActive: "#0B6A84", SwitchTrack: "#A6B9BF",
            Ram: "#155E75", RamFill: "#20155E75",
            Cpu: "#065F46", CpuFill: "#20065F46", CpuSecondary: "#991B1B", CpuSecondaryFill: "#40991B1B",
            RamSecondary: "#6D28D9",
            TrayMenuBg: "#FAE0E9EB", MenuGlassBg: "#D8E0E9EB", MenuGlassBorder: "#50A6B9BF", MenuSeparator: "#201A1A1A",
            // The dark faces' inks are tuned for a dark surface; on these tinted
            // surfaces the same green, amber and red fall below 4.5:1, so the
            // light face darkens them the way its CPU series already does.
            Sem: new Semantic(
                Success: "#065F46", SuccessSoft: "#15065F46", SuccessBorder: "#30065F46", SuccessGlow: "#33065F46",
                Warning: "#9A4406", WarningSoft: "#209A4406", WarningBorder: "#409A4406",
                Danger: "#991B1B", DangerSoft: "#25991B1B", DangerBorder: "#50991B1B", DangerGlow: "#33991B1B")),
    };

    // The two dark faces share one chrome: a translucent navy panel with white inks
    // reads correctly on both. The light face mirrors the same alphas with its
    // neutral dark ink (#1A1A1A), and keeps the tooltip glass dark because its text stays white.
    private static readonly Dictionary<AppTheme, GraphChrome> GraphChromePalette = new()
    {
        [AppTheme.CyberManager] = new GraphChrome(
            PlotBackground: "#59080E1A", PlotBorder: "#3CFFFFFF", Grid: "#19FFFFFF",
            MeterTitle: "#C8FFFFFF", MeterValue: "#F0F0F0", HoverLine: "#A0FFFFFF",
            TooltipBackground: "#DC0A101C"),
        [AppTheme.Gray] = new GraphChrome(
            PlotBackground: "#59080E1A", PlotBorder: "#3CFFFFFF", Grid: "#19FFFFFF",
            MeterTitle: "#C8FFFFFF", MeterValue: "#F0F0F0", HoverLine: "#A0FFFFFF",
            TooltipBackground: "#DC0A101C"),
        [AppTheme.Light] = new GraphChrome(
            PlotBackground: "#141A1A1A", PlotBorder: "#3C1A1A1A", Grid: "#191A1A1A",
            MeterTitle: "#C81A1A1A", MeterValue: "#1A1A1A", HoverLine: "#A01A1A1A",
            TooltipBackground: "#DC11181C"),
    };

    public static AppTheme CurrentTheme { get; private set; } = AppTheme.CyberManager;
    public static bool IsDarkTheme => CurrentTheme != AppTheme.Light;

    /// <summary>The accent tint currently painted. Gray still uses its own.</summary>
    public static string AccentTint { get; private set; } = AccentTints.DefaultId;

    /// <summary>Current accent intensity, 0 to 100. 100 keeps the certified tint.</summary>
    public static int AccentIntensity { get; private set; } = AccentTints.DefaultIntensity;

    /// <summary>
    /// Applies a theme, an accent tint and its intensity. The tint overrides the
    /// accent positions of the palette, so one table decides the app's colour
    /// and the rest are left exactly as the face defines them. Repeating the
    /// same values on the same resource dictionary is a no-op, so a settings
    /// change that does not touch colour never re-themes the chrome twice.
    /// </summary>
    public static void Apply(AppTheme theme, string? accentTint = null, int? accentIntensity = null)
    {
        var resolvedTint = AccentTints.Resolve(accentTint ?? AccentTint).Id;
        var normalizedIntensity = AccentTints.NormalizeIntensity(accentIntensity ?? AccentIntensity);
        var app = WApp.Current;
        if (app is null)
        {
            // Headless test hosts have no Application; keep the live state in sync
            // without touching resources.
            CurrentTheme = theme;
            AccentTint = resolvedTint;
            AccentIntensity = normalizedIntensity;
            return;
        }
        var res = app.Resources;
        if (ReferenceEquals(_appliedResources, res)
            && CurrentTheme == theme
            && string.Equals(AccentTint, resolvedTint, StringComparison.Ordinal)
            && AccentIntensity == normalizedIntensity)
        {
            return;
        }

        CurrentTheme = theme;
        AccentTint = resolvedTint;
        AccentIntensity = normalizedIntensity;
        FillResources(res, theme, AccentTint, AccentIntensity);
        _appliedResources = res;
        if (app.MainWindow != null) app.MainWindow.Background = (System.Windows.Media.Brush)res["BgBrush"];
    }

    private static System.Windows.ResourceDictionary? _appliedResources;

    /// <summary>
    /// Writes one theme's colours into a resource dictionary. Kept separate from
    /// <see cref="Apply"/> so the palette seed can be checked without a live Application.
    /// </summary>
    internal static void FillResources(System.Windows.ResourceDictionary res, AppTheme theme, string? accentTint, int accentIntensity = AccentTints.DefaultIntensity)
    {
        var p = Palettes[theme];
        void Set(string k, string hex) => res[k] = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex)!);
        Set("BgBrush", p.Bg); Set("CardBrush", p.Card); Set("CardSecondaryBrush", p.CardSecondary);
        Set("SelectionBgBrush", p.SelectionBg); Set("BorderBrush", p.Border); Set("BorderLightBrush", p.BorderLight);
        // A full surface fill stays visible over both the card and the input background.
        var card = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(p.Card)!;
        var ink = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(p.Text)!;
        static byte HoverChannel(byte surface, byte text) => (byte)Math.Round(surface * 0.84 + text * 0.16);
        res["ControlHoverBrush"] = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(
            HoverChannel(card.R, ink.R), HoverChannel(card.G, ink.G), HoverChannel(card.B, ink.B)));

        Set("TextBrush", p.Text); Set("SubTextBrush", p.SubText); Set("AccentBrush", p.Accent);
        Set("AccentGlowBrush", p.AccentGlow); Set("AccentFgBrush", p.AccentFg); Set("GridAltBrush", p.GridAlt);
        Set("HeaderBgBrush", p.HeaderBg); Set("GridHeaderBgBrush", p.GridHeaderBg); Set("SearchBgBrush", p.SearchBg); Set("InputBgBrush", p.InputBg);
        Set("SwitchActiveBrush", p.SwitchActive); Set("SwitchTrackBrush", p.SwitchTrack);
        Set("RamBrush", p.Ram); Set("RamFillBrush", p.RamFill);
        var (disk, diskFill) = theme switch
        {
            AppTheme.CyberManager => ("#A78BFA", "#25A78BFA"),
            AppTheme.Gray => ("#A9ABB5", "#25A9ABB5"),
            _ => ("#70529D", "#2570529D")
        };
        Set("DiskBrush", disk); Set("DiskFillBrush", diskFill);
        res["DiskColor"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(disk)!;
        var (gpu, gpuFill) = theme switch
        {
            AppTheme.CyberManager => ("#F472B6", "#20F472B6"),
            AppTheme.Gray => ("#F472B6", "#20F472B6"),
            _ => ("#BE185D", "#20BE185D")
        };
        Set("GpuBrush", gpu); Set("GpuFillBrush", gpuFill);
        res["GpuColor"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(gpu)!;
        Set("CpuBrush", p.Cpu);
        Set("CpuFillBrush", p.CpuFill); Set("CpuSecondaryBrush", p.CpuSecondary);
        Set("CpuSecondaryFillBrush", p.CpuSecondaryFill);
        Set("RamSecondaryBrush", p.RamSecondary);
        Set("MenuGlassBgBrush", p.MenuGlassBg); Set("MenuGlassBorderBrush", p.MenuGlassBorder);
        var submenuColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(p.MenuGlassBg)!;
        submenuColor.A = byte.MaxValue;
        res["MenuSubmenuBgBrush"] = new System.Windows.Media.SolidColorBrush(submenuColor);
        Set("TrayMenuBgBrush", p.TrayMenuBg);
        Set("MenuSeparatorBrush", p.MenuSeparator);
        Set("SuccessBrush", p.Sem.Success); Set("SuccessSoftBrush", p.Sem.SuccessSoft);
        Set("SuccessBorderBrush", p.Sem.SuccessBorder); Set("SuccessGlowBrush", p.Sem.SuccessGlow);
        Set("WarningBrush", p.Sem.Warning); Set("WarningSoftBrush", p.Sem.WarningSoft);
        Set("WarningBorderBrush", p.Sem.WarningBorder);
        Set("DangerBrush", p.Sem.Danger); Set("DangerSoftBrush", p.Sem.DangerSoft);
        Set("DangerBorderBrush", p.Sem.DangerBorder); Set("DangerGlowBrush", p.Sem.DangerGlow);
        var g = GraphChromePalette[theme];
        Set("GraphPlotBackgroundBrush", g.PlotBackground); Set("GraphPlotBorderBrush", g.PlotBorder);
        Set("GraphGridBrush", g.Grid); Set("GraphMeterTitleBrush", g.MeterTitle);
        Set("GraphMeterValueBrush", g.MeterValue); Set("GraphHoverLineBrush", g.HoverLine);
        Set("GraphTooltipBackgroundBrush", g.TooltipBackground);
        res["RamColor"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(p.Ram)!;
        res["CpuColor"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(p.Cpu)!;
        res["CpuSecondaryColor"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(p.CpuSecondary)!;
        res["RamSecondaryColor"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(p.RamSecondary)!;
        res["AccentColor"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(p.Accent)!;

        // The tint owns the accent positions. Gray is monochrome for its palette
        // already, but the accent still has to follow what the user picked, so
        // every face takes its value from the same table.
        var accent = AccentTints.TextFor(theme, accentTint, accentIntensity);
        var (accentFill, accentInk) = AccentTints.ForFill(theme, accentTint, accentIntensity);
        Set("AccentBrush", accent);
        // The fill is its own token: it is what pills and the slider paint, and
        // it carries the ink. Most tints use the same value in both roles, red
        // does not.
        Set("AccentFillBrush", accentFill);
        Set("AccentFillHoverBrush", AccentTints.HoverFill(theme, accentTint, accentIntensity));
        Set("AccentFgBrush", accentInk);
        // Switches follow the selected tint but never mute with the slider:
        // the suite contract keeps switch controls out of intensity scaling.
        Set("SwitchActiveBrush", AccentTints.ForFill(theme, accentTint, AccentTints.DefaultIntensity).Fill);
        var brandAccent = AccentTints.TextFor(theme, AccentTints.DefaultId);
        Set("BrandAccentBrush", brandAccent);
        BrandPalettes.ApplyTo(res, theme, accentTint, p.Text);
        res["AccentColor"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accent)!;
        var accentColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accent)!;
        res["AccentGlowBrush"] = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromArgb(0x33, accentColor.R, accentColor.G, accentColor.B));

        // Deep shade of the tint for filled selected states (the main tab pill):
        // the face values are tuned bright so they read as ink on dark surfaces,
        // which makes a fill look neon with a dark label on it. The deep shade
        // keeps the hue, drops the lightness, and carries a white label - the
        // same pairing the Light face already used. DeepFill darkens until the
        // white label clears 4.5:1 at any intensity (AccentTintTests measures it).
        var deepColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(AccentTints.DeepFill(accent))!;
        res["AccentDeepBrush"] = new System.Windows.Media.SolidColorBrush(deepColor);
        res["AccentDeepFgBrush"] = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.White);
    }

    public static Palette Get(AppTheme t) => Palettes[t];
}
