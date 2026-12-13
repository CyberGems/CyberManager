using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CyberManager.Core.Engine;

/// <summary>Language-neutral PDH wildcard query, with a reusable native array buffer and bounded retries.</summary>
internal sealed class NativeGpuCounterSource : IGpuCounterSource
{
    private const uint MoreData = 0x800007D2;
    private const uint FormatDouble = 0x200;
    private const uint NoCap100 = 0x8000;
    private const uint MaxBuffer = 64 * 1024 * 1024;
    private IntPtr _query, _counter, _buffer;
    private uint _capacity, _lastError;
    private long _retryAfter;
    private bool _primed;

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
        var collected = PdhCollectQueryData(_query);
        if (collected != 0) return Fail(collected);
        if (!_primed) { _primed = true; return new(GpuMetricsStatus.WarmingUp, []); }
        for (var attempt = 0; attempt < 4; attempt++)
        {
            uint size = _capacity;
            var result = PdhGetFormattedCounterArrayW(_counter, FormatDouble | NoCap100, ref size, out var count, _buffer);
            if (result == 0)
            {
                var stride = Marshal.SizeOf<CounterItem>();
                if ((ulong)count * (uint)stride > _capacity) return Fail(13);
                var values = new List<GpuCounterValue>((int)count);
                for (var i = 0; i < count; i++)
                {
                    var item = Marshal.PtrToStructure<CounterItem>(IntPtr.Add(_buffer, checked((int)i * stride)));
                    var name = Marshal.PtrToStringUni(item.Name);
                    if (name is not null) values.Add(new(name, item.Value.Number, item.Value.Status));
                }
                return new(GpuMetricsStatus.Ready, values);
            }
            if (result != MoreData) return Fail(result);
            // PDH does not promise a reliable size after an undersized non-null request; probe again.
            uint required = 0;
            result = PdhGetFormattedCounterArrayW(_counter, FormatDouble | NoCap100, ref required, out _, IntPtr.Zero);
            if (result != MoreData && result != 0) return Fail(result);
            if (required == 0) return new(GpuMetricsStatus.Ready, []);
            if (required > MaxBuffer) return Fail(8);
            if (_buffer != IntPtr.Zero) Marshal.FreeHGlobal(_buffer);
            _capacity = required;
            _buffer = Marshal.AllocHGlobal(checked((int)required));
        }
        return Fail(MoreData);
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
    private struct CounterValue { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public double Number; }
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
}
