using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml.Linq;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The disk activity lamp follows its own fast probe. It must map direction to colour, keep a
/// lone probe tick visible, give up its colour the moment probing stops, and resolve its inks
/// from the theme without a bitmap effect.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class DiskActivityLedTests
{
    [Fact]
    public Task MapsDirectionToStateAndColour() => OnSta(() =>
    {
        var led = new DiskActivityLed();
        Assert.Equal(DiskActivityState.Unavailable, led.State);

        led.SetActivity(new DiskActivityReading(true, false, false));
        Assert.Equal(DiskActivityState.Idle, led.State);
        led.SetActivity(new DiskActivityReading(true, true, false));
        Assert.Equal(DiskActivityState.Reading, led.State);
        led.SetActivity(new DiskActivityReading(true, false, true));
        Assert.Equal(DiskActivityState.Writing, led.State);
        led.SetActivity(new DiskActivityReading(true, true, true));
        Assert.Equal(DiskActivityState.ReadingAndWriting, led.State);

        // A reading that could not be taken never claims activity.
        led.SetActivity(new DiskActivityReading(false, true, true));
        Assert.Equal(DiskActivityState.Unavailable, led.State);
    });

    [Fact]
    public Task LoneProbeTickStaysLitForTheMinimumTime() => OnSta(() =>
    {
        long now = 10_000;
        var changes = 0;
        var led = new DiskActivityLed(() => now) { LensSize = 8 };
        led.StateChanged += (_, _) => changes++;

        led.SetActivity(new DiskActivityReading(true, true, false));
        Assert.Equal(DiskActivityState.Reading, led.State);
        // The lamp is 8 DIP plus a 3 DIP halo on every side.
        led.Measure(new Size(100, 100));
        Assert.Equal(new Size(14, 14), led.DesiredSize);

        // Silence inside the hold window keeps the lamp on, so a burst of a single tick is visible.
        now += DiskActivityLed.MinLitMilliseconds - 1;
        led.SetActivity(new DiskActivityReading(true, false, false));
        Assert.Equal(DiskActivityState.Reading, led.State);

        now += 2;
        led.SetActivity(new DiskActivityReading(true, false, false));
        Assert.Equal(DiskActivityState.Idle, led.State);
        Assert.Equal(2, changes);

        // A direction change while lit applies at once, and restarts the hold.
        led.SetActivity(new DiskActivityReading(true, false, true));
        Assert.Equal(DiskActivityState.Writing, led.State);
        now += 150;
        led.SetActivity(new DiskActivityReading(true, false, false));
        Assert.Equal(DiskActivityState.Writing, led.State);
    });

    [Fact]
    public Task ColoursFollowTheThemeAndRefreshWithoutAStateChange() => OnSta(() =>
    {
        var resources = new ResourceDictionary();
        long now = 0;
        var host = new Border { Resources = resources, Child = new DiskActivityLed(() => now) };
        var led = (DiskActivityLed)host.Child;
        foreach (var theme in new[] { AppTheme.CyberManager, AppTheme.Light, AppTheme.Gray })
        {
            resources.Clear();
            ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
            Color ColorOf(string key) => ((SolidColorBrush)resources[key]).Color;
            now += DiskActivityLed.MinLitMilliseconds + 1;

            // Idle ink is the theme's secondary text colour, so it reads as off on both faces.
            led.SetActivity(new DiskActivityReading(true, false, false));
            Assert.Equal(ColorOf("SubTextBrush"), led.CurrentColor);
            led.SetActivity(new DiskActivityReading(true, true, false));
            Assert.Equal(ColorOf("SuccessBrush"), led.CurrentColor);
            led.SetActivity(new DiskActivityReading(true, false, true));
            Assert.Equal(ColorOf("DangerBrush"), led.CurrentColor);
            led.SetActivity(new DiskActivityReading(true, true, true));
            Assert.Equal(ColorOf("WarningBrush"), led.CurrentColor);
        }

        // The lamp carries no bitmap effect: the halo is a gradient brush.
        Assert.Null(led.Effect);
    });

    [Fact]
    public Task PillAndChipLampsFollowTheProbeAndTheTooltipFollowsTheLamp() => OnSta(() =>
    {
        var indicator = new DiskActivityIndicator();
        var button = (Button)indicator.FindName("ActivityButton");
        indicator.UpdateMetrics(new()
        {
            Status = DiskMetricsStatus.Ready,
            Combined = new() { ActivePercent = 75, ReadBytesPerSecond = 1000, WriteBytesPerSecond = 2000 }
        });
        // The 500 ms sample no longer decides the lamp: without a probe reading it is idle.
        Assert.Contains(Strings.T("DiskIdle"), System.Windows.Automation.AutomationProperties.GetHelpText(button), StringComparison.Ordinal);
        Assert.Contains(DiskMetricFormatting.Rate(1000), System.Windows.Automation.AutomationProperties.GetHelpText(button), StringComparison.Ordinal);

        indicator.SetActivity(new DiskActivityReading(true, false, true));
        Assert.Equal(DiskActivityState.Writing, indicator.State);
        Assert.Contains(Strings.T("DiskWriting"), System.Windows.Automation.AutomationProperties.GetHelpText(button), StringComparison.Ordinal);

        var chip = new DiskMetricDisplay { IsCompact = true };
        Assert.Equal(DiskActivityState.Unavailable, chip.ActivityState);
        chip.SetActivity(new DiskActivityReading(true, true, true));
        Assert.Equal(DiskActivityState.ReadingAndWriting, chip.ActivityState);
        // Stopping the probe (no lamp on screen) clears the colour instead of freezing it.
        chip.SetActivity(default);
        Assert.Equal(DiskActivityState.Unavailable, chip.ActivityState);
    });

    [Fact]
    public Task WidgetLampIsProbeFedInTheExpandedAndCompactLayouts() => OnSta(() =>
    {
        var window = new FloatingMetricsWindow(new AppSettings { WidgetAlwaysOnTop = false }, CreateWidgetResources());
        try
        {
            var pill = (DiskActivityIndicator)window.FindName("DiskActivityLed");
            var graph = (DiskMetricDisplay)window.FindName("DiskGraph");
            Assert.False(window.ShowsDiskLamp);
            window.SetLayoutMode(WidgetLayout.Compact);
            Assert.False(window.ShowsDiskLamp);
            window.Show();
            Drain();
            // The window resolves its layout for the monitor once shown, so set it afterwards.
            window.SetLayoutMode(WidgetLayout.Compact);
            Assert.True(window.IsVisible);
            Assert.True(window.ShowsDiskLamp);
            window.SetDiskActivity(new DiskActivityReading(true, true, false));
            Assert.Equal(DiskActivityState.Reading, pill.State);
            Assert.Equal(DiskActivityState.Reading, graph.ActivityState);
            // The expanded disk graph carries the same lamp, so it keeps the probe running.
            window.SetLayoutMode(WidgetLayout.Expanded);
            Assert.True(window.ShowsDiskLamp);
            window.SetDiskActivity(new DiskActivityReading(true, false, true));
            Assert.Equal(DiskActivityState.Writing, graph.ActivityState);
            window.SetLayoutMode(WidgetLayout.Minimal);
            Assert.False(window.ShowsDiskLamp);
            window.SetLayoutMode(WidgetLayout.Compact);
            Assert.True(window.ShowsDiskLamp);
            window.Hide();
            Assert.False(window.ShowsDiskLamp);
        }
        finally { window.Close(); }
        Assert.False(window.ShowsDiskLamp);
    });

    [Fact]
    public void LampXamlCarriesNoDropShadowEffect()
    {
        var root = RepoRoot();
        foreach (var relative in new[] { Path.Combine("src", "CyberManager.UI", "Controls", "DiskActivityIndicator.xaml"), Path.Combine("src", "CyberManager.UI", "Controls", "DiskMetricDisplay.xaml") })
        {
            var xaml = File.ReadAllText(Path.Combine(root, relative));
            Assert.DoesNotContain("DropShadowEffect", xaml);
            Assert.Contains("DiskActivityLed", xaml);
        }
    }

    // The widget needs the production ModernContextMenu style from App.xaml plus the theme.
    private static ResourceDictionary CreateWidgetResources()
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["ModernMenuItem"] = new Style(typeof(MenuItem)),
            ["ModernMenuSeparator"] = new Style(typeof(Separator))
        };
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "src/CyberManager.UI/App.xaml"))) directory = directory.Parent;
        Assert.NotNull(directory);
        var document = XDocument.Load(Path.Combine(directory.FullName, "src/CyberManager.UI/App.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var menuStyle = document.Descendants(presentation + "Style").Single(element => (string?)element.Attribute(x + "Key") == "ModernContextMenu");
        var dictionary = new XElement(presentation + "ResourceDictionary", new XAttribute(XNamespace.Xmlns + "x", x), new XElement(menuStyle));
        resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(dictionary.ToString()));
        ThemeManager.FillResources(resources, AppTheme.CyberManager, AccentTints.DefaultId);
        return resources;
    }

    private static void Drain()
    {
        var frame = new System.Windows.Threading.DispatcherFrame();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        System.Windows.Threading.Dispatcher.PushFrame(frame);
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CyberManager.slnx"))) return directory.FullName;
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate the repository root.");
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
