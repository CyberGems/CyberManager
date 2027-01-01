using System.Diagnostics;
using System.Windows;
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
    private ResourceAlertNotificationView? _alertView;
    private DispatcherTimer _alertDismiss = null!;
    private const double AlertEdgeMargin = 18;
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
            var messages = new List<ResourceAlertMessage>();
            if (cpu.Check(settings.CpuAlert && sample.CpuTotalPercent > settings.CpuLimit, now))
                messages.Add(new ResourceAlertMessage(
                    ResourceAlertKind.Cpu,
                    Strings.T("AlertCpu"),
                    $"{sample.CpuTotalPercent:F0}%",
                    Strings.T("AlertProcesses"),
                    () => OpenHeavyProcesses("CpuPercent")));
            if (ram.Check(settings.RamAlert && sample.MemoryLoadPercent > settings.RamLimit, now))
                messages.Add(new ResourceAlertMessage(
                    ResourceAlertKind.Ram,
                    Strings.T("AlertRam"),
                    $"{sample.MemoryLoadPercent:F0}%",
                    Strings.T("AlertProcesses"),
                    () => OpenHeavyProcesses("WorkingSetBytes")));
            ShowAlertMessages(messages);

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
                        {
                            var volume = string.Join(' ', new[] { drive.Root, drive.Label }
                                .Where(part => !string.IsNullOrWhiteSpace(part)));
                            messages.Add(new ResourceAlertMessage(
                                ResourceAlertKind.Disk,
                                Strings.T("AlertSpace"),
                                $"{volume} · {Strings.T("AlertFree", drive.Free / 1073741824d)}",
                                Strings.T("AlertOpenLocation"),
                                () => OpenVolume(drive.Id)));
                        }
                    }
                    else _lowVolumes.Remove(drive.Id);
                }
                ShowAlertMessages(messages);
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

    /// <summary>
    /// Compatibility entry point used by the screenshot harness: turns the legacy
    /// "Title · value\nDetail" caption shape into the same structured cards as live alerts.
    /// </summary>
    private void ShowResourceAlerts(List<(string Caption, Action Open)> messages)
    {
        if (messages.Count == 0) return;
        ShowAlertMessages(messages
            .Select(message => ResourceAlertMessage.FromCaption(message.Caption, message.Open))
            .ToList());
    }

    private void ShowAlertMessages(List<ResourceAlertMessage> messages)
    {
        if (messages.Count == 0) return;
        EnsureAlertWindow();
        if (_alertWindow is null || _alertView is null) return;
        _alertView.RefreshLocalization();
        foreach (var message in messages)
        {
            var card = _alertView.AddAlert(message);
            card.Invoked += (_, _) =>
            {
                _alertWindow?.Close();
                message.Open();
            };
        }
        _alertDismiss.Stop();
        if (!_alertWindow.IsMouseOver) _alertDismiss.Start();
    }

    private void EnsureAlertWindow()
    {
        if (_alertWindow is not null) return;

        var view = new ResourceAlertNotificationView
        {
            MaxListHeight = Math.Max(120, SystemParameters.WorkArea.Height / 2 - 96)
        };
        var window = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = System.Windows.Media.Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            ShowActivated = false,
            ShowInTaskbar = false,
            Topmost = true,
            Width = 412,
            MaxHeight = SystemParameters.WorkArea.Height / 2,
            SizeToContent = SizeToContent.Height,
            Content = view,
            Title = Strings.T("ResourceAlerts")
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        view.DismissRequested += (_, _) => window.Close();
        timer.Tick += (_, _) => window.Close();
        window.Closed += (_, _) =>
        {
            timer.Stop();
            _alertWindow = null;
            _alertView = null;
        };
        window.MouseEnter += (_, _) => timer.Stop();
        window.MouseLeave += (_, _) => timer.Start();
        window.SizeChanged += (_, _) =>
        {
            // The view keeps ShadowMargin around the card for its drop shadow; compensate
            // so the visible card itself sits AlertEdgeMargin from the work-area corner.
            window.Left = SystemParameters.WorkArea.Right - window.ActualWidth - AlertEdgeMargin
                + ResourceAlertNotificationView.ShadowMargin;
            window.Top = SystemParameters.WorkArea.Bottom - window.ActualHeight - AlertEdgeMargin
                + ResourceAlertNotificationView.ShadowMargin;
        };
        _alertWindow = window;
        _alertView = view;
        _alertDismiss = timer;
        window.Show();
        window.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
    }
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
