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
        var column = narrow ? 0 : 1;
        var columnSpan = narrow ? 3 : 1;
        var margin = narrow ? new Thickness(0, 8, 0, 0) : new Thickness(0);
        // The tabs are always centered inside their current slot (column 1 when wide,
        // all three columns when stacked in row 1), never relying on the XAML default.
        var alignment = HorizontalAlignment.Center;

        if (Grid.GetRow(navigation) == row
            && Grid.GetColumn(navigation) == column
            && Grid.GetColumnSpan(navigation) == columnSpan
            && navigation.Margin == margin
            && navigation.HorizontalAlignment == alignment)
        {
            return;
        }

        Grid.SetRow(navigation, row);
        Grid.SetColumn(navigation, column);
        Grid.SetColumnSpan(navigation, columnSpan);
        navigation.Margin = margin;
        navigation.HorizontalAlignment = alignment;
    }
}
