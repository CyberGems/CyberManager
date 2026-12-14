using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class WindowCompositionPrototypeTests
{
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
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            Width = 400, Height = 300, ResizeMode = ResizeMode.CanResize,
            Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual, Content = content
        };
        try
        {
            ThemeManager.FillResources(window.Resources, theme, AccentTints.DefaultId);
            WindowCompositionPrototype.Apply(window, opaque);
            CyberManagerWindowChrome.Apply(window, 8);
            var chrome = WindowChrome.GetWindowChrome(window);
            var hwnd = new WindowInteropHelper(window).EnsureHandle();
            const int extendedStyle = -20;
            const long layered = 0x80000;
            var style = GetWindowLongPtr(hwnd, extendedStyle).ToInt64();
            Assert.Equal(!opaque, (style & layered) != 0);
            Assert.Same(content, window.Content);
            Assert.Equal(new CornerRadius(8), chrome.CornerRadius);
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
