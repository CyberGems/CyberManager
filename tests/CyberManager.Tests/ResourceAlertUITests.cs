using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ResourceAlertUITests
{
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task NotificationSurfaceShowsAppIdentityAndCardsUseThemeTokens(AppTheme theme) => OnSta(() =>
    {
        using var scope = Strings.UseLanguage(Lang.English);
        var resources = CreateResources(theme);
        var view = new ResourceAlertNotificationView { Resources = resources };
        Assert.Equal("CyberManager", view.BrandNameValue);
        Assert.NotNull(view.BrandIconElement.Source);
        Assert.Equal(Strings.T("ResourceAlerts"), view.Subtitle);
        Assert.Equal(Strings.T("Close"), AutomationProperties.GetName(view.CloseButtonControl));

        var cpu = view.AddAlert(new ResourceAlertMessage(
            ResourceAlertKind.Cpu, Strings.T("AlertCpu"), "94%", Strings.T("AlertProcesses"), () => { }));
        var ram = view.AddAlert(new ResourceAlertMessage(
            ResourceAlertKind.Ram, Strings.T("AlertRam"), "89%", Strings.T("AlertProcesses"), () => { }));
        var disk = view.AddAlert(new ResourceAlertMessage(
            ResourceAlertKind.Disk, Strings.T("AlertSpace"), "D:\\ Media · 8.4 GB free", Strings.T("AlertOpenLocation"), () => { }));
        Layout(view);

        Assert.Equal(Strings.T("AlertCpu"), cpu.Title);
        Assert.Equal("94%", cpu.Detail);
        Assert.Equal(Strings.T("AlertProcesses"), cpu.ActionLabel);
        Assert.NotNull(cpu.IconGlyphElement.Data);
        Assert.Equal("D:\\ Media · 8.4 GB free", disk.Detail);
        Assert.Equal(Strings.T("AlertOpenLocation"), disk.ActionLabel);
        Assert.Equal(3, view.CardsPanel.Children.Count);

        AssertBrush(resources, "CpuBrush", ((SolidColorBrush)cpu.IconGlyphElement.Stroke).Color);
        AssertBrush(resources, "CpuFillBrush", ((SolidColorBrush)cpu.IconTileElement.Background).Color);
        AssertBrush(resources, "RamBrush", ((SolidColorBrush)ram.IconGlyphElement.Stroke).Color);
        AssertBrush(resources, "DiskBrush", ((SolidColorBrush)disk.IconGlyphElement.Stroke).Color);
        AssertBrush(resources, "CardBrush", ((SolidColorBrush)view.FrameElement.Background).Color);
        Assert.NotEqual(((SolidColorBrush)cpu.IconGlyphElement.Stroke).Color,
            ((SolidColorBrush)ram.IconGlyphElement.Stroke).Color);
    });

    [Fact]
    public Task AlertCardInvokesAndCloseButtonDismisses() => OnSta(() =>
    {
        using var scope = Strings.UseLanguage(Lang.English);
        var view = new ResourceAlertNotificationView { Resources = CreateResources(AppTheme.CyberManager) };
        var invoked = 0;
        var card = view.AddAlert(new ResourceAlertMessage(
            ResourceAlertKind.Other, "Disk warning", "Detail line", Strings.T("AlertOpenLocation"), () => { }));
        card.Invoked += (_, _) => invoked++;
        Assert.Contains("Disk warning", AutomationProperties.GetName(card.ActionButtonControl));
        Assert.Contains("Detail line", AutomationProperties.GetName(card.ActionButtonControl));
        card.ActionButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(1, invoked);

        var dismissed = 0;
        view.DismissRequested += (_, _) => dismissed++;
        view.CloseButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(1, dismissed);
        Assert.Equal("Close", (string?)view.CloseButtonControl.ToolTip);
    });

    private static ResourceDictionary CreateResources(AppTheme theme)
    {
        var resources = new ResourceDictionary
        {
            ["SuiteFocusVisual"] = new Style(typeof(Control)),
            ["SearchHistoryPanelItemStyle"] = new Style(typeof(Button))
        };
        ThemeManager.FillResources(resources, theme, AccentTints.DefaultId);
        return resources;
    }

    private static void Layout(FrameworkElement element)
    {
        element.Measure(new Size(412, 500));
        element.Arrange(new Rect(0, 0, 412, 500));
        element.UpdateLayout();
    }

    private static void AssertBrush(ResourceDictionary resources, string key, Color actual)
    {
        var expected = Assert.IsType<SolidColorBrush>(resources[key]);
        Assert.Equal(expected.Color, actual);
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception exception) { completion.SetException(exception); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
