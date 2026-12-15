using System.Windows;
using System.Windows.Controls;

namespace CyberManager.UI.Services;

internal static class ResponsiveTitlebarNavigation
{
    internal static void Arrange(Grid titlebar, FrameworkElement branding, FrameworkElement navigation, FrameworkElement actions)
    {
        if (titlebar.ActualWidth <= 0) return;
        navigation.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var narrow = titlebar.ActualWidth < branding.DesiredSize.Width + navigation.DesiredSize.Width + actions.DesiredSize.Width + 16;
        var row = narrow ? 1 : 0;
        if (Grid.GetRow(navigation) == row) return;
        Grid.SetRow(navigation, row);
        Grid.SetColumn(navigation, narrow ? 0 : 1);
        Grid.SetColumnSpan(navigation, narrow ? 3 : 1);
        navigation.Margin = narrow ? new Thickness(0, 8, 0, 0) : new Thickness(0);
    }
}
