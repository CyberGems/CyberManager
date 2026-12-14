using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace CyberManager.Core.Engine;

public sealed record GpuHardwareInfo(ulong Luid, string Model, ulong DedicatedVideoMemoryBytes, bool IsSoftware = false);

/// <summary>Cached DXGI identity lookup. Missing adapters retry at most once every 30 seconds.</summary>
internal sealed class GpuAdapterCatalog(Func<IReadOnlyList<GpuHardwareInfo>> read, Func<long>? timestamp = null)
{
    internal static GpuAdapterCatalog Shared { get; } = new(NativeGpuAdapterCatalog.Read);
    private readonly Func<long> _timestamp = timestamp ?? Stopwatch.GetTimestamp;
    private readonly Dictionary<ulong, GpuHardwareInfo> _known = new();
    private long _retryAfter;
    private readonly object _gate = new();

    internal GpuHardwareInfo? Find(string adapter)
    {
        if (!TryParseLuid(adapter, out var luid)) return null;
        lock (_gate)
        {
            if (_known.TryGetValue(luid, out var known)) return known;
            if (_timestamp() < _retryAfter) return null;
            _retryAfter = _timestamp() + 30 * Stopwatch.Frequency;
            try
            {
                foreach (var info in read()) _known[info.Luid] = info;
            }
            catch (Exception exception) when (exception is COMException or DllNotFoundException or EntryPointNotFoundException)
            {
                Trace.TraceWarning("GPU adapter discovery failed: {0}", exception);
            }
            return _known.GetValueOrDefault(luid);
        }
    }

    internal static bool TryParseLuid(string adapter, out ulong luid)
    {
        luid = 0;
        var parts = adapter.Split('_');
        if (parts.Length != 2 || !parts.All(part => part.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) ||
            !uint.TryParse(parts[0].AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var high) ||
            !uint.TryParse(parts[1].AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var low)) return false;
        luid = ((ulong)high << 32) | low;
        return true;
    }
}

internal static class NativeGpuAdapterCatalog
{
    // IDXGIFactory1::EnumAdapters1 and IDXGIAdapter1::GetDesc1 expose the software-adapter flag.
    internal static unsafe IReadOnlyList<GpuHardwareInfo> Read()
    {
        var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        nint factory = 0;
        try
        {
            Marshal.ThrowExceptionForHR(CreateDXGIFactory1(in iid, out factory));
            var result = new List<GpuHardwareInfo>();
            for (uint index = 0; index < 128; index++)
            {
                nint adapter = 0;
                try
                {
                    var enumerate = (delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)(*(nint**)factory)[12];
                    var status = enumerate(factory, index, &adapter);
                    if (status == unchecked((int)0x887A0002)) break; // DXGI_ERROR_NOT_FOUND
                    Marshal.ThrowExceptionForHR(status);
                    var getDescription = (delegate* unmanaged[Stdcall]<nint, AdapterDescription*, int>)(*(nint**)adapter)[10];
                    AdapterDescription description = default;
                    Marshal.ThrowExceptionForHR(getDescription(adapter, &description));
                    result.Add(new(description.Luid, new string(description.Description).Trim(), (ulong)description.DedicatedVideoMemory,
                        (description.Flags & 2) != 0));
                }
                finally { Release(adapter); }
            }
            return result;
        }
        finally { Release(factory); }
    }

    private static unsafe void Release(nint instance)
    {
        if (instance != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)(*(nint**)instance)[2])(instance);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct AdapterDescription
    {
        public fixed char Description[128];
        public uint VendorId, DeviceId, SubSystemId, Revision;
        public nuint DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        public ulong Luid;
        public uint Flags;
    }

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(in Guid iid, out nint factory);
}
