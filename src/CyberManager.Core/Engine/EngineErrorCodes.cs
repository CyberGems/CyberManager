namespace CyberManager.Core.Engine;

/// <summary>
/// Stable error codes the engine returns next to its English diagnostics. Every value
/// here is a catalog key: the i18n guard fails when one is missing from the reference
/// catalog, and the UI renders the code instead of the English message, so the user
/// sees the failure in the interface language. Failures that only carry raw OS or .NET
/// exception text have no code and fall back to that text.
/// </summary>
public static class EngineErrorCodes
{
    public const string InvalidProcessId = "InvalidProcessId";
    public const string SelfActionUnavailable = "ProcessSelfActionUnavailable";
    public const string ProtectedSystemUnavailable = "ProcessProtectedSystemUnavailable";
    public const string ExecutablePathUnavailable = "ProcessExecutablePathUnavailable";
    public const string ExecutableNotFound = "ProcessExecutableNotFound";
    public const string TreeTerminationFallback = "ProcessTreeTerminationFallback";
    public const string SuspendFailed = "ProcessSuspendFailed";
    public const string ResumeFailed = "ProcessResumeFailed";
    public const string HandleNotOpened = "ProcessHandleNotOpened";
    public const string PackagedAppRestartUnsupported = "RestartPackagedUnsupported";
}
