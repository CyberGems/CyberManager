using System.Windows.Controls;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Common.Models;
using CyberManager.UI.Services;
using CyberManager.UI.Views;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// The startup list reads the registry in a background task, shows progress until the first
/// result lands and keeps the tab usable when a read fails or another request arrives mid-load.
/// These tests drive the real view with an injected collector, so the threading and status
/// behaviour is verified instead of only grepping for <c>Task.Run</c>.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class StartupLoadingTests
{
    private static readonly StartupAppInfo[] Entries =
    [
        Entry("Alpha", true),
        Entry("Beta", false),
    ];

    private static StartupAppInfo Entry(string name, bool enabled) =>
        new(name, "CyberGems", @"C:\CyberGems Samples\" + name + ".exe",
            StartupEntrySource.RegistryUser, enabled, "Run", name);

    [Fact]
    public Task ActivateCollectsOffTheUiThreadAndAppliesEntries() => OnSta(() =>
    {
        var uiThread = Environment.CurrentManagedThreadId;
        var collectThread = 0;
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var view = new StartupView(new StartupFileActions(),
            collect: () =>
            {
                collectThread = Environment.CurrentManagedThreadId;
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(5));
                return Entries;
            },
            getLastRemoval: () => null);

        try
        {
            view.Activate();

            Assert.True(entered.Wait(TimeSpan.FromSeconds(5)), "The collector never started.");
            Assert.NotEqual(uiThread, collectThread);
            Assert.Equal(Strings.T("StartupLoading"), StatusText(view));
            Assert.Empty(Grid(view).Items.Cast<object>());
        }
        finally
        {
            release.Set();
        }

        WpfTestFocus.WaitUntil(() => Grid(view).Items.Count == Entries.Length, "startup rows to load");
        Assert.Equal(string.Empty, StatusText(view));
        Assert.Equal(Strings.T("StartupCount", Entries.Length), ((TextBlock)view.FindName("CountText")).Text);
    });

    [Fact]
    public Task FailedLoadShowsErrorAndAllowsARetry() => OnSta(() =>
    {
        var attempts = 0;
        var shouldFail = true;
        var view = new StartupView(new StartupFileActions(),
            collect: () =>
            {
                Interlocked.Increment(ref attempts);
                if (Volatile.Read(ref shouldFail))
                    throw new InvalidOperationException("CyberGems test collector failure");
                return Entries;
            },
            getLastRemoval: () => null);

        view.Activate();
        WpfTestFocus.WaitUntil(() => Volatile.Read(ref attempts) == 1 && StatusText(view) == Strings.T("StartupLoadFailed"),
            "the startup load failure status");
        Assert.Empty(Grid(view).Items.Cast<object>());

        Volatile.Write(ref shouldFail, false);
        view.Activate();
        WpfTestFocus.WaitUntil(() => Volatile.Read(ref attempts) == 2 && Grid(view).Items.Count == Entries.Length &&
                                     StatusText(view) == string.Empty,
            "the startup reload after a failure");
    });

    [Fact]
    public Task RequestsDuringAnActiveLoadCoalesceIntoOneFollowUpPass() => OnSta(() =>
    {
        var calls = 0;
        var active = 0;
        var maxActive = 0;
        using var firstEntered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var view = new StartupView(new StartupFileActions(),
            collect: () =>
            {
                var call = Interlocked.Increment(ref calls);
                var current = Interlocked.Increment(ref active);
                maxActive = Math.Max(maxActive, current);
                try
                {
                    if (call == 1)
                    {
                        firstEntered.Set();
                        release.Wait(TimeSpan.FromSeconds(5));
                        return [Entries[0]];
                    }
                    return Entries;
                }
                finally
                {
                    Interlocked.Decrement(ref active);
                }
            },
            getLastRemoval: () => null);

        try
        {
            view.Activate();
            Assert.True(firstEntered.Wait(TimeSpan.FromSeconds(5)), "The first collection never started.");
            view.Activate();
        }
        finally
        {
            release.Set();
        }

        WpfTestFocus.WaitUntil(() => Volatile.Read(ref calls) == 2 && Grid(view).Items.Count == Entries.Length,
            "the coalesced reload pass");
        Assert.Equal(1, maxActive);
    });

    private static DataGrid Grid(StartupView view) => (DataGrid)view.FindName("StartupGrid");
    private static string StatusText(StartupView view) => ((TextBlock)view.FindName("StatusText")).Text;

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            try { action(); completion.SetResult(); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
