using System.Text.Json;
using CyberManager.Common.Settings;
using Xunit;

namespace CyberManager.Tests;

public class WidgetLayoutSettingsTests
{
    [Fact]
    public void NewLayoutsPreserveLegacyChoicesAndRoundTripPerDisplay()
    {
        var settings = new AppSettings();
        settings.SetWidgetCompactMode("old", true, "800x600");
        Assert.Equal(WidgetLayout.Compact, settings.ResolveWidgetLayout("old"));
        Assert.Equal(WidgetLayout.Compact, settings.ResolveWidgetLayout("unknown", "800x600"));
        settings.SetWidgetLayout("small", WidgetLayout.Minimal, "1920x1080");
        settings.SetWidgetLayout("large", WidgetLayout.Expanded, "2560x1440");
        var restored = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
        Assert.Equal(WidgetLayout.Minimal, restored.ResolveWidgetLayout("small"));
        Assert.Equal(WidgetLayout.Minimal, restored.ResolveWidgetLayout("unknown", "1920x1080"));
        Assert.Equal(WidgetLayout.Compact, restored.ResolveWidgetLayout("old", "1920x1080"));
        Assert.Equal(WidgetLayout.Expanded, restored.ResolveWidgetLayout("large", "1920x1080"));
        restored.ResetToDefaults();
        Assert.Equal(WidgetLayout.Expanded, restored.ResolveWidgetLayout("small", "1920x1080"));
        Assert.Empty(restored.WidgetLayoutByMonitor);
        Assert.Empty(restored.WidgetLayoutByScreenSize);
    }

    [Fact]
    public void InvalidLayoutsFallBackWithoutLosingOtherSettings()
    {
        var settings = new AppSettings { WidgetLayoutMode = (WidgetLayout)99, WidgetCompactMode = true };
        settings.WidgetLayoutByMonitor["bad"] = (WidgetLayout)99;
        Assert.Equal(WidgetLayout.Compact, settings.ResolveWidgetLayout("bad"));
        settings.SetWidgetLayout("bad", (WidgetLayout)99);
        Assert.Equal(WidgetLayout.Expanded, settings.ResolveWidgetLayout("bad"));
    }
}
