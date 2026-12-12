using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ModalAttentionTests
{
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task AttentionDrawsTheThemeAccentWithoutMovingContentOrStacking(AppTheme theme) => OnSta(() =>
    {
        var window = CreateWindow();
        ThemeManager.FillResources(window.Resources, theme, AccentTints.DefaultId);
        var content = Assert.IsType<Border>(window.Content);
        window.Show();
        try
        {
            var bounds = content.RenderSize;
            ModalAttentionHelper.Trigger(window);
            window.UpdateLayout();
            var layer = AdornerLayer.GetAdornerLayer(content);
            var adorner = Assert.Single(layer.GetAdorners(content));
            Assert.False(adorner.IsHitTestVisible);
            Assert.False(adorner.Focusable);
            Assert.Equal(bounds, content.RenderSize);

            var bitmap = new RenderTargetBitmap((int)bounds.Width, (int)bounds.Height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(adorner);
            var pixel = new byte[4];
            bitmap.CopyPixels(new Int32Rect(2, (int)bounds.Height / 2, 1, 1), pixel, 4, 0);
            var accent = Assert.IsType<SolidColorBrush>(window.Resources["AccentBrush"]).Color;
            Assert.Equal(new byte[] { accent.B, accent.G, accent.R, accent.A }, pixel);

            ModalAttentionHelper.Trigger(window);
            Assert.Same(adorner, Assert.Single(layer.GetAdorners(content)));
            window.Close();
            Assert.Null(layer.GetAdorners(content));
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task ClickingABlockedOwnerHighlightsTheModalAndTheCueExpires() => OnSta(() =>
    {
        var owner = CreateWindow();
        var dialog = CreateWindow();
        ThemeManager.FillResources(dialog.Resources, AppTheme.CyberManager, AccentTints.DefaultId);
        owner.Show();
        dialog.Owner = owner;
        var content = Assert.IsType<Border>(dialog.Content);
        var highlighted = false;
        var expired = false;
        var remainedOpen = false;
        var timeout = new DispatcherTimer(DispatcherPriority.ContextIdle) { Interval = TimeSpan.FromSeconds(5) };
        timeout.Tick += (_, _) => { timeout.Stop(); dialog.Close(); };
        var finish = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        finish.Tick += (_, _) =>
        {
            expired = AdornerLayer.GetAdornerLayer(content).GetAdorners(content) is null;
            if (!expired) return;
            finish.Stop();
            dialog.Close();
        };
        dialog.Loaded += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(owner).Handle;
            SendMessage(hwnd, 0x0020, hwnd, new IntPtr((0x0201 << 16) | 0xfffe));
            // The native observer queues its callback at Normal priority. Inspect directly
            // after that callback, before the lower-priority expiry timer can run.
            dialog.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
            {
                highlighted = AdornerLayer.GetAdornerLayer(content).GetAdorners(content)?.Length == 1;
                remainedOpen = dialog.IsVisible;
                finish.Start();
                timeout.Start();
            }));
        };
        try
        {
            ModalBackdrop.ShowModal(dialog);
            Assert.True(highlighted);
            Assert.True(remainedOpen);
            Assert.True(expired);
        }
        finally
        {
            timeout.Stop();
            finish.Stop();
            dialog.Close();
            owner.Close();
        }
    });

    private static Window CreateWindow()
    {
        var window = new Window
        {
            Left = -10000, Top = -10000, Width = 240, Height = 160,
            ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            Content = new Border { Background = Brushes.Transparent, CornerRadius = new CornerRadius(12) }
        };
        CyberManagerWindowChrome.Apply(window, 12);
        return window;
    }

    private static Task OnSta(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception exception) { completion.SetException(exception); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
