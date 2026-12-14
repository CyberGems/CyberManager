using CyberManager.Common.Models;

namespace CyberManager.UI.Services;

internal static class ProcessCommandPolicy
{
    internal static bool IncludesCurrentProcess(ProcessInfo process) =>
        process.Pid == Environment.ProcessId ||
        (process.IsGroupParent && process.Children.Any(child => child.Pid == Environment.ProcessId));
}
