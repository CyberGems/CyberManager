using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Exercises the guard against a real window: the style probe and the z-order call are the
/// parts the policy tests cannot cover. The decision rule itself lives in
/// <see cref="ForeignCoverPolicyTests"/>.
/// </summary>
[Collection(WpfDesktopSequential.Name)]
public class TopmostGuardTests
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    private static readonly IntPtr NotTopmost = new IntPtr(-2);

    [Fact]
    public Task Ensure_ReappliesTheBandAfterTheStyleWasLost() => OnSta(() =>
    {
        using var fixture = new GuardedWindow();
        var hwnd = fixture.Handle;

        Assert.True(HasTopmost(hwnd), "a pinned window starts inside the topmost band");

        // HWND_NOTOPMOST is how a window really leaves the band. Editing WS_EX_TOPMOST
        // directly is ignored by the shell, which is why the guard also uses this call.
        SetWindowPos(hwnd, NotTopmost, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        Assert.False(HasTopmost(hwnd), "the probe really removed the band");

        fixture.Guard.Ensure("test");

        Assert.True(HasTopmost(hwnd), "Ensure restores a lost topmost band");
    });

    [Fact]
    public Task Ensure_LeavesAHealthyWindowAlone() => OnSta(() =>
    {
        using var fixture = new GuardedWindow();
        var hwnd = fixture.Handle;

        // Nothing covers an offscreen window, so a healthy check must be a no-op. If it
        // reordered anyway, the guard would climb over other topmost surfaces in real use.
        fixture.Guard.Ensure("test");
        fixture.Guard.Ensure("test");

        Assert.True(HasTopmost(hwnd), "a healthy pinned window keeps its band");
    });

    [Fact]
    public Task Ensure_DoesNotFightAnUnpinnedWindow() => OnSta(() =>
    {
        using var fixture = new GuardedWindow(topmost: false);
        var hwnd = fixture.Handle;

        fixture.Guard.Ensure("test");

        Assert.False(HasTopmost(hwnd), "the guard must not pin a window the user left unpinned");
    });

    private static bool HasTopmost(IntPtr hwnd) =>
        (GetWindowLong(hwnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;

    private sealed class GuardedWindow : IDisposable
    {
        private readonly Window _window;

        public GuardedWindow(bool topmost = true)
        {
            _window = new Window
            {
                Left = -10000,
                Top = -10000,
                Width = 200,
                Height = 120,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = topmost,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            _window.Show();

            var helper = new WindowInteropHelper(_window);
            Handle = helper.Handle;
            Guard = new TopmostGuard(_window);
        }

        public IntPtr Handle { get; }
        public TopmostGuard Guard { get; }

        public void Dispose()
        {
            Guard.Detach();
            _window.Close();
        }
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action();
                completion.SetResult();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
