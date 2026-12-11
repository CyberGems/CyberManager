using System.Windows;
using System.Windows.Controls;

namespace CyberManager.UI.Services;

internal static class ResponsiveMetricsToolbar
{
    internal static void Arrange(Grid toolbar, FrameworkElement search, FrameworkElement metrics, FrameworkElement actions)
    {
        if (toolbar.ActualWidth <= 0) return;
        var wide = toolbar.ActualWidth >= 240 + 540 + Math.Max(300, actions.DesiredSize.Width) + 24;
        Grid.SetColumnSpan(search, wide ? 1 : 2);
        Grid.SetRow(metrics, wide ? 0 : 1);
        Grid.SetColumn(metrics, wide ? 1 : 0);
        Grid.SetColumnSpan(metrics, wide ? 1 : 3);
        metrics.Width = wide ? 540 : double.NaN;
        metrics.Margin = wide ? new Thickness(10, 0, 0, 0) : new Thickness(0, 8, 0, 0);
    }
}
