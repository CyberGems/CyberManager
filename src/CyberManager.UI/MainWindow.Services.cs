using System.Globalization;
using System.Windows;
using CyberManager.Common.Models;
using CyberManager.UI.Services;

namespace CyberManager.UI;

public partial class MainWindow
{
    private bool _servicesMeasurementRequested;
    internal static bool? ParseServicesMeasurement(string? mode) => mode switch { "active" => true, "frozen" => false, _ => null };
    private void PrepareServicesMeasurement()
    {
        var mode = ParseServicesMeasurement(Environment.GetEnvironmentVariable("CYBERMANAGER_SERVICES_MEASURE"));
        _servicesMeasurementRequested = mode.HasValue && App.Settings.OnboardingCompleted;
        if (!_servicesMeasurementRequested) return;
        // Direct startup avoids warming the process-grid automation tree first.
        // Both cases show the same service rows; only periodic polling differs.
        CurrentTab = MainTab.Services;
        ServicesTabContent.ConfigureMeasurement(mode!.Value);
    }

    private void UpdateTitlebarNavigation() => ResponsiveTitlebarNavigation.Arrange(FullTitleBar, FullBrandingPanel, NavTabBarBorder, TitlebarActions);

    private void ProcessServices_Click(object sender, RoutedEventArgs e)
    {
        if (_contextMenuTarget?.Item is not { Pid: > 0 } process) return;
        NavigateToTab(MainTab.Services);
        ServicesTabContent.ShowForProcess(process.Pid);
    }
    private async void ShowServiceProcess(int pid)
    {
        NavigateToTab(MainTab.Processes);
        SetSystemFilterControls(false);
        SetHeavyFilterControls(false);
        App.Settings.CategoryFilter = ProcessCategoryFilter.All;
        SyncCategoryFilterRadio();
        SearchBox.Text = pid.ToString(CultureInfo.InvariantCulture);
        await RefreshAsync(cancellationToken: _lifetimeCts.Token);
        ApplySortingAndFilter();
        var group = _view.FirstOrDefault(process => process.IsGroupParent && process.Children.Any(child => child.Pid == pid));
        if (group != null) { _expandedGroups.Add(group.Name); ApplySortingAndFilter(); }
        var target = _view.FirstOrDefault(process => process.Pid == pid);
        if (target == null) return;
        SetSelectedProcess(target);
        ProcGrid.ScrollIntoView(target);
    }
}
