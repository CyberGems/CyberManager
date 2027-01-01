using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.UI.Controls;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ResourceAlertWindowTests
{
    [Fact]
    public void DefaultDismissDelayIsTenSeconds()
    {
        var presenter = new ResourceAlertPresenter();
        Assert.Equal(TimeSpan.FromSeconds(10), ResourceAlertPresenter.DefaultDismissDelay);
        Assert.Equal(TimeSpan.FromSeconds(10), presenter.DismissDelay);
        Assert.False(presenter.IsDismissTimerRunning);
        presenter.Dispose();
    }

    [Fact]
    public Task HoverPausesRealWindowTimerAndLeavingResumesAutoDismiss() => OnSta(() =>
    {
        using var language = Strings.UseLanguage(Lang.English);
        var presenter = new ResourceAlertPresenter(TimeSpan.FromMilliseconds(250));
        try
        {
            var opened = 0;
            presenter.Show(new List<ResourceAlertMessage>
            {
                new(ResourceAlertKind.Disk, "Disk warning", "D:\\ Media · 8.4 GB free", Strings.T("AlertOpenLocation"), () => opened++)
            });
            var window = Assert.IsType<Window>(presenter.Window);
            Assert.True(window.IsVisible);
            Assert.Single(Assert.IsType<StackPanel>(presenter.View!.CardsPanel).Children);
            Assert.True(presenter.IsDismissTimerRunning);

            // Keep the test window away from the pointer while its real dispatcher timer runs.
            window.Left = -10000;
            window.Top = -10000;
            Pump(120);
            Assert.True(window.IsVisible, "the alert closed before its dismissal interval elapsed");

            window.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
            {
                RoutedEvent = UIElement.MouseEnterEvent
            });
            Assert.False(presenter.IsDismissTimerRunning);
            Pump(320);
            Assert.True(window.IsVisible, "hovering over the alert did not pause the dismissal timer");

            window.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
            {
                RoutedEvent = UIElement.MouseLeaveEvent
            });
            Assert.True(presenter.IsDismissTimerRunning);
            Pump(380);
            Assert.Null(presenter.Window);
            Assert.Null(presenter.View);
            Assert.False(presenter.IsDismissTimerRunning);
            Assert.Equal(0, opened);

            // A later alert creates a fresh window and restarts the same cycle.
            presenter.Show(new List<ResourceAlertMessage>
            {
                new(ResourceAlertKind.Cpu, "CPU usage", "94%", Strings.T("AlertProcesses"), () => { })
            });
            Assert.NotNull(presenter.Window);
            Assert.True(Assert.IsType<Window>(presenter.Window).IsVisible);
            Assert.True(presenter.IsDismissTimerRunning);
        }
        finally { presenter.Dispose(); }
    });

    [Fact]
    public Task ClickingAlertClosesRealWindowAndInvokesAction() => OnSta(() =>
    {
        using var language = Strings.UseLanguage(Lang.English);
        var presenter = new ResourceAlertPresenter(TimeSpan.FromMinutes(1));
        try
        {
            var actions = 0;
            presenter.Show(new List<ResourceAlertMessage>
            {
                new(ResourceAlertKind.Cpu, Strings.T("AlertCpu"), "94%", Strings.T("AlertProcesses"), () => actions++)
            });
            var window = Assert.IsType<Window>(presenter.Window);
            Assert.True(window.IsVisible);
            var card = Assert.IsType<ResourceAlertCard>(Assert.Single(presenter.View!.CardsPanel.Children));

            card.ActionButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(20);

            Assert.Equal(1, actions);
            Assert.Null(presenter.Window);
            Assert.Null(presenter.View);
            Assert.False(presenter.IsDismissTimerRunning);
            Assert.False(window.IsVisible);
        }
        finally { presenter.Dispose(); }
    });

    private static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(milliseconds)
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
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
