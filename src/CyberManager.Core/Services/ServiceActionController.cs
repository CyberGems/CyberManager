using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace CyberManager.Core.Services;

public sealed class ServiceDependentsException(IReadOnlyList<string> names) : InvalidOperationException
{
    public IReadOnlyList<string> Names { get; } = names;
}

public sealed class ServiceActionController(IWindowsServiceSource source)
{
    internal TimeSpan WaitLimit { get; init; } = TimeSpan.FromSeconds(30);
    internal TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(250);
    public async Task ExecuteAsync(string name, ServiceAction action, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(action)) throw new ArgumentOutOfRangeException(nameof(action));
        var current = await Task.Run(() => source.GetStatus(name), cancellationToken).ConfigureAwait(false);
        if (current.IsPending) throw new Win32Exception(1061);
        if (action is ServiceAction.Stop or ServiceAction.Restart)
        {
            var details = await Task.Run(() => source.GetDetails(name), cancellationToken).ConfigureAwait(false);
            if (details.ActiveDependents.Count != 0) throw new ServiceDependentsException(details.ActiveDependents);
            if (!current.CanStop) throw new Win32Exception(1052);
            await Task.Run(() => source.Send(name, ServiceAction.Stop), cancellationToken).ConfigureAwait(false);
            await WaitAsync(name, ServiceState.Stopped, cancellationToken).ConfigureAwait(false);
        }
        if (action is ServiceAction.Start or ServiceAction.Restart)
        {
            if (action == ServiceAction.Start && current.State != ServiceState.Stopped)
                throw new Win32Exception(1056);
            await Task.Run(() => source.Send(name, ServiceAction.Start), cancellationToken).ConfigureAwait(false);
            await WaitAsync(name, ServiceState.Running, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task WaitAsync(string name, ServiceState expected, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(started) < WaitLimit)
        {
            var status = await Task.Run(() => source.GetStatus(name), cancellationToken).ConfigureAwait(false);
            if (status.State == expected) return;
            if (expected == ServiceState.Running && status.State == ServiceState.Stopped) throw new Win32Exception(1067);
            await Task.Delay(PollInterval, cancellationToken).ConfigureAwait(false);
        }
        throw new TimeoutException("Windows has not confirmed the requested service state.");
    }

    public static async Task ExecuteElevatedAsync(string name, ServiceAction action)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe"))
        { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
        info.ArgumentList.Add("-NoProfile"); info.ArgumentList.Add("-NonInteractive"); info.ArgumentList.Add("-EncodedCommand");
        info.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(BuildElevatedScript(name, action))));
        using var process = Process.Start(info) ?? throw new Win32Exception(2);
        await process.WaitForExitAsync().ConfigureAwait(false);
        if (process.ExitCode == 1460) throw new TimeoutException();
        if (process.ExitCode != 0) throw new Win32Exception(process.ExitCode);
    }

    internal static string BuildElevatedScript(string name, ServiceAction action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Contains('\0', StringComparison.Ordinal)) throw new ArgumentException("Invalid service name.", nameof(name));
        if (!Enum.IsDefined(action)) throw new ArgumentOutOfRangeException(nameof(action));
        var encodedName = Convert.ToBase64String(Encoding.Unicode.GetBytes(name));
        var commands = new StringBuilder();
        if (action is ServiceAction.Stop or ServiceAction.Restart) commands.AppendLine("Invoke-ServiceCommand 'stop'; Wait-State 'Stopped'");
        if (action is ServiceAction.Start or ServiceAction.Restart) commands.AppendLine("Invoke-ServiceCommand 'start'; Wait-State 'Running'");
        // Names remain data, including typographic quotes. The native bridge avoids
        // legacy shell argument quoting and never cascades stops.
        return $$"""
            $ErrorActionPreference = 'Stop'
            $name = [Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('{{encodedName}}'))
            Add-Type -AssemblyName System.ServiceProcess
            Add-Type -TypeDefinition @"
            using System;
            using System.ComponentModel;
            using System.Runtime.InteropServices;
            public static class CyberManagerServiceControl {
                [StructLayout(LayoutKind.Sequential)] public struct Status {
                    public uint Type, State, Controls, ExitCode, SpecificExitCode, CheckPoint, WaitHint;
                }
                [DllImport("advapi32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr OpenSCManager(string machine, string database, uint access);
                [DllImport("advapi32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr OpenService(IntPtr scm, string name, uint access);
                [DllImport("advapi32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool StartService(IntPtr service, uint count, IntPtr arguments);
                [DllImport("advapi32.dll", SetLastError=true)] static extern bool ControlService(IntPtr service, uint control, out Status status);
                [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr handle);
                public static void Send(string name, bool start) {
                    var scm = OpenSCManager(null, null, 1);
                    if (scm == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
                    try {
                        var service = OpenService(scm, name, start ? 0x10u : 0x20u);
                        if (service == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
                        try {
                            Status status;
                            var success = start ? StartService(service, 0, IntPtr.Zero) : ControlService(service, 1, out status);
                            if (!success) throw new Win32Exception(Marshal.GetLastWin32Error());
                        } finally { CloseServiceHandle(service); }
                    } finally { CloseServiceHandle(scm); }
                }
            }
            "@
            function Invoke-ServiceCommand($verb) {
                [CyberManagerServiceControl]::Send($name, ($verb -eq 'start'))
            }
            function Wait-State($state) {
                $service = [System.ServiceProcess.ServiceController]::new($name)
                try { $service.WaitForStatus([System.ServiceProcess.ServiceControllerStatus]::$state, [TimeSpan]::FromSeconds(30)) }
                finally { $service.Dispose() }
            }
            try {
                {{commands}}
                exit 0
            } catch {
                $failure = $_.Exception
                while ($null -ne $failure) {
                    if ($failure -is [ComponentModel.Win32Exception]) { exit $failure.NativeErrorCode }
                    if ($failure -is [System.ServiceProcess.TimeoutException]) { exit 1460 }
                    $failure = $failure.InnerException
                }
                exit 1
            }
            """;
    }
}
