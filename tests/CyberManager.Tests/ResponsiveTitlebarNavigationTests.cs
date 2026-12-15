using System.Windows;
using System.Windows.Controls;
using CyberManager.UI.Services;
using Xunit;

namespace CyberManager.Tests;

[Collection(WpfDesktopSequential.Name)]
public class ResponsiveTitlebarNavigationTests
{
    private static readonly double[] Widths = [900, 1100, 900, 1400];
    [Fact]
    public Task NarrowTitlebarsKeepAllFourTabsAccessibleAndRestoreTheWideLayout()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); grid.ColumnDefinitions.Add(new()); grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
                grid.RowDefinitions.Add(new() { Height = GridLength.Auto }); grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
                var branding = new Border { Width = 250, Height = 40 };
                var navigation = new Border { Width = 420, Height = 40 };
                var actions = new Border { Width = 280, Height = 40 };
                Grid.SetColumn(navigation, 1); Grid.SetColumn(actions, 2);
                grid.Children.Add(branding); grid.Children.Add(navigation); grid.Children.Add(actions);
                foreach (var width in Widths)
                {
                    grid.Measure(new Size(width, 200)); grid.Arrange(new Rect(0, 0, width, 200));
                    ResponsiveTitlebarNavigation.Arrange(grid, branding, navigation, actions);
                    grid.Measure(new Size(width, 200)); grid.Arrange(new Rect(0, 0, width, 200));
                    Assert.Equal(width < 966 ? 1 : 0, Grid.GetRow(navigation));
                    var bounds = navigation.TransformToAncestor(grid).TransformBounds(new Rect(navigation.RenderSize));
                    Assert.InRange(bounds.Left, 0, width); Assert.InRange(bounds.Right, 0, width);
                    Assert.Equal(420, bounds.Width);
                }
                completion.SetResult();
            }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); return completion.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }
}
