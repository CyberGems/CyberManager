using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace CyberManager.Common.I18n;

/// <summary>
/// Single source of truth for user-facing text. Every shipped language has its
/// own catalog under <c>I18n/Locales</c>, embedded in this assembly and loaded
/// by the same code that reads the <see cref="Languages"/> registry. A key that
/// is missing from the active catalog falls back to English, and a key missing
/// everywhere surfaces as the key itself so it stays visible during development.
/// </summary>
public static class Strings
{
    private const string ResourcePrefix = "CyberManager.Common.I18n.Locales.";

    // One readonly field holds both results, so the load runs once and the
    // problems cannot be wiped by a later static initializer.
    private static readonly (Dictionary<string, Dictionary<string, string>> Catalogs, List<string> Problems) Loaded =
        LoadCatalogs();

    private static Lang _current = Languages.Default;

    // A per-execution-context override. The application switches the interface language through
    // Current, which stays process-wide so background threads keep reading the language the user
    // picked. Tests use UseLanguage instead: their override lives on the test's own context, so
    // two classes can assert different languages in parallel without seeing each other's change.
    private static readonly AsyncLocal<Lang?> Scoped = new();

    /// <summary>
    /// Raised after <see cref="Current"/> accepts a shipped language. Interface
    /// hosts use it to re-read text they cached or bound before the switch.
    /// <see cref="UseLanguage"/> scopes do not raise it, so parallel tests stay
    /// isolated.
    /// </summary>
    public static event Action? LanguageChanged;

    /// <summary>
    /// Active interface language. An unknown value is ignored, so the active
    /// language is always one the app ships. A scoped <see cref="UseLanguage"/>
    /// override, when present, wins.
    /// </summary>
    public static Lang Current
    {
        get => Scoped.Value ?? _current;
        set
        {
            if (value is not null && Languages.Find(value.Code) is not null)
            {
                _current = value;
                Scoped.Value = null;
                ApplyCulture(value);
                LanguageChanged?.Invoke();
            }
        }
    }

    /// <summary>
    /// Numbers and dates follow the language the user picked, not the Windows
    /// regional format: an English interface on a Spanish system renders
    /// "1,234.5", and the Spanish one renders "1.234,5". Every formatter in the
    /// app reads <see cref="CultureInfo.CurrentCulture"/>, so switching the
    /// language repoints the current thread and the default for new threads.
    /// Scoped test overrides deliberately skip this, to stay parallel-safe.
    /// </summary>
    private static void ApplyCulture(Lang language)
    {
        CultureInfo culture;
        try
        {
            culture = CultureInfo.GetCultureInfo(language.Code);
        }
        catch (CultureNotFoundException)
        {
            return;
        }

        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
    }

    /// <summary>
    /// Pins the interface language for the current execution context until the returned scope is
    /// disposed. Unlike the <see cref="Current"/> setter this never touches the process-wide
    /// value, so parallel readers of <see cref="T"/> keep their own language.
    /// </summary>
    public static IDisposable UseLanguage(Lang language)
    {
        if (language is null || Languages.Find(language.Code) is null)
        {
            return EmptyLanguageScope.Instance;
        }

        var previous = Scoped.Value;
        Scoped.Value = language;
        return new LanguageScope(previous);
    }

    private sealed class LanguageScope : IDisposable
    {
        private readonly Lang? _previous;
        private bool _disposed;

        public LanguageScope(Lang? previous) => _previous = previous;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Scoped.Value = _previous;
        }
    }

    private sealed class EmptyLanguageScope : IDisposable
    {
        public static readonly EmptyLanguageScope Instance = new();
        public void Dispose() { }
    }

    /// <summary>Every key defined in the reference catalog, for completeness tests.</summary>
    public static IEnumerable<string> Keys => ReferenceCatalog.Keys;

    /// <summary>
    /// Catalog problems found while loading (a missing or empty embedded file).
    /// Exposed so the test suite can fail on a catalog the runtime had to skip.
    /// </summary>
    public static IReadOnlyList<string> LoadProblems => Loaded.Problems;

    /// <summary>Value of a key in the active catalog, falling back to English.</summary>
    public static string T(string key, params object[] args)
    {
        var text = Get(key);
        return args.Length == 0 ? text : string.Format(System.Globalization.CultureInfo.CurrentCulture, text, args);
    }

    /// <summary>Value of a key, falling back to English and then to the key itself.</summary>
    public static string Get(string key)
    {
        if (TryGet(Current, key, out var text))
        {
            return text;
        }

        if (TryGet(Languages.Default, key, out var fallback))
        {
            return fallback;
        }

        // A missing key is a programming error; return the key instead of an
        // empty string so it is visible during development and in reports.
        return key;
    }

    /// <summary>Value of a key in one specific catalog, or null when it is absent there.</summary>
    public static string? Get(string key, Lang language) =>
        TryGet(language, key, out var text) ? text : null;

    private static Dictionary<string, string> ReferenceCatalog =>
        Loaded.Catalogs.TryGetValue(Languages.Default.Code, out var catalog)
            ? catalog
            : new Dictionary<string, string>(StringComparer.Ordinal);

    private static bool TryGet(Lang language, string key, out string text)
    {
        if (Loaded.Catalogs.TryGetValue(language.Code, out var catalog)
            && catalog.TryGetValue(key, out var value))
        {
            text = value;
            return true;
        }

        text = string.Empty;
        return false;
    }

    private static (Dictionary<string, Dictionary<string, string>>, List<string>) LoadCatalogs()
    {
        var catalogs = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        var problems = new List<string>();
        var assembly = typeof(Strings).Assembly;

        foreach (var language in Languages.All)
        {
            var resourceName = ResourcePrefix + language.Code + ".json";
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                problems.Add($"Missing embedded catalog {resourceName}.");
                continue;
            }

            try
            {
                using var reader = new StreamReader(stream);
                var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(reader.ReadToEnd());
                if (parsed is null || parsed.Count == 0)
                {
                    problems.Add($"Catalog {resourceName} is empty.");
                    continue;
                }

                catalogs[language.Code] = new Dictionary<string, string>(parsed, StringComparer.Ordinal);
            }
            catch (JsonException ex)
            {
                problems.Add($"Catalog {resourceName} is not valid JSON: {ex.Message}");
            }
        }

        return (catalogs, problems);
    }
}
