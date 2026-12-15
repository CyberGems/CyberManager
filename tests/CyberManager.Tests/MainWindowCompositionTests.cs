using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class MainWindowCompositionTests
{
    [Fact]
    public Task NativeCornersFollowPhysicalResizeAndWorkAreaRestore() => OnSta(() =>
    {
        var window = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = false, Background = Brushes.Gray,
            Width = 360, Height = 260, Left = -10000, Top = -10000,
            ShowActivated = false, ShowInTaskbar = false, ResizeMode = ResizeMode.CanResize,
            WindowStartupLocation = WindowStartupLocation.Manual
        };
        CyberManagerWindowChrome.Apply(window, 8);
        try
        {
            window.Show(); Drain();
            AssertNativeCorners(window, rounded: true);
            window.Width = 520; window.Height = 340; Drain();
            AssertNativeCorners(window, rounded: true);
            WorkAreaMaximize.Fill(window); Drain();
            AssertNativeCorners(window, rounded: false);
            WorkAreaMaximize.Restore(window); Drain();
            AssertNativeCorners(window, rounded: true);
            WorkAreaMaximize.Fill(window); Drain();
            var filledBounds = new Rect(window.Left, window.Top, window.Width, window.Height);
            WorkAreaMaximize.Restore(window, restoreBounds: false); Drain();
            Assert.False(WorkAreaMaximize.IsFilled(window));
            Assert.Equal(filledBounds, new Rect(window.Left, window.Top, window.Width, window.Height));
            AssertNativeCorners(window, rounded: true);
        }
        finally { window.Close(); }
    });

    private static void AssertNativeCorners(Window window, bool rounded)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        var region = CreateRectRgn(0, 0, 0, 0);
        try
        {
            var regionKind = GetWindowRgn(hwnd, region);
            if (!rounded)
            {
                Assert.Equal(0, regionKind);
                return;
            }
            if (regionKind == 0)
            {
                // Windows 11 owns native corners. Regions would disable its rounding.
                Assert.True(OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000));
                Assert.Equal(0, DwmGetWindowAttribute(hwnd, 33, out var preference, sizeof(int)));
                Assert.Equal(2, preference);
                return;
            }
            Assert.True(GetWindowRect(hwnd, out var nativeBounds));
            Assert.NotEqual(0, GetRgnBox(region, out var regionBounds));
            Assert.InRange(regionBounds.Right, nativeBounds.Right - nativeBounds.Left, nativeBounds.Right - nativeBounds.Left + 1);
            Assert.InRange(regionBounds.Bottom, nativeBounds.Bottom - nativeBounds.Top, nativeBounds.Bottom - nativeBounds.Top + 1);
            Assert.False(PtInRegion(region, 0, 0));
            Assert.True(PtInRegion(region, regionBounds.Right / 2, regionBounds.Bottom / 2));
        }
        finally { _ = DeleteObject(region); }
    }

    private static void Drain()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
    [DllImport("user32.dll")] private static extern int GetWindowRgn(IntPtr hwnd, IntPtr region);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")] private static extern int GetRgnBox(IntPtr region, out NativeRect rect);
    [DllImport("gdi32.dll")] private static extern bool PtInRegion(IntPtr region, int x, int y);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

    [Theory]
    [InlineData(AppTheme.CyberManager, false)]
    [InlineData(AppTheme.Gray, false)]
    [InlineData(AppTheme.Light, false)]
    [InlineData(AppTheme.CyberManager, true)]
    [InlineData(AppTheme.Gray, true)]
    [InlineData(AppTheme.Light, true)]
    public Task NativeCompositionChangesWithoutReplacingContentOrChrome(AppTheme theme, bool opaque) => OnSta(() =>
    {
        var content = new Border { CornerRadius = new CornerRadius(8) };
        var window = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = false,
            Width = 400, Height = 300, ResizeMode = ResizeMode.CanResize,
            Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Content = content
        };
        try
        {
            ThemeManager.FillResources(window.Resources, theme, AccentTints.DefaultId);
            window.SetResourceReference(Window.BackgroundProperty, "BgBrush");
            MainWindowComposition.Apply(window, opaque ? null : "0");
            CyberManagerWindowChrome.Apply(window, 8);
            var chrome = WindowChrome.GetWindowChrome(window);
            var hwnd = new WindowInteropHelper(window).EnsureHandle();
            const int extendedStyle = -20;
            const long layered = 0x80000;
            var style = GetWindowLongPtr(hwnd, extendedStyle).ToInt64();
            Assert.Equal(!opaque, (style & layered) != 0);
            Assert.Same(content, window.Content);
            var nativeCorners = opaque && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
            Assert.Equal(new CornerRadius(nativeCorners ? 0 : 8), chrome.CornerRadius);
            Assert.Equal(new Thickness(8, 0, 8, 8), chrome.ResizeBorderThickness);
            Assert.Equal(0, chrome.CaptionHeight);
            if (opaque)
            {
                Assert.Same(window.Resources["BgBrush"], window.Background);
                // Changing the theme must update even the pixels outside the rounded content.
                var alternate = theme == AppTheme.Light ? AppTheme.Gray : AppTheme.Light;
                ThemeManager.FillResources(window.Resources, alternate, AccentTints.DefaultId);
                Assert.Same(window.Resources["BgBrush"], window.Background);
                Assert.Equal(255, ((SolidColorBrush)window.Background).Color.A);
            }
            else Assert.Same(Brushes.Transparent, window.Background);
        }
        finally { window.Close(); }
    });

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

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
