using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using CyberManager.Common.I18n;
using CyberManager.Core.Engine;
using CyberManager.UI.Controls;

namespace CyberManager.UI;

public partial class MainWindow
{
    private readonly DispatcherTimer _alertTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly HashSet<string> _lowVolumes = new();
    private Window? _alertWindow;
    private bool _readingDrives;

    private void StartResourceAlerts()
    {
        var metrics = new SystemMetricsCollector();
        var cpu = new AlertEpisode();
        var ram = new AlertEpisode();
        long nextScan = 0;
        _alertTimer.Tick += async (_, _) =>
        {
            var settings = App.Settings;
            var now = Environment.TickCount64;
            var sample = settings.CpuAlert || settings.RamAlert ? metrics.Sample() : new SystemMetricsSnapshot();
            var messages = new List<(string Caption, Action Open)>();
            if (cpu.Check(settings.CpuAlert && sample.CpuTotalPercent > settings.CpuLimit, now))
                messages.Add(($"{Strings.T("AlertCpu")} · {sample.CpuTotalPercent:F0}%\n{Strings.T("AlertProcesses")}",
                    () => OpenHeavyProcesses("CpuPercent")));
            if (ram.Check(settings.RamAlert && sample.MemoryLoadPercent > settings.RamLimit, now))
                messages.Add(($"{Strings.T("AlertRam")} · {sample.MemoryLoadPercent:F0}%\n{Strings.T("AlertProcesses")}",
                    () => OpenHeavyProcesses("WorkingSetBytes")));
            ShowResourceAlerts(messages);

            if (_readingDrives || now < nextScan) return;
            nextScan = now + 30000;
            _readingDrives = true;
            try
            {
                var drives = await Task.Run(ResourceDrive.Read);
                if (_isClosed) return;
                var limits = ResourceDrive.Limits(drives);
                messages.Clear();
                foreach (var drive in drives)
                {
                    if (limits.TryGetValue(drive.Id, out var limit) && limit.IsLow(drive.Free, drive.Total))
                    {
                        if (_lowVolumes.Add(drive.Id))
                            messages.Add(($"{Strings.T("AlertSpace")} · {drive.Root} {drive.Label}\n" +
                                Strings.T("AlertFree", drive.Free / 1073741824d), () => OpenVolume(drive.Id)));
                    }
                    else _lowVolumes.Remove(drive.Id);
                }
                ShowResourceAlerts(messages);
            }
            finally { _readingDrives = false; }
        };
        _alertTimer.Start();
    }

    private static void OpenVolume(string id)
    {
        var drive = ResourceDrive.Read().Find(d => d.Id == id);
        if (drive != null)
            Process.Start(new ProcessStartInfo("explorer.exe", drive.Root) { UseShellExecute = true });
    }

    private void OpenHeavyProcesses(string column)
    {
        ShowFromTray();
        NavigateToTab(MainTab.Processes);
        ClearSearchState();
        _sortColumn = column;
        _sortDirection = System.ComponentModel.ListSortDirection.Descending;
        foreach (var col in ProcGrid.Columns.Concat(CompactView.ProcessGrid.Columns))
            col.SortDirection = DiskHeaderMenu.ColumnShowsSort(col, column) ? _sortDirection : null;
        ApplySortingAndFilter();
    }

    private void ShowResourceAlerts(List<(string Caption, Action Open)> messages)
    {
        if (messages.Count == 0) return;
        if (_alertWindow == null)
        {
            var panel = new StackPanel();
            var frame = new Border { Child = new ScrollViewer { Content = panel,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                CornerRadius = new CornerRadius(14), Padding = new Thickness(12), BorderThickness = new Thickness(1) };
            frame.SetResourceReference(BackgroundProperty, "CardBrush");
            frame.SetResourceReference(BorderBrushProperty, "AccentBrush");
            var dismiss = new Button { Content = "×", Width = 30, Height = 30,
                HorizontalAlignment = HorizontalAlignment.Right };
            dismiss.SetResourceReference(StyleProperty, "SearchHistoryPanelItemStyle");
            System.Windows.Automation.AutomationProperties.SetName(dismiss, Strings.T("Close"));
            var title = new TextBlock { Text = "CyberManager", FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            title.SetResourceReference(ForegroundProperty, "AccentBrush");
            var header = new DockPanel();
            DockPanel.SetDock(dismiss, Dock.Right);
            header.Children.Add(dismiss);
            header.Children.Add(title);
            panel.Children.Add(header);
            var window = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = System.Windows.Media.Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize, ShowActivated = false, ShowInTaskbar = false, Topmost = true,
                Width = 370, MaxHeight = SystemParameters.WorkArea.Height / 2, SizeToContent = SizeToContent.Height,
                Content = frame, Title = Strings.T("ResourceAlerts")
            };
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            dismiss.Click += (_, _) => window.Close();
            timer.Tick += (_, _) => window.Close();
            window.Closed += (_, _) => { timer.Stop(); _alertWindow = null; };
            window.MouseEnter += (_, _) => timer.Stop();
            window.MouseLeave += (_, _) => timer.Start();
            window.SizeChanged += (_, _) =>
            {
                window.Left = SystemParameters.WorkArea.Right - window.ActualWidth - 18;
                window.Top = SystemParameters.WorkArea.Bottom - window.ActualHeight - 18;
            };
            _alertWindow = window;
            _alertPanel = panel;
            _alertDismiss = timer;
            window.Show();
            window.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        }
        foreach (var message in messages)
        {
            var button = new Button { Content = message.Caption, HorizontalContentAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 2, 0, 2), Padding = new Thickness(12, 8, 12, 8) };
            button.SetResourceReference(StyleProperty, "SearchHistoryPanelItemStyle");
            button.MinHeight = 52;
            button.SetResourceReference(ForegroundProperty, "TextBrush");
            button.Click += (_, _) =>
            {
                _alertWindow?.Close();
                message.Open();
            };
            _alertPanel.Children.Add(button);
        }
        _alertDismiss.Stop();
        if (!_alertWindow.IsMouseOver) _alertDismiss.Start();
    }

    private StackPanel _alertPanel = null!;
    private DispatcherTimer _alertDismiss = null!;
}

internal sealed class AlertEpisode
{
    private long? _since;
    private long _last;
    private bool _sent;

    internal bool Check(bool high, long now)
    {
        if (!high || now - _last > 15000)
        {
            _since = null;
            _sent = false;
        }
        _last = now;
        if (!high) return false;
        _since ??= now;
        if (_sent || now - _since < 60000) return false;
        _sent = true;
        return true;
    }
}
