using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace CyberManager.Core.Services;

public enum ServiceState { Stopped = 1, StartPending, StopPending, Running, ContinuePending, PausePending, Paused }
public enum ServiceAction { Start, Stop, Restart }
public sealed record WindowsServiceEntry(string Name, string DisplayName, ServiceState State, int ProcessId, bool AcceptsStop,
    uint StartType, bool DelayedStart, string Description, int ConfigurationError = 0)
{
    public bool IsPending => State is ServiceState.StartPending or ServiceState.StopPending or ServiceState.ContinuePending or ServiceState.PausePending;
    public bool CanStart => State == ServiceState.Stopped && StartType != 4;
    public bool CanStop => State is ServiceState.Running or ServiceState.Paused && AcceptsStop;
}
public sealed record WindowsServiceDetails(string BinaryPath, string Account, IReadOnlyList<string> Dependencies, IReadOnlyList<string> ActiveDependents);
public interface IWindowsServiceSource
{
    IReadOnlyList<WindowsServiceEntry> Collect();
    WindowsServiceDetails GetDetails(string name);
    WindowsServiceEntry GetStatus(string name);
    void Send(string name, ServiceAction action);
}

/// <summary>Local SCM queries only. Polls use a bulk enumeration; configuration is cached for one minute.</summary>
public sealed class WindowsServiceSource : IWindowsServiceSource
{
    private readonly Dictionary<string, (Config Value, long ReadAt)> _config = new(StringComparer.OrdinalIgnoreCase);
    private sealed record Config(uint StartType, bool Delayed, string Description, int Error);
    public IReadOnlyList<WindowsServiceEntry> Collect()
    {
        using var scm = OpenManager(1 | 4);
        const int capacity = 256 * 1024;
        var buffer = Marshal.AllocHGlobal(capacity);
        try
        {
            var result = new List<WindowsServiceEntry>();
            uint resume = 0;
            do
            {
                var success = EnumServicesStatusEx(scm, 0, 0x30, 3, buffer, capacity, out _, out var count, ref resume, null);
                var error = success ? 0 : Marshal.GetLastWin32Error();
                if (!success && error != 234) throw new Win32Exception(error);
                for (var index = 0; index < count; index++)
                {
                    var row = Marshal.PtrToStructure<EnumStatus>(buffer + index * Marshal.SizeOf<EnumStatus>());
                    var name = Marshal.PtrToStringUni(row.Name) ?? string.Empty;
                    if (!_config.TryGetValue(name, out var cached) || Stopwatch.GetElapsedTime(cached.ReadAt) >= TimeSpan.FromMinutes(1))
                    {
                        cached = (ReadConfig(scm, name), Stopwatch.GetTimestamp());
                        _config[name] = cached;
                    }
                    result.Add(ToEntry(name, Marshal.PtrToStringUni(row.DisplayName) ?? name, row.Status, cached.Value));
                }
                if (success) break;
            } while (resume != 0);
            var names = result.Select(entry => entry.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var removed in _config.Keys.Where(name => !names.Contains(name)).ToArray()) _config.Remove(removed);
            return result;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public WindowsServiceEntry GetStatus(string name)
    {
        using var scm = OpenManager(1);
        using var service = Open(scm, name, 4);
        Check(QueryServiceStatusEx(service, 0, out var status, Marshal.SizeOf<NativeStatus>(), out _));
        return ToEntry(name, name, status, new Config(uint.MaxValue, false, string.Empty, 0));
    }

    public WindowsServiceDetails GetDetails(string name)
    {
        using var scm = OpenManager(1);
        using var service = Open(scm, name, 1 | 8);
        var buffer = ReadConfiguration(service);
        try
        {
            var config = Marshal.PtrToStructure<NativeConfig>(buffer);
            var dependencies = MultiString(config.Dependencies);
            var queried = EnumDependentServices(service, 1, IntPtr.Zero, 0, out var bytes, out _);
            var error = queried ? 0 : Marshal.GetLastWin32Error();
            if (bytes == 0 && error != 0 && error != 234) throw new Win32Exception(error);
            var dependents = new List<string>();
            if (bytes > 0)
            {
                var dependentBuffer = Marshal.AllocHGlobal(bytes);
                try
                {
                    Check(EnumDependentServices(service, 1, dependentBuffer, bytes, out _, out var count));
                    for (var index = 0; index < count; index++)
                    {
                        var dependent = Marshal.PtrToStructure<DependentStatus>(dependentBuffer + index * Marshal.SizeOf<DependentStatus>());
                        dependents.Add(Marshal.PtrToStringUni(dependent.Name) ?? string.Empty);
                    }
                }
                finally { Marshal.FreeHGlobal(dependentBuffer); }
            }
            return new(Marshal.PtrToStringUni(config.BinaryPath) ?? string.Empty,
                Marshal.PtrToStringUni(config.Account) ?? string.Empty, dependencies, dependents);
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void Send(string name, ServiceAction action)
    {
        if (action == ServiceAction.Restart) throw new ArgumentException("Restart must be coordinated through stop and start.", nameof(action));
        using var scm = OpenManager(1);
        using var service = Open(scm, name, action == ServiceAction.Start ? 0x10u : 0x20u);
        if (action == ServiceAction.Start) Check(StartService(service, 0, IntPtr.Zero));
        else Check(ControlService(service, 1, out _));
    }

    private static WindowsServiceEntry ToEntry(string name, string display, NativeStatus status, Config config) =>
        new(name, display, (ServiceState)status.State, status.State == 1 ? 0 : checked((int)status.ProcessId),
            (status.Controls & 1) != 0, config.StartType, config.Delayed, config.Description, config.Error);

    private static Config ReadConfig(ServiceHandle scm, string name)
    {
        try
        {
            using var service = Open(scm, name, 1);
            var buffer = ReadConfiguration(service);
            uint startType;
            try { startType = Marshal.PtrToStructure<NativeConfig>(buffer).StartType; }
            finally { Marshal.FreeHGlobal(buffer); }
            var description = string.Empty;
            var delayed = false;
            foreach (var level in new[] { 1u, 3u })
            {
                _ = QueryServiceConfig2(service, level, IntPtr.Zero, 0, out var bytes);
                if (bytes == 0) continue;
                buffer = Marshal.AllocHGlobal(bytes);
                try
                {
                    Check(QueryServiceConfig2(service, level, buffer, bytes, out _));
                    if (level == 1) description = Marshal.PtrToStringUni(Marshal.ReadIntPtr(buffer)) ?? string.Empty;
                    else delayed = Marshal.ReadInt32(buffer) != 0;
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
            return new(startType, delayed, description, 0);
        }
        catch (Win32Exception error) { return new(uint.MaxValue, false, string.Empty, error.NativeErrorCode); }
    }

    private static IntPtr ReadConfiguration(ServiceHandle service)
    {
        _ = QueryServiceConfig(service, IntPtr.Zero, 0, out var bytes);
        if (bytes == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
        var buffer = Marshal.AllocHGlobal(bytes);
        if (QueryServiceConfig(service, buffer, bytes, out _)) return buffer;
        var error = Marshal.GetLastWin32Error(); Marshal.FreeHGlobal(buffer); throw new Win32Exception(error);
    }

    private static List<string> MultiString(IntPtr pointer)
    {
        var result = new List<string>();
        if (pointer == IntPtr.Zero) return result;
        for (var value = Marshal.PtrToStringUni(pointer); !string.IsNullOrEmpty(value); value = Marshal.PtrToStringUni(pointer))
        { result.Add(value); pointer += (value.Length + 1) * 2; }
        return result;
    }
    private static ServiceHandle OpenManager(uint access)
    {
        var handle = OpenSCManager(null, null, access); if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error()); return handle;
    }
    private static ServiceHandle Open(ServiceHandle scm, string name, uint access)
    {
        var handle = OpenService(scm, name, access); if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error()); return handle;
    }
    private static void Check(bool success) { if (!success) throw new Win32Exception(Marshal.GetLastWin32Error()); }
    private sealed class ServiceHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public ServiceHandle() : base(true) { }
        protected override bool ReleaseHandle() => CloseServiceHandle(handle);
    }
    [StructLayout(LayoutKind.Sequential)] private struct NativeStatus
    { public uint Type, State, Controls, Win32ExitCode, SpecificExitCode, CheckPoint, WaitHint, ProcessId, Flags; }
    [StructLayout(LayoutKind.Sequential)] private struct BasicStatus
    { public uint Type, State, Controls, Win32ExitCode, SpecificExitCode, CheckPoint, WaitHint; }
    [StructLayout(LayoutKind.Sequential)] private struct EnumStatus
    { public IntPtr Name, DisplayName; public NativeStatus Status; }
    [StructLayout(LayoutKind.Sequential)] private struct DependentStatus
    { public IntPtr Name, DisplayName; public BasicStatus Status; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeConfig
    { public uint Type, StartType, ErrorControl; public IntPtr BinaryPath, LoadOrderGroup; public uint Tag; public IntPtr Dependencies, Account, DisplayName; }
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ServiceHandle OpenSCManager(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ServiceHandle OpenService(ServiceHandle scm, string name, uint access);
    [DllImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseServiceHandle(IntPtr handle);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EnumServicesStatusEx(ServiceHandle scm, int level, uint type, uint state, IntPtr buffer, int size, out int needed, out int count, ref uint resume, string? group);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool QueryServiceConfig(ServiceHandle service, IntPtr buffer, int size, out int needed);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool QueryServiceConfig2(ServiceHandle service, uint level, IntPtr buffer, int size, out int needed);
    [DllImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool QueryServiceStatusEx(ServiceHandle service, int level, out NativeStatus status, int size, out int needed);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EnumDependentServices(ServiceHandle service, uint state, IntPtr buffer, int size, out int needed, out int count);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool StartService(ServiceHandle service, uint count, IntPtr arguments);
    [DllImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ControlService(ServiceHandle service, uint control, out BasicStatus status);
}
