using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CyberManager.Common.I18n;
using CyberManager.Common.Settings;
using CyberManager.UI.Dialogs;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class TrayPinTipWindowTests
{
    [Fact]
    public Task TrayPinTip_ShadowRendersInsideItsWindowBufferWithoutClipping() => OnSta(() =>
    {
        var tip = new TrayPinTipWindow(automatic: true, _ => { });
        try
        {
            ThemeManager.FillResources(tip.Resources, AppTheme.CyberManager, AccentTints.DefaultId);
            using (Strings.UseLanguage(Languages.English))
            {
                tip.RefreshLanguage();
            }

            var root = Assert.IsType<Grid>(tip.Content);
            root.Measure(new Size(420, 2000));
            root.Arrange(new Rect(0, 0, 420, root.DesiredSize.Height));
            root.UpdateLayout();

            var width = 420;
            var height = (int)Math.Ceiling(root.DesiredSize.Height);
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var pixels = new byte[width * height * 4];
            bitmap.CopyPixels(pixels, width * 4, 0);
            int Alpha(int x, int y) => pixels[(y * width + x) * 4 + 3];

            for (var x = 0; x < width; x++)
            {
                Assert.True(Alpha(x, 0) == 0, $"Shadow clipped at the top edge (x={x}).");
                Assert.True(Alpha(x, height - 1) == 0, $"Shadow clipped at the bottom edge (x={x}).");
            }
            for (var y = 0; y < height; y++)
            {
                Assert.True(Alpha(0, y) == 0, $"Shadow clipped at the left edge (y={y}).");
                Assert.True(Alpha(width - 1, y) == 0, $"Shadow clipped at the right edge (y={y}).");
            }

            var shadowVisible = false;
            for (var y = 0; y < height && !shadowVisible; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var inCard = x >= 20 && x < width - 20 && y >= 20 && y < height - 20;
                    if (!inCard && Alpha(x, y) > 0) { shadowVisible = true; break; }
                }
            }
            Assert.True(shadowVisible, "The tray pin tip shadow did not render.");
        }
        finally
        {
            tip.Close();
        }
    });

    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task TrayPinTip_PrimaryActionAndCheckedCheckboxUseWhiteInkOnDeepAccent(AppTheme theme) => OnSta(() =>
    {
        var tip = new TrayPinTipWindow(automatic: true, _ => { });
        try
        {
            ThemeManager.FillResources(tip.Resources, theme, AccentTints.DefaultId);
            var expectedFill = Assert.IsType<SolidColorBrush>(tip.Resources["AccentDeepBrush"]).Color;
            var expectedInk = Assert.IsType<SolidColorBrush>(tip.Resources["AccentDeepFgBrush"]).Color;
            Assert.Equal(Colors.White, expectedInk);

            var openSettingsBtn = Assert.IsType<Button>(tip.FindName("OpenSettingsBtn"));
            var dontShowCheck = Assert.IsType<CheckBox>(tip.FindName("DontShowCheck"));
            dontShowCheck.IsChecked = true;
            openSettingsBtn.ApplyTemplate();
            dontShowCheck.ApplyTemplate();

            Assert.Equal(expectedFill, Assert.IsType<SolidColorBrush>(openSettingsBtn.Background).Color);
            Assert.Equal(expectedFill, Assert.IsType<SolidColorBrush>(openSettingsBtn.BorderBrush).Color);
            Assert.Equal(expectedInk, Assert.IsType<SolidColorBrush>(openSettingsBtn.Foreground).Color);

            var checkBorder = Assert.IsType<Border>(dontShowCheck.Template.FindName("CheckBoxBorder", dontShowCheck));
            var checkMark = Assert.IsType<System.Windows.Shapes.Path>(dontShowCheck.Template.FindName("CheckMark", dontShowCheck));
            Assert.Equal(expectedFill, Assert.IsType<SolidColorBrush>(checkBorder.Background).Color);
            Assert.Equal(expectedFill, Assert.IsType<SolidColorBrush>(checkBorder.BorderBrush).Color);
            Assert.Equal(expectedInk, Assert.IsType<SolidColorBrush>(checkMark.Stroke).Color);
            Assert.Equal(Visibility.Visible, checkMark.Visibility);
        }
        finally
        {
            tip.Close();
        }
    });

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
