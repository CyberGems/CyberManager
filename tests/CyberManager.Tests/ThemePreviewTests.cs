using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CyberManager.Common.Settings;
using CyberManager.UI.Services;
using CyberManager.UI.Views;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ThemePreviewTests
{
    [Theory]
    [InlineData(AppTheme.CyberManager)]
    [InlineData(AppTheme.Gray)]
    [InlineData(AppTheme.Light)]
    public Task PreviewKeepsItsPaletteAndUsesTheChosenTint(AppTheme previewTheme) => Run(() =>
    {
        var preview = new Border();
        preview.SetResourceReference(Border.BackgroundProperty, "BgBrush");
        var palette = ThemeManager.Get(previewTheme);
        foreach (var tint in AccentTints.All)
        {
            SettingsView.FillPreview(preview, previewTheme, tint.Id);
            var expectedAccent = (Color)ColorConverter.ConvertFromString(AccentTints.ForFill(previewTheme, tint.Id).Fill);
            foreach (var surrounding in Enum.GetValues<AppTheme>())
            {
                ThemeManager.FillResources(preview.Resources, surrounding, AccentTints.DefaultId);
                Assert.Equal((Color)ColorConverter.ConvertFromString(palette.Bg),
                    Assert.IsType<SolidColorBrush>(preview.Background).Color);
                var grid = Assert.IsType<Grid>(preview.Child);
                var dots = grid.Children.OfType<System.Windows.Shapes.Ellipse>().ToArray();
                Assert.Equal(2, dots.Length);
                foreach (var dot in dots)
                    Assert.Equal(expectedAccent, Assert.IsType<SolidColorBrush>(dot.Fill).Color);
                var lines = Assert.IsType<StackPanel>(grid.Children[0]);
                Assert.Equal((Color)ColorConverter.ConvertFromString(palette.Text),
                    Assert.IsType<SolidColorBrush>(Assert.IsType<Border>(lines.Children[0]).Background).Color);
            }

            SettingsView.FillPreview(preview, previewTheme, tint.Id, 100);
            var gridAtFull = Assert.IsType<Grid>(preview.Child);
            var fullDot = (Color)Assert.IsType<SolidColorBrush>(
                gridAtFull.Children.OfType<System.Windows.Shapes.Ellipse>().First().Fill).Color;
            SettingsView.FillPreview(preview, previewTheme, tint.Id, 0);
            var gridAtSoft = Assert.IsType<Grid>(preview.Child);
            var softDot = (Color)Assert.IsType<SolidColorBrush>(
                gridAtSoft.Children.OfType<System.Windows.Shapes.Ellipse>().First().Fill).Color;
            Assert.Equal(
                ColorConverter.ConvertFromString(AccentTints.ForFill(previewTheme, tint.Id, 0).Fill),
                softDot);
            Assert.NotEqual(fullDot, softDot);
        }
    });

    private static Task Run(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { action(); completion.SetResult(); }
            catch (Exception exception) { completion.SetException(exception); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
