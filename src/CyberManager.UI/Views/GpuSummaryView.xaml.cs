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
    private sealed record AdapterRow(string Label, string Memory, string Percent, string Engine, string? Details, GridLength Used, GridLength Free);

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
        var adapters = _snapshot?.Adapters.Where(adapter => adapter.Hardware?.IsSoftware != true).ToArray() ?? [];
        var ready = !_paused && fresh && _snapshot!.Status == GpuMetricsStatus.Ready && adapters.Length > 0;
        StatusText.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
        StatusText.Text = Strings.T(_paused ? "GpuPaused" :
            _snapshot is null || (fresh && _snapshot.Status == GpuMetricsStatus.WarmingUp) ? "GpuWarmingUp" : "GpuUnavailable");
        AdapterRows.ItemsSource = ready ? adapters.Select((adapter, index) =>
        {
            var usage = adapter.Usage;
            var engine = usage?.BusiestEngine;
            var percent = usage?.Percent ?? 0;
            var label = Strings.T("GpuNumber", index);
            if (!string.IsNullOrWhiteSpace(adapter.Hardware?.Model)) label += $" · {adapter.Hardware.Model}";
            // DXGI reports memory for the logical adapter, not individual nodes of a linked adapter.
            var totalKnown = adapter.Hardware is not null && adapter.PhysicalAdapter == 0 &&
                adapters.Count(other => other.Adapter == adapter.Adapter) == 1;
            var memory = totalKnown || adapter.DedicatedVideoMemoryUsedBytes.HasValue
                ? Strings.T("GpuDedicatedVramUsage",
                    adapter.DedicatedVideoMemoryUsedBytes is { } used ? FormatMemory(used) : "—",
                    totalKnown ? FormatMemory(adapter.Hardware!.DedicatedVideoMemoryBytes) : "—")
                : Strings.T("GpuVramUnavailable");
            return new AdapterRow(label, memory, usage is null ? "—" : $"{percent:F1}%",
                usage is null ? Strings.T("GpuUnavailable") : engine?.Kind ?? "—",
                engine is null ? null : Strings.T("GpuEngineDetails", engine.Adapter, engine.PhysicalAdapter, engine.Engine),
                new GridLength(percent, GridUnitType.Star), new GridLength(100 - percent, GridUnitType.Star));
        }).ToArray() : [];
    }

    internal static string FormatMemory(ulong bytes)
    {
        // Binary capacity units preserve the adapter's reported bytes, including values above 4 GiB.
        if (bytes >= 1024UL * 1024 * 1024) return $"{bytes / (1024d * 1024 * 1024):0.##} GiB";
        if (bytes >= 1024UL * 1024) return $"{bytes / (1024d * 1024):0.##} MiB";
        return $"{bytes} B";
    }
}
