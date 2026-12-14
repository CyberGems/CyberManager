using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CyberManager.Common.Models;
using CyberManager.Core.Engine;

namespace CyberManager.UI;

public partial class MainWindow
{
    // Retain the recorded A/B tool's explicit override; ordinary launches use the saved column preferences.
    private static readonly bool? GpuBenchmarkOverride = Environment.GetEnvironmentVariable("CYBERMANAGER_GPU_PROTOTYPE") switch
    { "1" => true, "0" => false, _ => null };
    private readonly DispatcherTimer _gpuTimer = new() { Interval = GpuMetricsCollector.SampleInterval };
    private GpuMetricsCollector? _gpuCollector;
    private GpuTelemetrySnapshot? _gpuSnapshot;
    private int _gpuInFlight;

    private static bool IsGpuColumn(DataGridColumn column) => column.SortMemberPath is "GpuPercent" or "GpuEngineFormatted";
    private bool GpuColumnsVisible => GpuPercentColumn.Visibility == Visibility.Visible || GpuEngineColumn.Visibility == Visibility.Visible;
    private bool ShouldSampleGpu => _isLoaded && !_isClosed && IsVisible &&
        WindowState != WindowState.Minimized && !_isCompactMode && !_detectionPaused &&
        ((CurrentTab == MainTab.Processes && GpuColumnsVisible) ||
         (CurrentTab == MainTab.Performance && PerformanceTabContent.IsGpuSummaryActive));

    private void InitializeGpuSampling()
    {
        _gpuTimer.Tick += (_, _) => _ = RefreshGpuAsync();
    }

    private void UpdateGpuSamplingState()
    {
        if (!_isLoaded || _isClosed) return;
        if (CurrentTab != MainTab.Performance || !ShouldSampleGpu) PerformanceTabContent.UpdateGpuMetrics(null, _detectionPaused);
        if (ShouldSampleGpu)
        {
            if (!_gpuTimer.IsEnabled) { _gpuTimer.Start(); _ = RefreshGpuAsync(); }
        }
        else
        {
            _gpuTimer.Stop();
            _gpuSnapshot = null;
            ApplyGpuToRows();
            _ = RefreshGpuAsync();
        }
    }

    private async Task RefreshGpuAsync()
    {
        if (Interlocked.Exchange(ref _gpuInFlight, 1) != 0) return;
        try
        {
            if (!ShouldSampleGpu)
            {
                if (_gpuCollector is null) return;
                var previous = _gpuCollector;
                _gpuCollector = null;
                await Task.Run(previous.Dispose);
                _gpuSnapshot = null;
                ApplyGpuToRows();
                return;
            }
            var includeAdapters = CurrentTab == MainTab.Performance;
            var identities = includeAdapters ? new Dictionary<int, DateTime>() : _all.Where(p => !p.IsTerminating && p.Pid > 0)
                .GroupBy(p => p.Pid).ToDictionary(g => g.Key, g => g.First().StartTime);
            _gpuCollector ??= new();
            var collector = _gpuCollector;
            var snapshot = await Task.Run(() => collector.Sample(identities, includeAdapters));
            if (_isClosed || !ShouldSampleGpu) return;
            if (includeAdapters != (CurrentTab == MainTab.Performance)) return;
            _gpuSnapshot = snapshot;
            if (CurrentTab == MainTab.Performance) PerformanceTabContent.UpdateGpuMetrics(snapshot);
            else
            {
                ApplyGpuToRows();
                if (_sortColumn is "GpuPercent" or "GpuEngineFormatted") ApplySortingAndFilter();
            }
        }
        catch (Exception exception)
        {
            Trace.TraceError("GPU sampling failed: {0}", exception);
            _gpuSnapshot = null;
            if (!_isClosed)
            {
                ApplyGpuToRows();
                PerformanceTabContent.UpdateGpuMetrics(new(GpuMetricsStatus.Unavailable, Stopwatch.GetTimestamp(), new Dictionary<int, GpuProcessMeasurement>()));
            }
        }
        finally
        {
            if (_isClosed || !ShouldSampleGpu)
            {
                var previous = _gpuCollector;
                _gpuCollector = null;
                if (previous is not null) await Task.Run(previous.Dispose);
            }
            Interlocked.Exchange(ref _gpuInFlight, 0);
        }
    }

    private void ApplyGpuToRows()
    {
        foreach (var process in _all) process.GpuUsage = _gpuSnapshot?.ForProcess(process);
        foreach (var row in _processList.Items)
            row.GpuUsage = row.IsGroupParent
                ? GpuUsage.Combine(row.Children.Select(child => _gpuSnapshot?.ForProcess(child)))
                : _gpuSnapshot?.ForProcess(row);
    }

    private void StopGpuSampling()
    {
        _gpuTimer.Stop();
        if (Volatile.Read(ref _gpuInFlight) == 0) { _gpuCollector?.Dispose(); _gpuCollector = null; }
    }
}
