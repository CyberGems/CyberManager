using System.Text.Json;
using Xunit;

namespace CyberManager.Tests;

public class AboutUpdateStatusTests
{
    private static readonly string[] Locales = ["en", "es", "de", "fr", "it", "pt-BR"];

    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static string LocalePath(string locale) =>
        Path.Combine(RepoRoot, "src", "CyberManager.Common", "I18n", "Locales", locale + ".json");

    [Fact]
    public void UpToDateBannerFollowsCyberWallWithSemanticSuccessTokens()
    {
        var xaml = File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", "Views", "AboutView.xaml"));
        Assert.Contains("x:Name=\"UpdateStatusBanner\"", xaml);
        Assert.Contains("x:Name=\"UpdateStatusIconBox\"", xaml);
        Assert.Contains("x:Name=\"UpdateStatusIconPath\"", xaml);
        Assert.Contains("x:Name=\"UpdateStatusTitle\"", xaml);
        Assert.Contains("x:Name=\"UpdateStatusDetail\"", xaml);
        Assert.Contains("AutomationProperties.LiveSetting=\"Polite\"", xaml);
        Assert.DoesNotContain("UpdateStatusBorder", xaml);

        var code = File.ReadAllText(Path.Combine(RepoRoot, "src", "CyberManager.UI", "Views", "AboutView.xaml.cs"));
        Assert.Contains("SetBannerStyle(\"SuccessSoftBrush\", \"SuccessBorderBrush\", \"CardBrush\", \"SuccessBorderBrush\", \"SuccessBrush\", \"SuccessBrush\"", code);
        Assert.Contains("UpdateStatusTitle.Text = Strings.T(\"UpToDateHeadline\");", code);
        Assert.Contains("SetDetail(Strings.T(\"UpToDate\",", code);
        Assert.Contains("UpdateStatusBanner.Visibility = Visibility.Collapsed;", code);
    }

    [Fact]
    public void UpToDateDetailDoesNotRepeatTheHeadline()
    {
        // The headline already says the app is up to date; the detail names the latest version
        // the check compared against instead of saying "up to date" a second time.
        foreach (var locale in Locales)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(LocalePath(locale)));
            var headline = doc.RootElement.GetProperty("UpToDateHeadline").GetString() ?? "";
            var detail = doc.RootElement.GetProperty("UpToDate").GetString() ?? "";
            Assert.Contains("{0}", detail);
            Assert.NotEqual(headline, detail);
            Assert.True(detail.IndexOf("up to date", StringComparison.OrdinalIgnoreCase) < 0, $"{locale} detail repeats 'up to date': {detail}");
            Assert.True(detail.IndexOf("al día", StringComparison.OrdinalIgnoreCase) < 0, $"{locale} detail repeats 'al día': {detail}");
        }

        using var en = JsonDocument.Parse(File.ReadAllText(LocalePath("en")));
        Assert.Equal("Latest version: {0}", en.RootElement.GetProperty("UpToDate").GetString());
    }
}
