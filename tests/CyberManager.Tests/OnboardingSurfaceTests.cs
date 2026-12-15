using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using CyberManager.Common.Settings;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class OnboardingSurfaceTests
{
    [Theory]
    [InlineData(AppTheme.CyberManager, 1.25)]
    [InlineData(AppTheme.Gray, 1.25)]
    [InlineData(AppTheme.Light, 1.25)]
    [InlineData(AppTheme.CyberManager, 1.5)]
    [InlineData(AppTheme.Gray, 1.5)]
    [InlineData(AppTheme.Light, 1.5)]
    public Task SurfaceHasOneFrameAndTransparentCorners(AppTheme theme, double scale) => OnSta(() =>
    {
        var settings = new AppSettings { Theme = theme };
        var window = new OnboardingWindow(settings: settings, persist: false);
        try
        {
            ThemeManager.FillResources(window.Resources, theme, AccentTints.DefaultId);
            Assert.Null(WindowChrome.GetWindowChrome(window));
            var surface = Assert.IsType<Border>(window.Content);
            Assert.Equal(new Thickness(0), surface.Margin);
            Assert.Equal(new CornerRadius(16), surface.CornerRadius);
            Assert.Equal(new Thickness(1), surface.BorderThickness);
            Assert.Null(surface.Effect);
            for (var step = 0; step < 3; step++)
            {
                window.GoToStep(step);
                surface.Measure(new Size(590, double.PositiveInfinity));
                surface.Arrange(new Rect(new Point(), surface.DesiredSize));
                surface.UpdateLayout();
                var content = Assert.IsType<Grid>(surface.Child);
                var clip = Assert.IsType<RectangleGeometry>(content.Clip);
                Assert.Equal(15, clip.RadiusX);
                Assert.Equal(content.ActualWidth, clip.Rect.Width);
                Assert.Equal(content.ActualHeight, clip.Rect.Height);
                var width = (int)Math.Ceiling(surface.ActualWidth * scale);
                var height = (int)Math.Ceiling(surface.ActualHeight * scale);
                var bitmap = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                bitmap.Render(surface);
                var pixels = new byte[width * height * 4];
                bitmap.CopyPixels(pixels, width * 4, 0);
                // Check inside the child's former rectangular header band as well as
                // the extreme corners. A square band inset by one pixel must fail.
                foreach (var offset in new[] { new Point(0, 0), new Point(2, 2), new Point(6, 1), new Point(1, 6) })
                {
                    var dx = (int)Math.Round(offset.X * scale);
                    var dy = (int)Math.Round(offset.Y * scale);
                    foreach (var x in new[] { dx, width - 1 - dx })
                        foreach (var y in new[] { dy, height - 1 - dy })
                            Assert.Equal(0, pixels[(y * width + x) * 4 + 3]);
                }
                Assert.Equal(255, pixels[((height / 2) * width + width / 2) * 4 + 3]);
            }
        }
        finally { window.Close(); }
    });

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
