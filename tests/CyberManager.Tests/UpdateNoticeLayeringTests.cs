using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using CyberManager.Common.Settings;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class UpdateNoticeLayeringTests
{
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr window);

    private static readonly bool[] BooleanCases = [false, true];

    public static IEnumerable<object[]> Cases => Enum.GetValues<AppTheme>().SelectMany(theme =>
        BooleanCases.SelectMany(pinned => BooleanCases.Select(open => new object[] { theme, pinned, open })));

    [Theory]
    [MemberData(nameof(Cases))]
    public Task NoticeStaysAboveAndUsableDuringModal(AppTheme theme, bool ownerTopmost, bool noticeAlreadyOpen) => OnSta(() =>
    {
        var owner = CreateWindow();
        owner.Topmost = ownerTopmost;
        owner.Show();
        var about = CreateWindow();
        about.Owner = owner;
        var notice = new UpdateNoticeWindow { Opacity = 0, ShowActivated = false };
        ThemeManager.FillResources(notice.Resources, theme, AccentTints.DefaultId);
        var current = UpdateService.GetCurrentVersion();
        notice.Render(new UpdateCheckResult(current, new Version(current.Major + 1, 0), "vNext", "https://example.invalid/release", null, null, null, null, true, "UpdateAvailable"), UpdatePhase.Available, default, false, null);
        if (noticeAlreadyOpen) notice.Show();
        about.Activated += (_, _) => notice.EnsureAboveAbout();
        about.Loaded += (_, _) => notice.EnsureAboveAbout();
        var above = false;
        var usable = false;
        var ownerBlocked = false;
        Exception? failure = null;
        about.Loaded += (_, _) => about.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            try
            {
                if (!noticeAlreadyOpen) notice.Show();
                notice.EnsureAboveAbout();
                var handle = new WindowInteropHelper(notice).Handle;
                usable = IsWindowEnabled(handle) && notice.IsEnabled;
                ownerBlocked = !IsWindowEnabled(new WindowInteropHelper(owner).Handle);
                for (var previous = GetWindow(new WindowInteropHelper(about).Handle, 3); previous != IntPtr.Zero; previous = GetWindow(previous, 3))
                {
                    if (previous == handle) { above = true; break; }
                }
            }
            catch (Exception ex) { failure = ex; }
            finally { about.Close(); }
        });
        try
        {
            about.ShowDialog();
            Assert.Null(failure);
            Assert.True(above, "The update notice must stay above About.");
            Assert.True(usable, "The update notice must remain interactive during About.");
            Assert.True(ownerBlocked, "About must keep its owner disabled.");
        }
        finally { notice.Close(); about.Close(); owner.Close(); }
    });

    private static Window CreateWindow() => new()
    {
        Left = -10000, Top = -10000, Width = 200, Height = 120,
        ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual
    };

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception ex) { completion.SetException(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}

