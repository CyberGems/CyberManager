using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using CyberManager.Common.I18n;
using CyberManager.Core.Engine;

namespace CyberManager.UI.Views;

public partial class GpuSummaryView : UserControl
{
    private GpuTelemetrySnapshot? _snapshot;
    private bool _paused;
    private readonly ObservableCollection<AdapterRow> _rows = [];

    public GpuSummaryView()
    {
        InitializeComponent();
        AdapterRows.ItemsSource = _rows;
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

        if (!ready)
        {
            if (_rows.Count > 0) _rows.Clear();
            return;
        }

        var sameAdapters = _rows.Count == adapters.Length;
        for (var index = 0; sameAdapters && index < adapters.Length; index++)
        {
            sameAdapters = _rows[index].Key == AdapterKey(adapters[index]);
        }

        if (!sameAdapters)
        {
            _rows.Clear();
            foreach (var adapter in adapters)
                _rows.Add(new AdapterRow(AdapterKey(adapter)));
        }

        for (var index = 0; index < adapters.Length; index++)
        {
            var adapter = adapters[index];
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

            _rows[index].Update(
                label,
                memory,
                usage is null ? "—" : $"{percent:F1}%",
                usage is null ? Strings.T("GpuUnavailable") : engine?.Kind ?? "—",
                engine is null ? null : Strings.T("GpuEngineDetails", engine.Adapter, engine.PhysicalAdapter, engine.Engine),
                percent);
        }
    }

    private static string AdapterKey(GpuAdapterMeasurement adapter) =>
        $"{adapter.Adapter}|{adapter.PhysicalAdapter}";

    internal static string FormatMemory(ulong bytes)
    {
        // Binary capacity units preserve the adapter's reported bytes, including values above 4 GiB.
        if (bytes >= 1024UL * 1024 * 1024) return $"{bytes / (1024d * 1024 * 1024):0.##} GiB";
        if (bytes >= 1024UL * 1024) return $"{bytes / (1024d * 1024):0.##} MiB";
        return $"{bytes} B";
    }

    private sealed class AdapterRow : INotifyPropertyChanged
    {
        private string _label = "";
        private string _memory = "";
        private string _percent = "";
        private string _engine = "";
        private string? _details;
        private GridLength _used;
        private GridLength _free;

        public AdapterRow(string key) => Key = key;

        public string Key { get; }

        public string Label { get => _label; private set => Set(ref _label, value); }
        public string Memory { get => _memory; private set => Set(ref _memory, value); }
        public string Percent { get => _percent; private set => Set(ref _percent, value); }
        public string Engine { get => _engine; private set => Set(ref _engine, value); }
        public string? Details { get => _details; private set => Set(ref _details, value); }
        public GridLength Used { get => _used; private set => Set(ref _used, value); }
        public GridLength Free { get => _free; private set => Set(ref _free, value); }

        public void Update(string label, string memory, string percent, string engine, string? details, double usagePercent)
        {
            Label = label;
            Memory = memory;
            Percent = percent;
            Engine = engine;
            Details = details;
            Used = new GridLength(usagePercent, GridUnitType.Star);
            Free = new GridLength(100 - usagePercent, GridUnitType.Star);
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
