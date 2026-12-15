using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.Core.Services;
using CyberManager.UI.Services;
using CyberManager.UI.ViewModels;
using CyberManager.UI.Views;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ServicesViewTests
{
    [Fact]
    public Task ExtraCommandsUseTheCurrentSelectionAndSafeLaunchTargets() => OnSta(() =>
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var source = new FakeServiceSource { DisplayName = "CyberGems & + # / ü" };
        ProcessStartInfo? launched = null;
        var fail = false;
        var view = new ServicesView(source, info => { if (fail) throw new Win32Exception(2); launched = info; });
        view.ConfigureMeasurement(false);
        var window = new Window { Content = view, Width = 1000, Height = 600, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            var processItem = (MenuItem)view.FindName("ProcessButton");
            var searchItem = (MenuItem)view.FindName("SearchOnlineItem");
            var openItem = (MenuItem)view.FindName("OpenServicesItem");
            Assert.False(processItem.IsEnabled); Assert.False(searchItem.IsEnabled); Assert.True(openItem.IsEnabled);
            searchItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Assert.Null(launched);
            openItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.NotNull(launched); Assert.True(launched.UseShellExecute);
            Assert.Equal(System.IO.Path.Combine(Environment.SystemDirectory, "mmc.exe"), launched.FileName);
            Assert.Equal(System.IO.Path.Combine(Environment.SystemDirectory, "services.msc"), Assert.Single(launched.ArgumentList));
            window.Show();
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (view.SampleCount == 0 && DateTime.UtcNow < deadline) Pump(50);
            var grid = (DataGrid)view.FindName("ServicesGrid");
            grid.SelectedIndex = 0;
            Assert.True(processItem.IsEnabled); Assert.True(searchItem.IsEnabled);
            var requestedPid = 0; view.ProcessRequested += pid => requestedPid = pid;
            processItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Assert.Equal(1234, requestedPid);
            searchItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal("https://www.google.com/search?q=" + Uri.EscapeDataString("CyberGemsTest " + source.DisplayName), launched.FileName);
            Assert.True(launched.UseShellExecute); Assert.Empty(launched.ArgumentList);
            source.State = ServiceState.Stopped; var before = view.SampleCount; view.RefreshNow();
            deadline = DateTime.UtcNow.AddSeconds(5);
            while (view.SampleCount == before && DateTime.UtcNow < deadline) Pump(50);
            Assert.False(processItem.IsEnabled); Assert.True(searchItem.IsEnabled);
            fail = true; openItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Contains("2", ((TextBlock)view.FindName("StatusText")).Text, StringComparison.Ordinal);
        }
        finally { view.Shutdown(); window.Close(); }
    });

    [Fact]
    public Task PollingStopsWhenHiddenMinimizedUnloadedOrClosed() => OnSta(() =>
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var source = new FakeServiceSource();
        var view = new ServicesView(source);
        var window = new Window { Content = view, Width = 1000, Height = 600, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            window.Show();
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (view.SampleCount == 0 && DateTime.UtcNow < deadline) Pump(50);
            Assert.True(view.SamplingActive); Assert.Equal(1, source.Collections);
            Assert.True(((DataGrid)view.FindName("ServicesGrid")).Items.Count > 0, ((TextBlock)view.FindName("StatusText")).Text);
            var row = ((DataGrid)view.FindName("ServicesGrid")).Items[0];
            view.UpdateLayout();
            var container = Assert.IsType<DataGridRow>(((DataGrid)view.FindName("ServicesGrid")).ItemContainerGenerator.ContainerFromItem(row));
            var peer = Assert.IsAssignableFrom<AutomationPeer>(UIElementAutomationPeer.CreatePeerForElement(container));
            Assert.Equal("CyberGems Test Service", peer.GetName());
            var resets = 0;
            ((INotifyCollectionChanged)System.Windows.Data.CollectionViewSource.GetDefaultView(((DataGrid)view.FindName("ServicesGrid")).ItemsSource)).CollectionChanged += (_, args) =>
            { if (args.Action == NotifyCollectionChangedAction.Reset) resets++; };
            source.State = ServiceState.Stopped;
            Pump(2100); Assert.True(source.Collections >= 2);
            Assert.Equal(ServiceState.Stopped, ((WindowsServiceRow)row).Entry.State);
            Assert.Equal(0, resets);
            Assert.Same(row, ((DataGrid)view.FindName("ServicesGrid")).Items[0]);
            view.Visibility = Visibility.Collapsed; var count = source.Collections;
            Pump(2200); Assert.False(view.SamplingActive); Assert.Equal(count, source.Collections);
            view.Visibility = Visibility.Visible; Pump(300); Assert.True(view.SamplingActive);
            window.WindowState = WindowState.Minimized; count = source.Collections;
            Pump(2200); Assert.False(view.SamplingActive); Assert.Equal(count, source.Collections);
            window.WindowState = WindowState.Normal; Pump(300); Assert.True(view.SamplingActive);
            window.Hide(); count = source.Collections;
            Pump(2200); Assert.False(view.SamplingActive); Assert.Equal(count, source.Collections);
            window.Show(); Pump(300); view.Shutdown(); count = source.Collections;
            Pump(2200); Assert.False(view.SamplingActive); Assert.Equal(count, source.Collections);
        }
        finally { window.Close(); }
    });
    [Theory]
    [InlineData(null, null)]
    [InlineData("active", true)]
    [InlineData("frozen", false)]
    [InlineData("unexpected", null)]
    public void MeasurementModeRequiresAnExplicitKnownValue(string? input, bool? expected) =>
        Assert.Equal(expected, CyberManager.UI.MainWindow.ParseServicesMeasurement(input));

    [Fact]
    public Task FrozenMeasurementLoadsTheSameTableWithoutPeriodicReads() => OnSta(() =>
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var source = new FakeServiceSource();
        var view = new ServicesView(source);
        view.ConfigureMeasurement(false);
        var window = new Window { Content = view, Width = 1000, Height = 600, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            window.Show();
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (view.SampleCount == 0 && DateTime.UtcNow < deadline) Pump(50);
            Assert.Single(((DataGrid)view.FindName("ServicesGrid")).Items.Cast<object>());
            Assert.False(view.SamplingActive); var count = source.Collections;
            Pump(2200); Assert.Equal(count, source.Collections);
        }
        finally { view.Shutdown(); window.Close(); }
    });
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task LabelsAndFiltersWorkInEveryShippedLanguage(AppTheme theme) => OnSta(() =>
    {
        var view = new ServicesView(new FakeServiceSource());
        ThemeManager.FillResources(view.Resources, theme, AccentTints.DefaultId);
        view.ShowForProcess(1234);
        Assert.Equal(Visibility.Visible, ((Button)view.FindName("ClearProcessButton")).Visibility);
        foreach (var language in Languages.All)
        {
            using var scope = Strings.UseLanguage(language);
            view.RefreshLocalization();
            view.Measure(new Size(880, 450)); view.Arrange(new Rect(0, 0, 880, 450)); view.UpdateLayout();
            var entry = new WindowsServiceEntry("CyberGems", "CyberGems Service", ServiceState.Running, 1234, true, 2, true, "CyberGems description");
            var row = new WindowsServiceRow(entry);
            Assert.Equal(Strings.T("ServicesState4"), row.StateLabel);
            Assert.Equal(Strings.T("ServicesDelayed"), row.StartLabel);
            Assert.True(row.Matches("description", 1, 1234));
            Assert.True(row.Matches(" CyberGems ", 1, 1234));
            Assert.False(row.Matches("", 2, null)); Assert.False(row.Matches("", 0, 123));
            Assert.True(row.Matches("1234", 0, null)); Assert.False(row.Matches("123", 0, null));
            var search = (TextBox)view.FindName("SearchBox"); search.Text = "CyberGems";
            view.FocusSearchBox(); Assert.Equal(search.Text, search.SelectedText);
            Assert.Equal(Visibility.Collapsed, ((TextBlock)view.FindName("SearchHint")).Visibility);
            search.Clear(); Assert.Equal(Visibility.Visible, ((TextBlock)view.FindName("SearchHint")).Visibility);
            Assert.False(row.Update(entry)); Assert.True(row.Update(entry with { State = ServiceState.Stopped, ProcessId = 0 }));
            Assert.Equal(string.Empty, row.ProcessId);
        }
        view.Shutdown();
    });
    private static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start(); Dispatcher.PushFrame(frame);
    }
    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() => { try { action(); completion.SetResult(); } catch (Exception error) { completion.SetException(error); } }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); return completion.Task.WaitAsync(TimeSpan.FromSeconds(45));
    }
}
