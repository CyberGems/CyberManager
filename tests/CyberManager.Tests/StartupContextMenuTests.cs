using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.UI.Services;
using CyberManager.UI.Views;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class StartupContextMenuTests
{
    private static StartupAppInfo Entry(string name, bool enabled, bool missing = false) =>
        new(name, "CyberGems", @"C:\CyberGems Samples\app.exe", StartupEntrySource.RegistryUser, enabled, "Run", Guid.NewGuid().ToString("N"))
        { MissingTargetPath = missing ? @"C:\CyberGems Samples\missing.exe" : null };

    [Fact]
    public Task CommandsFollowTheClickedEntryAndRecheckFilesBeforeOpeningThem() => OnSta(() =>
    {
        var actions = new FakeFileActions();
        var view = new StartupView(actions);
        view.ApplyEntries([Entry("CyberGems Alpha", true), Entry("CyberGems Beta", false), Entry("CyberGems Missing", true, true)]);
        var grid = (DataGrid)view.FindName("StartupGrid");
        var rows = grid.Items.Cast<StartupRowViewModel>().ToArray();
        MenuItem Item(string name) => (MenuItem)view.FindName(name);
        Assert.False(view.PrepareContextMenu(null));
        Assert.True(view.PrepareContextMenu(rows[0]));
        Assert.Equal(Strings.T("StartupActionDisable"), Item("ContextToggleItem").Header);
        Assert.True(view.PrepareContextMenu(rows[1]));
        Assert.Same(rows[1], grid.SelectedItem);
        Assert.Equal(Strings.T("StartupActionEnable"), Item("ContextToggleItem").Header);
        Assert.False(Item("ContextUndoItem").IsEnabled);
        Assert.Equal(Visibility.Collapsed, Item("ContextRemoveItem").Visibility);
        Wait(view.RefreshContextTargetAsync());
        Assert.True(Item("ContextLocationItem").IsEnabled); Assert.True(Item("ContextPropertiesItem").IsEnabled);
        Wait(view.RunFileActionAsync(properties: false)); Assert.Equal("CyberGems Beta.exe", System.IO.Path.GetFileName(actions.Opened));
        Wait(view.RunFileActionAsync(properties: true)); Assert.Equal(actions.Opened, actions.Properties);
        Item("ContextSearchItem").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Equal("CyberGems Beta", actions.Searched);

        // A file may disappear after the menu was opened. Neither external command may use the stale path.
        actions.Available = false; actions.Opened = actions.Properties = null;
        Wait(view.RunFileActionAsync(properties: false)); Wait(view.RunFileActionAsync(properties: true));
        Assert.Null(actions.Opened); Assert.Null(actions.Properties);
        Assert.False(Item("ContextLocationItem").IsEnabled);
        Assert.Equal(Strings.T("StartupFileUnavailable"), ((TextBlock)view.FindName("StatusText")).Text);
        Assert.True(view.PrepareContextMenu(rows[2]));
        Wait(view.RefreshContextTargetAsync());
        Assert.True(Item("ContextSearchItem").IsEnabled); Assert.Equal(Visibility.Visible, Item("ContextRemoveItem").Visibility);
        Assert.False(Item("ContextPropertiesItem").IsEnabled);
        Assert.True(Item("ContextCopyPathItem").IsEnabled);
        Assert.True(Item("ContextCopyCommandItem").IsEnabled);
        actions.Fail = true;
        Item("ContextSearchItem").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Contains("CyberGems test failure", ((TextBlock)view.FindName("StatusText")).Text, StringComparison.Ordinal);
        Assert.False(view.PrepareContextMenu(new StartupRowViewModel(Entry("Not in this view", true), "", "", "")));
    });

    [Fact]
    public Task ASlowProbeCannotEnableFileCommandsForAnotherRow() => OnSta(() =>
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var actions = new FakeFileActions { Resolve = _ => { entered.TrySetResult(); return release.Task.GetAwaiter().GetResult(); } };
        var view = new StartupView(actions);
        view.ApplyEntries([Entry("CyberGems Alpha", true), Entry("CyberGems Beta", true)]);
        var rows = ((DataGrid)view.FindName("StartupGrid")).Items.Cast<StartupRowViewModel>().ToArray();
        Assert.True(view.PrepareContextMenu(rows[0]));
        var pending = view.RefreshContextTargetAsync();
        try
        {
            Wait(entered.Task);
            Assert.True(view.PrepareContextMenu(rows[1]));
        }
        finally { release.TrySetResult(@"C:\CyberGems Samples\Alpha.exe"); }
        Wait(pending);
        Assert.False(((MenuItem)view.FindName("ContextLocationItem")).IsEnabled);
        actions.Resolve = null;
        Wait(view.RefreshContextTargetAsync());
        Assert.True(((MenuItem)view.FindName("ContextLocationItem")).IsEnabled);
        Wait(view.RunFileActionAsync(properties: false));
        Assert.Equal("CyberGems Beta.exe", System.IO.Path.GetFileName(actions.Opened));
    });

    [Fact]
    public void TargetResolutionDoesNotExecuteCommandsAndSearchNamesRemainData()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            var entry = Entry("CyberGems", true) with { Command = $"\"{path}\" --startup & ignored" };
            var actions = new StartupFileActions();
            Assert.Equal(System.IO.Path.GetFullPath(path), actions.ResolveTarget(entry));
            Assert.Null(actions.ResolveTarget(entry with { Command = "unresolved.exe --startup" }));
            Assert.Null(actions.ResolveTarget(entry with { Command = "shell:AppsFolder" }));
            System.IO.File.Delete(path);
            Assert.Null(actions.ResolveTarget(entry));
            var name = "CyberGems & + ? # ü";
            Assert.Equal("https://www.google.com/search?q=" + Uri.EscapeDataString(name), StartupFileActions.BuildSearchUrl(name));
        }
        finally { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
    }

    [Fact]
    public void CopyTextKeepsArgumentsOnlyInTheCommandAndSupportsMissingTargets()
    {
        var entry = Entry("CyberGems Missing", true, true) with { Command = "\"C:\\CyberGems Samples\\missing.exe\" --startup --name \"CyberGems\"" };
        Assert.Equal(@"C:\CyberGems Samples\missing.exe", StartupView.GetCopyText(entry, false));
        Assert.Equal(entry.Command, StartupView.GetCopyText(entry, true));
        Assert.Null(StartupView.GetCopyText(entry with { Command = "shell:AppsFolder" }, false));
        Assert.Null(StartupView.GetCopyText(entry with { Command = " " }, true));
    }

    private sealed class FakeFileActions : IStartupFileActions
    {
        public bool Available = true, Fail;
        public string? Opened, Properties, Searched;
        public Func<StartupAppInfo, string?>? Resolve;
        public string? ResolveTarget(StartupAppInfo entry) => Resolve != null ? Resolve(entry) : Available && entry.MissingTargetPath == null ? @"C:\CyberGems Samples\" + entry.Name + ".exe" : null;
        public void OpenLocation(string path) => Opened = path;
        public void ShowProperties(string path, IntPtr owner) => Properties = path;
        public void SearchOnline(string name) { if (Fail) throw new InvalidOperationException("CyberGems test failure"); Searched = name; }
    }

    private static void Wait(Task task)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!task.IsCompleted && DateTime.UtcNow < deadline)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start(); Dispatcher.PushFrame(frame);
        }
        Assert.True(task.IsCompleted, "The background file probe did not complete.");
        task.GetAwaiter().GetResult();
    }
    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            try { action(); completion.SetResult(); } catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
