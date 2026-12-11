using WApp = System.Windows.Application;
using CyberManager.Common.Settings;

namespace CyberManager.UI.Services;

public static class ThemeManager
{
    public record Palette(
        string Bg, string Card, string CardSecondary, string SelectionBg, string Border, string BorderLight,
        string Text, string SubText, string Accent, string AccentGlow, string AccentFg,
        string GridAlt, string HeaderBg, string SearchBg, string InputBg, string SwitchActive, string SwitchTrack,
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
            GridAlt: "#101824", HeaderBg: "#1B2737", SearchBg: "#111A27", InputBg: "#111A27",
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
            GridAlt: "#161619", HeaderBg: "#222229", SearchBg: "#16161A", InputBg: "#16161A",
            SwitchActive: "#6366F1", SwitchTrack: "#2E2E38",
            Ram: "#00E5FF", RamFill: "#2000E5FF",
            Cpu: "#10B981", CpuFill: "#2010B981", CpuSecondary: "#F05555", CpuSecondaryFill: "#40F05555",
            RamSecondary: "#B166F8",
            TrayMenuBg: "#FA14141A", MenuGlassBg: "#C414141A", MenuGlassBorder: "#30FFFFFF", MenuSeparator: "#1EFFFFFF",
            Sem: new Semantic(
                Success: "#10B981", SuccessSoft: "#1510B981", SuccessBorder: "#3010B981", SuccessGlow: "#3310B981",
                Warning: "#F59E0B", WarningSoft: "#20F59E0B", WarningBorder: "#40F59E0B",
                Danger: "#EF4444", DangerSoft: "#25EF4444", DangerBorder: "#50EF4444", DangerGlow: "#33EF4444")),
        // Warm paper surfaces, never pure white: the light face reads as stone and
        // ivory, with a warm near-black ink (#201A15) carrying the text. The series
        // inks sit one step darker than the old slate face needed, because the warm
        // surfaces are a touch darker than the white they replaced.
        [AppTheme.Light] = new Palette(
            Bg: "#F6F1E8", Card: "#FCF8F1", CardSecondary: "#EFE7D8",
            SelectionBg: "#E2EDE6", Border: "#E9E0CE", BorderLight: "#C4B59B",
            Text: "#201A15", SubText: "#655C4F",
            Accent: "#0D6B7B", AccentGlow: "#220D6B7B", AccentFg: "#FFFFFF",
            GridAlt: "#F6F1E8", HeaderBg: "#EFE7D8", SearchBg: "#FCF8F1", InputBg: "#FCF8F1",
            SwitchActive: "#0D6B7B", SwitchTrack: "#C4B59B",
            Ram: "#0E7490", RamFill: "#200E7490",
            Cpu: "#047555", CpuFill: "#20047555", CpuSecondary: "#B91C1C", CpuSecondaryFill: "#40B91C1C",
            RamSecondary: "#6D28D9",
            TrayMenuBg: "#FAF6F1E8", MenuGlassBg: "#D8F6F1E8", MenuGlassBorder: "#50C4B59B", MenuSeparator: "#20201A15",
            // The dark faces' inks are tuned for a dark surface; on these warm
            // surfaces the same green, amber and red fall below 4.5:1, so the
            // light face darkens them the way its CPU series already does.
            Sem: new Semantic(
                Success: "#047555", SuccessSoft: "#15047555", SuccessBorder: "#30047555", SuccessGlow: "#33047555",
                Warning: "#9A4406", WarningSoft: "#209A4406", WarningBorder: "#409A4406",
                Danger: "#B91C1C", DangerSoft: "#25B91C1C", DangerBorder: "#50B91C1C", DangerGlow: "#33B91C1C")),
    };

    // The two dark faces share one chrome: a translucent navy panel with white inks
    // reads correctly on both. The light face mirrors the same alphas with its warm
    // dark ink (#201A15), and keeps the tooltip glass dark because its text stays white.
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
            PlotBackground: "#14201A15", PlotBorder: "#3C201A15", Grid: "#19201A15",
            MeterTitle: "#C8201A15", MeterValue: "#201A15", HoverLine: "#A0201A15",
            TooltipBackground: "#DC171310"),
    };

    public static AppTheme CurrentTheme { get; private set; } = AppTheme.CyberManager;
    public static bool IsDarkTheme => CurrentTheme != AppTheme.Light;

    /// <summary>The accent tint currently painted. Gray still uses its own.</summary>
    public static string AccentTint { get; private set; } = AccentTints.DefaultId;

    /// <summary>
    /// Applies a theme and an accent tint. The tint overrides the accent
    /// positions of the palette, so one table decides the app's colour and the
    /// rest are left exactly as the face defines them.
    /// </summary>
    public static void Apply(AppTheme theme, string? accentTint = null)
    {
        CurrentTheme = theme;
        var p = Palettes[theme];
        AccentTint = AccentTints.Resolve(accentTint ?? AccentTint).Id;
        var res = WApp.Current.Resources;
        FillResources(res, theme, AccentTint);
        if (WApp.Current.MainWindow != null) WApp.Current.MainWindow.Background = (System.Windows.Media.Brush)res["BgBrush"];
    }

    /// <summary>
    /// Writes one theme's colours into a resource dictionary. Kept separate from
    /// <see cref="Apply"/> so the palette seed can be checked without a live Application.
    /// </summary>
    internal static void FillResources(System.Windows.ResourceDictionary res, AppTheme theme, string? accentTint)
    {
        var p = Palettes[theme];
        void Set(string k, string hex) => res[k] = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex)!);
        Set("BgBrush", p.Bg); Set("CardBrush", p.Card); Set("CardSecondaryBrush", p.CardSecondary);
        Set("SelectionBgBrush", p.SelectionBg); Set("BorderBrush", p.Border); Set("BorderLightBrush", p.BorderLight);
        Set("TextBrush", p.Text); Set("SubTextBrush", p.SubText); Set("AccentBrush", p.Accent);
        Set("AccentGlowBrush", p.AccentGlow); Set("AccentFgBrush", p.AccentFg); Set("GridAltBrush", p.GridAlt);
        Set("HeaderBgBrush", p.HeaderBg); Set("SearchBgBrush", p.SearchBg); Set("InputBgBrush", p.InputBg);
        Set("SwitchActiveBrush", p.SwitchActive); Set("SwitchTrackBrush", p.SwitchTrack);
        Set("RamBrush", p.Ram); Set("RamFillBrush", p.RamFill);
        Set("CpuBrush", p.Cpu);
        Set("CpuFillBrush", p.CpuFill); Set("CpuSecondaryBrush", p.CpuSecondary);
        Set("CpuSecondaryFillBrush", p.CpuSecondaryFill);
        Set("MenuGlassBgBrush", p.MenuGlassBg); Set("MenuGlassBorderBrush", p.MenuGlassBorder);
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
        var (accent, accentInk) = AccentTints.For(theme, accentTint);
        Set("AccentBrush", accent);
        Set("AccentFgBrush", accentInk);
        Set("SwitchActiveBrush", accent);
        res["AccentColor"] = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accent)!;
        var accentColor = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(accent)!;
        res["AccentGlowBrush"] = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromArgb(0x33, accentColor.R, accentColor.G, accentColor.B));
    }

    public static Palette Get(AppTheme t) => Palettes[t];
}
