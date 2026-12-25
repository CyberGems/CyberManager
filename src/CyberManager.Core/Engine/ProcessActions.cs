using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using CyberManager.Common.Models;

namespace CyberManager.Core.Engine;

public static class ProcessActions
{
    private static ActionResult SelfActionUnavailable() =>
        Failure("Use Exit CyberManager to close this application.", EngineErrorCodes.SelfActionUnavailable);

    private static ActionResult ProtectedSystemUnavailable() =>
        Failure("Windows protects this system process.", EngineErrorCodes.ProtectedSystemUnavailable);

    private static bool IsProtectedProcess(int pid) =>
        ProcessProtection.IsProtected(pid, pid is 0 or 4 ? null : ResolveProcessName(pid));

    private static string? ResolveProcessName(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.ProcessName;
        }
        catch
        {
            return null;
        }
    }

    // ErrorCode and ErrorArg are optional: ErrorCode names an EngineErrorCodes catalog
    // key the UI localizes, and ErrorArg is the single value that key's {0} formats with.
    // Failures that only carry raw OS or .NET exception text leave both null.
    public readonly record struct ActionResult(
        bool Succeeded,
        string? ErrorMessage = null,
        bool UsedFallback = false,
        string? ErrorCode = null,
        string? ErrorArg = null);

    public static bool IsElevated
    {
        get
        {
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(id);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    public static bool Kill(int pid)
    {
        return TryKill(pid).Succeeded;
    }

    public static ActionResult TryKill(int pid)
    {
        if (pid == Environment.ProcessId) return SelfActionUnavailable();
        if (pid <= 0) return Failure("Invalid process ID.", EngineErrorCodes.InvalidProcessId);
        if (IsProtectedProcess(pid)) return ProtectedSystemUnavailable();

        try
        {
            var h = OpenProcess(0x0001 /* PROCESS_TERMINATE */, false, pid);
            if (h != IntPtr.Zero)
            {
                try
                {
                    if (TerminateProcess(h, 1)) return Success();
                }
                finally
                {
                    CloseHandle(h);
                }
            }

            using var p = Process.GetProcessById(pid);
            p.Kill(entireProcessTree: false);
            return Success();
        }
        catch (Exception ex) { return Failure(ex.Message); }
    }

    public static bool KillTree(int pid)
    {
        return TryKillTree(pid).Succeeded;
    }

    public static ActionResult TryKillTree(int pid)
    {
        if (pid == Environment.ProcessId) return SelfActionUnavailable();
        if (pid <= 0) return Failure("Invalid process ID.", EngineErrorCodes.InvalidProcessId);
        if (IsProtectedProcess(pid)) return ProtectedSystemUnavailable();

        try
        {
            using var p = Process.GetProcessById(pid);
            p.Kill(entireProcessTree: true);
            return Success();
        }
        catch (Exception treeException)
        {
            var fallback = TryKill(pid);
            return fallback.Succeeded
                ? fallback with
                {
                    UsedFallback = true,
                    ErrorMessage = $"Process tree termination was unavailable; only the root process was terminated. {treeException.Message}",
                    ErrorCode = EngineErrorCodes.TreeTerminationFallback,
                    ErrorArg = treeException.Message
                }
                : Failure(treeException.Message);
        }
    }

    public static bool Suspend(int pid)
    {
        return TrySuspend(pid).Succeeded;
    }

    public static ActionResult TrySuspend(int pid)
    {
        if (pid == Environment.ProcessId) return SelfActionUnavailable();
        if (pid <= 0) return Failure("Invalid process ID.", EngineErrorCodes.InvalidProcessId);
        if (IsProtectedProcess(pid)) return ProtectedSystemUnavailable();
        try
        {
            var h = OpenProcess(0x0800, false, pid);
            if (h == IntPtr.Zero) return HandleFailure();
            try
            {
                var status = NtSuspendProcess(h);
                return status == 0
                    ? Success()
                    : Failure($"NtSuspendProcess failed with status {status}.",
                        EngineErrorCodes.SuspendFailed,
                        status.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            finally { CloseHandle(h); }
        }
        catch (Exception ex) { return Failure(ex.Message); }
    }

    public static bool Resume(int pid)
    {
        return TryResume(pid).Succeeded;
    }

    public static ActionResult TryResume(int pid)
    {
        if (pid == Environment.ProcessId) return SelfActionUnavailable();
        if (pid <= 0) return Failure("Invalid process ID.", EngineErrorCodes.InvalidProcessId);
        if (IsProtectedProcess(pid)) return ProtectedSystemUnavailable();
        try
        {
            var h = OpenProcess(0x0800, false, pid);
            if (h == IntPtr.Zero) return HandleFailure();
            try
            {
                var status = NtResumeProcess(h);
                return status == 0
                    ? Success()
                    : Failure($"NtResumeProcess failed with status {status}.",
                        EngineErrorCodes.ResumeFailed,
                        status.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            finally { CloseHandle(h); }
        }
        catch (Exception ex) { return Failure(ex.Message); }
    }

    public static bool Restart(int pid, string exePath)
    {
        return TryRestart(pid, exePath).Succeeded;
    }

    /// <summary>
    /// Determines whether a process is a packaged (UWP / Microsoft Store) application, or a
    /// packaged desktop (Win32) application, by inspecting its package family name.
    /// Packaged apps cannot be relaunched by executing their image directly: their files live
    /// under <c>C:\Program Files\WindowsApps</c> behind restrictive ACLs and they must be
    /// activated through their Application User Model ID (AUMID).
    /// </summary>
    public static bool IsPackagedApp(int pid)
    {
        if (pid <= 0) return false;

        try
        {
            using var process = Process.GetProcessById(pid);
            return HasPackageFamilyName(process.Handle);
        }
        catch
        {
            return false;
        }
    }

    private static bool HasPackageFamilyName(IntPtr handle)
    {
        uint length = 0;
        // ERROR_INSUFFICIENT_BUFFER (122) is expected on success paths: it reports the required
        // buffer size. APPMODEL_ERROR_NO_PACKAGE (15700) means the process is not packaged.
        int rc = GetPackageFamilyName(handle, ref length, null);
        if (rc == Win32ErrorInsufficientBuffer && length > 1) return true;
        if (rc != Win32ErrorSuccess) return false;
        return length > 1;
    }

    public static ActionResult TryRestart(int pid, string exePath)
    {
        if (pid == Environment.ProcessId) return SelfActionUnavailable();
        if (pid <= 0) return Failure("Invalid process ID.", EngineErrorCodes.InvalidProcessId);
        if (IsProtectedProcess(pid)) return ProtectedSystemUnavailable();
        if (string.IsNullOrWhiteSpace(exePath)) return Failure("The process executable path is unavailable.", EngineErrorCodes.ExecutablePathUnavailable);

        // Packaged (UWP / Microsoft Store) apps cannot be relaunched by executing their image:
        // the WindowsApps folder is ACL-protected and these apps must be activated through
        // their Application User Model ID. Relaunching them this way always fails with
        // "Access is denied", so refuse early instead of showing a raw system error.
        var isWindowsAppsPath = exePath.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase);
        if (isWindowsAppsPath || IsPackagedApp(pid))
        {
            return Failure(PackagedAppRestartMessage, EngineErrorCodes.PackagedAppRestartUnsupported);
        }

        if (!File.Exists(exePath)) return Failure($"Executable not found: {exePath}", EngineErrorCodes.ExecutableNotFound, exePath);

        // Launch the replacement first so a failed relaunch never leaves the user without a
        // running process. Arguments and the original working directory are not captured by
        // the collector, so only the executable path can be restored.
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true
            };
            startInfo.WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty;
            Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            return Failure(ex.Message);
        }

        return TryKill(pid);
    }

    /// <summary>
    /// Marker message used when a packaged app cannot be restarted. Kept untranslated in the
    /// core so the UI can substitute a localized explanation.
    /// </summary>
    public const string PackagedAppRestartMessage = "PACKAGED_APP_RESTART_UNSUPPORTED";

    public static bool SetPriority(int pid, ProcessPriorityClass priority)
    {
        return TrySetPriority(pid, priority).Succeeded;
    }

    public static ActionResult TrySetPriority(int pid, ProcessPriorityClass priority)
    {
        if (pid == Environment.ProcessId) return SelfActionUnavailable();
        if (pid <= 0) return Failure("Invalid process ID.", EngineErrorCodes.InvalidProcessId);
        if (IsProtectedProcess(pid)) return ProtectedSystemUnavailable();
        try
        {
            // PROCESS_SET_INFORMATION = 0x0200
            var h = OpenProcess(0x0200, false, pid);
            if (h != IntPtr.Zero)
            {
                try
                {
                    uint win32Priority = priority switch
                    {
                        ProcessPriorityClass.Idle => 0x00000040,
                        ProcessPriorityClass.BelowNormal => 0x00004000,
                        ProcessPriorityClass.Normal => 0x00000020,
                        ProcessPriorityClass.AboveNormal => 0x00008000,
                        ProcessPriorityClass.High => 0x00000080,
                        ProcessPriorityClass.RealTime => 0x00000100,
                        _ => 0x00000020
                    };
                    if (SetPriorityClass(h, win32Priority))
                        return Success();
                }
                finally
                {
                    CloseHandle(h);
                }
            }

            using var p = Process.GetProcessById(pid);
            p.PriorityClass = priority;
            return Success();
        }
        catch (Exception ex) { return Failure(ex.Message); }
    }

    private static ActionResult Success() => new(true);

    private static ActionResult Failure(string message) => new(false, message);

    private static ActionResult Failure(string message, string errorCode, string? errorArg = null) =>
        new(false, message, false, errorCode, errorArg);

    // OpenProcess failures with no Win32 code left behind carry our own text and get a
    // code; anything else is the OS message, which the platform already localizes.
    private static ActionResult HandleFailure()
    {
        var error = Marshal.GetLastWin32Error();
        return error == 0
            ? Failure("The process handle could not be opened.", EngineErrorCodes.HandleNotOpened)
            : Failure(new Win32Exception(error).Message);
    }

    [DllImport("ntdll.dll")] private static extern int NtSuspendProcess(IntPtr h);
    [DllImport("ntdll.dll")] private static extern int NtResumeProcess(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(int acc, bool inh, int pid);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool TerminateProcess(IntPtr hProcess, uint uExitCode);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetPriorityClass(IntPtr handle, uint priorityClass);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);

    private const int Win32ErrorSuccess = 0;
    private const int Win32ErrorInsufficientBuffer = 122;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetPackageFamilyName(IntPtr hProcess, ref uint packageFamilyNameLength, char[]? packageFamilyName);
}
