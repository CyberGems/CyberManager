using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

public class ResourceAlertTests
{
    [Fact]
    public void SustainedLoadNotifiesOnceUntilRecovery()
    {
        var episode = new AlertEpisode();
        for (long now = 0; now < 60000; now += 5000)
            Assert.False(episode.Check(true, now));
        Assert.True(episode.Check(true, 60000));
        Assert.False(episode.Check(true, 65000));
        Assert.False(episode.Check(false, 70000));
        Assert.False(episode.Check(true, 75000));
        Assert.False(episode.Check(true, 150000));
        for (long now = 155000; now < 210000; now += 5000)
            Assert.False(episode.Check(true, now));
        Assert.True(episode.Check(true, 210000));
    }

    [Fact]
    public void LegacyAlertCaptionsMapToStructuredCards()
    {
        using var scope = Strings.UseLanguage(Lang.English);
        var clicks = 0;
        var cpu = ResourceAlertMessage.FromCaption($"{Strings.T("AlertCpu")} · 94%\n{Strings.T("AlertProcesses")}", () => clicks++);
        Assert.Equal(ResourceAlertKind.Cpu, cpu.Kind);
        Assert.Equal(Strings.T("AlertCpu"), cpu.Title);
        Assert.Equal("94%", cpu.Detail);
        Assert.Equal(Strings.T("AlertProcesses"), cpu.ActionLabel);
        cpu.Open();
        Assert.Equal(1, clicks);

        var disk = ResourceAlertMessage.FromCaption($"{Strings.T("AlertSpace")} · D:\\ Media\n{Strings.T("AlertFree", 8.4)}", () => { });
        Assert.Equal(ResourceAlertKind.Disk, disk.Kind);
        Assert.Equal(Strings.T("AlertSpace"), disk.Title);
        Assert.Equal($"D:\\ Media · {Strings.T("AlertFree", 8.4)}", disk.Detail);
        Assert.Equal(Strings.T("AlertOpenLocation"), disk.ActionLabel);
    }

    [Fact]
    public void NotificationStringsExistInEveryShippedLanguage()
    {
        foreach (var language in Languages.All)
        {
            foreach (var key in new[]
                     {
                         "ResourceAlerts", "AlertCpu", "AlertRam", "AlertSpace", "AlertFree",
                         "AlertProcesses", "AlertOpenLocation", "Close"
                     })
            {
                var text = Strings.Get(key, language);
                Assert.False(string.IsNullOrWhiteSpace(text), $"{language.Code}: {key} is missing");
            }
        }
    }

    [Fact]
    public void VolumesHaveIndependentLimitsAndResetRestoresDefaults()
    {
        const long gb = 1073741824;
        var settings = new AppSettings
        {
            CpuAlert = true,
            RamAlert = true,
            DriveAlerts = new()
            {
                ["one"] = new() { Enabled = true },
                ["two"] = new() { Enabled = true, InGigabytes = true, Minimum = 30 }
            }
        };
        Assert.False(settings.DriveAlerts["one"].IsLow(10 * gb, 100 * gb));
        Assert.True(settings.DriveAlerts["one"].IsLow(9 * gb, 100 * gb));
        Assert.True(settings.DriveAlerts["two"].IsLow(10 * gb, 100 * gb));
        Assert.False(settings.DriveAlerts["two"].IsLow(30 * gb, 100 * gb));
        settings.ResetToDefaults();
        Assert.Null(settings.DriveAlerts);
        Assert.False(settings.CpuAlert);
        Assert.False(settings.RamAlert);
    }
}
