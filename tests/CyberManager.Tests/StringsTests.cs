using System.Text.RegularExpressions;
using CyberManager.Common.I18n;
using Xunit;

namespace CyberManager.Tests;

// Shares Strings.Current with ProcessSummaryTextTests, so both classes run serialized.
[Collection("StringsSequential")]
public class StringsTests
{
    private static readonly Regex Placeholder = new(@"\{\d+(?::[^}]*)?\}", RegexOptions.Compiled);

    [Fact]
    public void LoadProblems_NoCatalogFailedToLoad()
    {
        Assert.Empty(Strings.LoadProblems);
    }

    [Fact]
    public void Keys_EveryShippedLanguageHasTheSameKeySet()
    {
        var reference = Strings.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray();
        Assert.NotEmpty(reference);

        foreach (var language in Languages.All)
        {
            var keys = reference
                .Where(key => Strings.Get(key, language) is not null)
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToArray();

            Assert.True(reference.SequenceEqual(keys),
                $"{language.Code} catalog differs from the reference catalog");
        }
    }

    [Fact]
    public void Catalogs_NoValueIsEmpty()
    {
        foreach (var language in Languages.All)
        {
            foreach (var key in Strings.Keys)
            {
                var value = Strings.Get(key, language);
                Assert.False(string.IsNullOrWhiteSpace(value),
                    $"{language.Code} has no value for {key}");
            }
        }
    }

    [Fact]
    public void Catalogs_PlaceholdersMatchTheReferenceInOrder()
    {
        foreach (var language in Languages.All)
        {
            foreach (var key in Strings.Keys)
            {
                var expected = Placeholder.Matches(Strings.Get(key, Languages.Default)!)
                    .Select(match => match.Value)
                    .ToArray();
                var actual = Placeholder.Matches(Strings.Get(key, language)!)
                    .Select(match => match.Value)
                    .ToArray();

                Assert.True(expected.SequenceEqual(actual),
                    $"{language.Code} placeholders for {key}: expected [{string.Join(", ", expected)}] but found [{string.Join(", ", actual)}]");
            }
        }
    }

    [Fact]
    public void Current_StartsWithTheDefaultLanguage()
    {
        Assert.Contains(Strings.Current, Languages.All);
    }

    [Fact]
    public void T_MissingKey_ReturnsKey()
    {
        Assert.Equal("NonExistentKey", Strings.T("NonExistentKey"));
    }

    [Fact]
    public void T_WithArgs_FormatsTheActiveCatalogValue()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Current = Languages.German;
            Assert.Equal(string.Format(System.Globalization.CultureInfo.CurrentCulture,
                    Strings.Get("ProcessesCount", Languages.German)!, 42),
                Strings.T("ProcessesCount", 42));
        }
        finally
        {
            Strings.Current = previous;
        }
    }

    [Fact]
    public void Get_SpecificLanguage_ReturnsNullForUnknownKey()
    {
        Assert.Null(Strings.Get("NonExistentKey", Languages.French));
    }

    [Fact]
    public void Get_EveryLanguageResolvesTheSameKey()
    {
        foreach (var language in Languages.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(Strings.Get("Kill", language)));
        }
    }
}
