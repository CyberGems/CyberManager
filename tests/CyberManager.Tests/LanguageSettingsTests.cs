using System.Globalization;
using System.Text.Json;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using Xunit;

namespace CyberManager.Tests;

public class LanguageSettingsTests
{
    [Fact]
    public void Registry_ShipsSixLanguages()
    {
        Assert.Equal(6, Languages.All.Count);
        Assert.Equal(["en", "es", "de", "fr", "it", "pt-BR"], Languages.All.Select(language => language.Code));
    }

    [Fact]
    public void Registry_FindAcceptsCodeEnglishNameNativeNameAndCulture()
    {
        Assert.Equal(Languages.German, Languages.Find("de"));
        Assert.Equal(Languages.French, Languages.Find("French"));
        Assert.Equal(Languages.Italian, Languages.Find("Italiano"));
        Assert.Equal(Languages.PortugueseBrazil, Languages.Find("pt-br"));
        Assert.Null(Languages.Find("xx"));
    }

    [Fact]
    public void Registry_FromCultureMapsShippedCultures()
    {
        Assert.Equal(Languages.PortugueseBrazil, Languages.FromCulture(new CultureInfo("pt-BR")));
        Assert.Equal(Languages.German, Languages.FromCulture(new CultureInfo("de-AT")));
        Assert.Equal(Languages.Default, Languages.FromCulture(new CultureInfo("ja-JP")));
    }

    [Fact]
    public void Settings_LegacyNumericZero_ReadsAsSpanish()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"Language":0}""");
        Assert.Equal(Languages.Spanish, settings!.Language);
    }

    [Fact]
    public void Settings_LegacyNumericOne_ReadsAsEnglish()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"Language":1}""");
        Assert.Equal(Languages.English, settings!.Language);
    }

    [Fact]
    public void Settings_CodeValue_ReadsAsThatLanguage()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"Language":"pt-BR"}""");
        Assert.Equal(Languages.PortugueseBrazil, settings!.Language);
    }

    [Fact]
    public void Settings_UnknownCode_FallsBackToTheDefaultLanguage()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"Language":"kl"}""");
        Assert.Equal(Languages.Default, settings!.Language);
    }

    [Fact]
    public void Settings_SerializesTheLanguageAsItsCode()
    {
        var json = JsonSerializer.Serialize(new AppSettings { Language = Languages.German });
        Assert.Contains("\"Language\":\"de\"", json.Replace(" ", ""));
    }
}
