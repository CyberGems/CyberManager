namespace CyberManager.Common.Models;

/// <summary>
/// Identifies the core Windows processes the manager must not terminate, suspend, restart
/// or reprioritise. PID 0 and 4 host the idle and kernel tasks; the named images are the
/// critical session and service managers Windows cannot run without.
/// </summary>
public static class ProcessProtection
{
    private static readonly HashSet<string> ProtectedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "csrss", "lsass", "services", "smss", "wininit"
    };

    public static bool IsProtected(ProcessInfo? process) =>
        process is not null && IsProtected(process.Pid, process.Name);

    public static bool IsProtected(int pid, string? name)
    {
        if (pid is 0 or 4) return true;
        if (string.IsNullOrWhiteSpace(name)) return false;

        var trimmed = name.Trim();
        if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed[..^4];
        return ProtectedNames.Contains(trimmed);
    }
}
