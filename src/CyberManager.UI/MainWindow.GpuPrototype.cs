using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CyberManager.Common.Models;
using CyberManager.Core.Engine;

namespace CyberManager.UI;

public partial class MainWindow
{
    private static readonly bool GpuPrototypeEnabled = Environment.GetEnvironmentVariable("CYBERMANAGER_GPU_PROTOTYPE") == "1";
    private readonly DispatcherTimer _gpuTimer = new() { Interval = GpuMetricsCollector.SampleInterval };
    private GpuMetricsCollector? _gpuCollector;
    private GpuTelemetrySnapshot? _gpuSnapshot;
    private int _gpuInFlight;

    private static bool IsGpuColumn(DataGridColumn column) => column.SortMemberPath is "GpuPercent" or "GpuEngineFormatted";
    private bool ShouldSampleGpu => GpuPrototypeEnabled && _isLoaded && !_isClosed && IsVisible &&
        WindowState != WindowState.Minimized && CurrentTab == MainTab.Processes && !_isCompactMode && !_detectionPaused &&
        (GpuPercentColumn.Visibility == Visibility.Visible || GpuEngineColumn.Visibility == Visibility.Visible);

    private void InitializeGpuPrototype()
    {
        if (!GpuPrototypeEnabled) return;
        _gpuTimer.Tick += (_, _) => _ = RefreshGpuPrototypeAsync();
        _gpuTimer.Start();
    }

    private async Task RefreshGpuPrototypeAsync()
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
            var identities = _all.Where(p => !p.IsTerminating && p.Pid > 0)
                .GroupBy(p => p.Pid).ToDictionary(g => g.Key, g => g.First().StartTime);
            _gpuCollector ??= new();
            var collector = _gpuCollector;
            var snapshot = await Task.Run(() => collector.Sample(identities));
            if (_isClosed || !ShouldSampleGpu) return;
            _gpuSnapshot = snapshot;
            ApplyGpuToRows();
            if (_sortColumn is "GpuPercent" or "GpuEngineFormatted") ApplySortingAndFilter();
        }
        catch (Exception exception)
        {
            Trace.TraceError("GPU prototype sampling failed: {0}", exception);
            _gpuSnapshot = null;
            if (!_isClosed) ApplyGpuToRows();
        }
        finally
        {
            if (_isClosed) { _gpuCollector?.Dispose(); _gpuCollector = null; }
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

    private void StopGpuPrototype()
    {
        _gpuTimer.Stop();
        if (Volatile.Read(ref _gpuInFlight) == 0) { _gpuCollector?.Dispose(); _gpuCollector = null; }
    }
}
