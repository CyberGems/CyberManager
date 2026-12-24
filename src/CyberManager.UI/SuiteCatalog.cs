using System.Reflection;
using System.Text.Json;
using CyberManager.Common.I18n;

namespace CyberManager.UI;

/// <summary>
/// A sister app from the embedded suite manifest. The short pitch is read from
/// the locale catalogs (key <c>SuitePitch_{Slug}</c>), never from the manifest.
/// </summary>
internal sealed record SuiteApp(string Slug, string Name, string Site)
{
    /// <summary>
    /// Short localized pitch for <paramref name="language"/>. <see cref="Strings.Get"/>
    /// falls back to English when the active catalog lacks the key; the English
    /// catalog is the reference, so the pitch is never empty for a shipped slug.
    /// </summary>
    internal string PitchFor(Lang language) =>
        Strings.Get($"SuitePitch_{Slug}", language) ?? Strings.Get($"SuitePitch_{Slug}");
}

internal static class SuiteCatalog
{
    private const string HostSlug = "cybermanager";
    private const string ResourceName = "CyberManager.UI.Assets.Suite.suite.json";

    /// <summary>Every suite app except CyberManager itself, in manifest order.</summary>
    public static IReadOnlyList<SuiteApp> Others { get; } = Load();

    private static List<SuiteApp> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded suite manifest '{ResourceName}' was not found.");
        using var document = JsonDocument.Parse(stream);
        var apps = new List<SuiteApp>();
        foreach (var entry in document.RootElement.GetProperty("apps").EnumerateArray())
        {
            var slug = entry.GetProperty("slug").GetString();
            if (slug is null || string.Equals(slug, HostSlug, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            apps.Add(new SuiteApp(
                slug,
                entry.GetProperty("name").GetString() ?? slug,
                entry.GetProperty("site").GetString() ?? string.Empty));
        }

        return apps;
    }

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
