using CyberManager.Common.I18n;

namespace CyberManager.UI;

/// <summary>Sister apps shown in the About window. CyberManager itself is omitted.</summary>
internal sealed record SuiteApp(string Slug, string Name, string PitchEn, string PitchEs, string Site)
{
    /// <summary>Pitches that exist for a shipped language, keyed by language code.</summary>
    private Dictionary<string, string> Pitches => new(StringComparer.OrdinalIgnoreCase)
    {
        [Languages.Spanish.Code] = PitchEs
    };

    /// <summary>
    /// One-line pitch for the active language. The suite copy only exists in
    /// English and Spanish, so every other language reads the English line
    /// instead of branching on a language code at the call site.
    /// </summary>
    internal string PitchFor(Lang language) =>
        Pitches.TryGetValue(language.Code, out var pitch) ? pitch : PitchEn;
}

internal static class SuiteCatalog
{
    public static IReadOnlyList<SuiteApp> Others { get; } =
    [
        new("cyberclock", "CyberClock", "Desktop clock", "Reloj de escritorio", "https://cybergems.org/apps/cyberclock/"),
        new("cyberfeeds", "CyberFeeds", "RSS reader", "Lector RSS", "https://cybergems.org/apps/cyberfeeds/"),
        new("cyberlauncher", "CyberLauncher", "App launcher", "Lanzador de apps", "https://cybergems.org/apps/cyberlauncher/"),
        new("cybernotes", "CyberNotes", "Notes", "Notas", "https://cybergems.org/apps/cybernotes/"),
        new("cyberpaste", "CyberPaste", "Clipboard", "Portapapeles", "https://cybergems.org/apps/cyberpaste/"),
        new("cybersnap", "CyberSnap", "Screen capture suite", "Suite de captura de pantalla", "https://cybergems.org/apps/cybersnap/"),
        new("cybertray", "CyberTray", "Shortcut manager", "Accesos directos", "https://cybergems.org/apps/cybertray/"),
        new("cyberviewer", "CyberViewer", "Image viewer", "Visor de imágenes", "https://cybergems.org/apps/cyberviewer/"),
        new("cyberwall", "CyberWall", "Firewall", "Firewall", "https://cybergems.org/apps/cyberwall/"),
    ];

    public static IReadOnlyList<SuiteApp> Pick(int count, Random? random = null)
    {
        random ??= Random.Shared;
        var pool = Others.ToList();
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        return pool.Take(Math.Min(count, pool.Count)).ToList();
    }
}
