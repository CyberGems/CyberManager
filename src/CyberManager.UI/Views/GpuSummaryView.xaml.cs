using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.Core.Engine;

namespace CyberManager.UI.Views;

public partial class GpuSummaryView : UserControl
{
    private GpuTelemetrySnapshot? _snapshot;
    private bool _paused;
    private sealed record AdapterRow(string Label, string Percent, string Engine, string? Details, GridLength Used, GridLength Free);

    public GpuSummaryView()
    {
        InitializeComponent();
        RefreshLocalization();
    }

    public void UpdateMetrics(GpuTelemetrySnapshot? snapshot, bool paused = false)
    {
        _snapshot = snapshot;
        _paused = paused;
        RefreshLocalization();
    }

    public void RefreshLocalization()
    {
        var fresh = _snapshot is not null && Stopwatch.GetElapsedTime(_snapshot.Timestamp) <= TimeSpan.FromSeconds(3);
        var ready = !_paused && fresh && _snapshot!.Status == GpuMetricsStatus.Ready && _snapshot.Adapters.Count > 0;
        StatusText.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
        StatusText.Text = Strings.T(_paused ? "GpuPaused" :
            _snapshot is null || (fresh && _snapshot.Status == GpuMetricsStatus.WarmingUp) ? "GpuWarmingUp" : "GpuUnavailable");
        AdapterRows.ItemsSource = ready ? _snapshot!.Adapters.Select((adapter, index) =>
        {
            var usage = adapter.Usage;
            var engine = usage?.BusiestEngine;
            var percent = usage?.Percent ?? 0;
            return new AdapterRow(Strings.T("GpuNumber", index), usage is null ? "—" : $"{percent:F1}%",
                usage is null ? Strings.T("GpuUnavailable") : engine?.Kind ?? "—",
                engine is null ? null : Strings.T("GpuEngineDetails", engine.Adapter, engine.PhysicalAdapter, engine.Engine),
                new GridLength(percent, GridUnitType.Star), new GridLength(100 - percent, GridUnitType.Star));
        }).ToArray() : [];
    }
}
