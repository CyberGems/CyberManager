using System.Diagnostics;
using System.Security.Principal;

namespace CyberManager.Common.Models;

internal static class ProcessAccountIdentity
{
    private static readonly Lazy<string?> LocalSystemName = new(() =>
    {
        try { return new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null).Translate(typeof(NTAccount)).Value; }
        catch (SystemException error)
        {
            Trace.WriteLine($"Could not resolve the localized LocalSystem account: {error.Message}");
            return null;
        }
    });

    // The collector uses the unqualified spelling for kernel pseudo-processes.
    // Resolve the SID's localized full name once, never on each sample or cell.
    internal static bool IsLocalSystem(string name) =>
        name.Equals("SYSTEM", StringComparison.OrdinalIgnoreCase) ||
        name.Equals(@"NT AUTHORITY\SYSTEM", StringComparison.OrdinalIgnoreCase) ||
        name.Equals(LocalSystemName.Value, StringComparison.OrdinalIgnoreCase);
}
