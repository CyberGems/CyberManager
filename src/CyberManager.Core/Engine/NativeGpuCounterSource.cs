using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CyberManager.Core.Engine;

/// <summary>Language-neutral PDH wildcard query, with a reusable native array buffer and bounded retries.</summary>
internal sealed class NativeGpuCounterSource : IGpuCounterSource
{
    private const uint MoreData = 0x800007D2;
    private const uint FormatDouble = 0x200;
    private const uint FormatLarge = 0x400;
    private const uint NoCap100 = 0x8000;
    private const uint MaxBuffer = 64 * 1024 * 1024;
    private IntPtr _query, _counter, _buffer;
    private uint _capacity, _lastError;
    private long _retryAfter;
    private bool _primed;
    private bool _memoryRequested;
    private IntPtr _memoryCounter, _memoryBuffer;
    private uint _memoryCapacity;
    private long _memoryRetryAfter;

    public void ConfigureMemory(bool enabled)
    {
        _memoryRequested = enabled;
        if (!enabled) RemoveMemoryCounter();
    }

    public GpuCounterFrame Read()
    {
        if (_query == IntPtr.Zero)
        {
            if (Stopwatch.GetTimestamp() < _retryAfter) return new(GpuMetricsStatus.Unavailable, [], _lastError);
            var opened = PdhOpenQueryW(null, UIntPtr.Zero, out _query);
            if (opened != 0) return Fail(opened);
            var added = PdhAddEnglishCounterW(_query, @"\GPU Engine(*)\Utilization Percentage", UIntPtr.Zero, out _counter);
            if (added != 0) return Fail(added);
        }
        if (_memoryRequested && _memoryCounter == IntPtr.Zero && Stopwatch.GetTimestamp() >= _memoryRetryAfter)
        {
            var added = PdhAddEnglishCounterW(_query, @"\GPU Adapter Memory(*)\Dedicated Usage", UIntPtr.Zero, out _memoryCounter);
            if (added != 0) MemoryFailed(added);
        }
        var collected = PdhCollectQueryData(_query);
        if (collected != 0) return Fail(collected);
        if (!_primed) { _primed = true; return new(GpuMetricsStatus.WarmingUp, []); }
        if (!ReadArray(_counter, FormatDouble | NoCap100, ref _buffer, ref _capacity, out var count, out var error)) return Fail(error);
        var values = new List<GpuCounterValue>((int)count);
        var stride = Marshal.SizeOf<CounterItem>();
        for (var i = 0; i < count; i++)
        {
            var item = Marshal.PtrToStructure<CounterItem>(IntPtr.Add(_buffer, checked((int)i * stride)));
            var name = Marshal.PtrToStringUni(item.Name);
            if (name is not null) values.Add(new(name, item.Value.Number, item.Value.Status));
        }
        return new(GpuMetricsStatus.Ready, values) { DedicatedMemory = ReadMemory() };
    }

    private List<GpuMemoryCounterValue> ReadMemory()
    {
        if (!_memoryRequested || _memoryCounter == IntPtr.Zero) return [];
        if (!ReadArray(_memoryCounter, FormatLarge, ref _memoryBuffer, ref _memoryCapacity, out var count, out var error))
        { MemoryFailed(error); return []; }
        var values = new List<GpuMemoryCounterValue>((int)count);
        var stride = Marshal.SizeOf<CounterItem>();
        for (var i = 0; i < count; i++)
        {
            var item = Marshal.PtrToStructure<CounterItem>(IntPtr.Add(_memoryBuffer, checked((int)i * stride)));
            var name = Marshal.PtrToStringUni(item.Name);
            if (name is not null) values.Add(new(name, item.Value.Large, item.Value.Status));
        }
        return values;
    }

    private static bool ReadArray(IntPtr counter, uint format, ref IntPtr buffer, ref uint capacity, out uint count, out uint error)
    {
        count = 0;
        error = 0;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            uint size = capacity;
            var result = PdhGetFormattedCounterArrayW(counter, format, ref size, out count, buffer);
            if (result == 0)
            {
                if ((ulong)count * (uint)Marshal.SizeOf<CounterItem>() > capacity) { error = 13; return false; }
                return true;
            }
            if (result != MoreData) { error = result; return false; }
            // PDH does not promise a reliable size after an undersized non-null request; probe again.
            uint required = 0;
            result = PdhGetFormattedCounterArrayW(counter, format, ref required, out _, IntPtr.Zero);
            if (result != MoreData && result != 0) { error = result; return false; }
            if (required == 0) { count = 0; return true; }
            if (required > MaxBuffer) { error = 8; return false; }
            if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            capacity = required;
            buffer = Marshal.AllocHGlobal(checked((int)required));
        }
        error = MoreData;
        return false;
    }

    private void MemoryFailed(uint error)
    {
        Trace.TraceWarning("GPU dedicated memory counter unavailable: 0x{0:X8}.", error);
        RemoveMemoryCounter();
        _memoryRetryAfter = Stopwatch.GetTimestamp() + 30 * Stopwatch.Frequency;
    }

    private void RemoveMemoryCounter()
    {
        if (_memoryCounter != IntPtr.Zero)
        {
            var removed = PdhRemoveCounter(_memoryCounter);
            if (removed != 0) Trace.TraceWarning("Could not remove GPU memory counter: 0x{0:X8}.", removed);
            _memoryCounter = IntPtr.Zero;
        }
        if (_memoryBuffer != IntPtr.Zero) Marshal.FreeHGlobal(_memoryBuffer);
        _memoryBuffer = IntPtr.Zero;
        _memoryCapacity = 0;
    }

    private GpuCounterFrame Fail(uint error)
    {
        Dispose();
        _lastError = error;
        _retryAfter = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 30;
        return new(GpuMetricsStatus.Unavailable, [], error);
    }

    public void Dispose()
    {
        RemoveMemoryCounter();
        if (_query != IntPtr.Zero)
        {
            var closed = PdhCloseQuery(_query);
            if (closed != 0) Trace.TraceWarning("Could not close GPU PDH query: 0x{0:X8}.", closed);
        }
        if (_buffer != IntPtr.Zero) Marshal.FreeHGlobal(_buffer);
        _query = _counter = _buffer = IntPtr.Zero;
        _capacity = 0; _primed = false;
    }

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    private struct CounterValue { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public double Number; [FieldOffset(8)] public long Large; }
    [StructLayout(LayoutKind.Sequential)]
    private struct CounterItem { public IntPtr Name; public CounterValue Value; }
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint PdhOpenQueryW(string? source, UIntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, UIntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll", ExactSpelling = true)]
    private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint bytes, out uint count, IntPtr buffer);
    [DllImport("pdh.dll", ExactSpelling = true)]
    private static extern uint PdhCloseQuery(IntPtr query);
    [DllImport("pdh.dll", ExactSpelling = true)]
    private static extern uint PdhRemoveCounter(IntPtr counter);
}
