using System.Text.RegularExpressions;
using CyberManager.Common.I18n;
using Xunit;

namespace CyberManager.Tests;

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
        using (Strings.UseLanguage(Languages.German))
        {
            Assert.Equal(string.Format(System.Globalization.CultureInfo.CurrentCulture,
                    Strings.Get("ProcessesCount", Languages.German)!, 42),
                Strings.T("ProcessesCount", 42));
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

/// <summary>
/// Switching the process-wide language also repoints the formatting culture, so
/// numbers follow the interface language instead of the Windows regional format.
/// Sequential because it changes process-wide thread culture.
/// </summary>
[Collection("StringsSequential")]
public class StringsCultureSequentialTests
{
    [Fact]
    public void Current_SwitchingLanguageSwitchesTheFormattingCulture()
    {
        var previous = Strings.Current;
        try
        {
            Strings.Current = Lang.Spanish;
            Assert.Equal(",", System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator);
            Assert.Equal("1,5", 1.5.ToString("F1", System.Globalization.CultureInfo.CurrentCulture));

            Strings.Current = Lang.English;
            Assert.Equal(".", System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator);
            Assert.Equal("1.5", 1.5.ToString("F1", System.Globalization.CultureInfo.CurrentCulture));
        }
        finally
        {
            Strings.Current = previous;
        }
    }
}
