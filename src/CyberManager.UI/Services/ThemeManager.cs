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
    /// </summary>
    private static readonly Dictionary<AppTheme, Palette> Palettes = new()
    {
        [AppTheme.CyberManager] = new("#090D14","#131A26","#1A2535","#20344A","#29394D","#42566B","#F0F6FC","#93A2B4","#24A6B5","#3324A6B5","#FFFFFF","#101824","#1B2737","#111A27","#111A27","#24A6B5","#29394D","#24A6B5","#2024A6B5","#10B981","#2010B981","#F37575","#40F37575","#BE80F9","#FA0F1623","#C40F1623","#403DB5C5","#1EFFFFFF",
            new("#10B981","#1510B981","#3010B981","#3310B981","#F59E0B","#20F59E0B","#40F59E0B","#EF4444","#25EF4444","#50EF4444","#33EF4444")),
        [AppTheme.Gray] = new("#121214","#1A1A1E","#222228","#282834","#2E2E38","#424250","#EDEDF0","#9E9EA8","#6366F1","#336366F1","#FFFFFF","#161619","#222229","#16161A","#16161A","#6366F1","#2E2E38","#00E5FF","#2000E5FF","#10B981","#2010B981","#F05555","#40F05555","#B166F8","#FA14141A","#C414141A","#30FFFFFF","#1EFFFFFF",
            new("#10B981","#1510B981","#3010B981","#3310B981","#F59E0B","#20F59E0B","#40F59E0B","#EF4444","#25EF4444","#50EF4444","#33EF4444")),
        [AppTheme.Light] = new("#F8FAFC","#FFFFFF","#F1F5F9","#D7ECEF","#E2E8F0","#CBD5E1","#0F172A","#64748B","#0D6B7B","#220D6B7B","#FFFFFF","#F8FAFC","#F1F5F9","#FFFFFF","#FFFFFF","#0D6B7B","#CBD5E1","#0E7490","#200E7490","#047555","#20047555","#C72222","#40C72222","#7C3AED","#FAF8FAFC","#D8F8FAFC","#50CBD5E1","#200F172A",
            // The dark faces' inks are tuned for a dark surface; on white the same
            // green, amber and red fall below 4.5:1, so the light face darkens them
            // the way its CPU and secondary series already do.
            new("#047555","#15047555","#30047555","#33047555","#B45309","#20B45309","#40B45309","#C72222","#25C72222","#50C72222","#33C72222")),
    };

    // The two dark faces share one chrome: a translucent navy panel with white inks
    // reads correctly on both. The light face mirrors the same alphas with its dark
    // ink (#0F172A), and keeps the tooltip glass dark because its text stays white.
    private static readonly Dictionary<AppTheme, GraphChrome> GraphChromePalette = new()
    {
        [AppTheme.CyberManager] = new("#59080E1A","#3CFFFFFF","#19FFFFFF","#C8FFFFFF","#F0F0F0","#A0FFFFFF","#DC0A101C"),
        [AppTheme.Gray] = new("#59080E1A","#3CFFFFFF","#19FFFFFF","#C8FFFFFF","#F0F0F0","#A0FFFFFF","#DC0A101C"),
        [AppTheme.Light] = new("#140F172A","#3C0F172A","#190F172A","#C80F172A","#0F172A","#A00F172A","#DC0A101C"),
    };

    public static AppTheme CurrentTheme { get; private set; } = AppTheme.CyberManager;
    public static bool IsDarkTheme => CurrentTheme != AppTheme.Light;

    /// <summary>The accent tint currently painted. Gray still uses its own.</summary>
    public static string AccentTint { get; private set; } = AccentTints.DefaultId;

    /// <summary>
    /// Applies a theme and an accent tint. The tint overrides the accent
    /// positions of the palette, so one table decides the app's colour and the
    /// Rest are left exactly as the face defines them.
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
