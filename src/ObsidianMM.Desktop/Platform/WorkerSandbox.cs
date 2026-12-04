using System.Diagnostics;
using Microsoft.Win32.SafeHandles;

namespace ObsidianMM.Desktop.Platform;

/// <summary>Placeholder until the implementation (tests first).</summary>
internal sealed record JobLimits(bool KillOnJobClose, bool DieOnUnhandledException, uint ActiveProcessLimit, ulong ProcessMemoryLimit, bool BlocksClipboard);

/// <summary>Placeholder until the implementation (tests first).</summary>
internal sealed class SafeJobHandle() : SafeHandleZeroOrMinusOneIsInvalid(true)
{
    protected override bool ReleaseHandle() => true;
}

/// <summary>Placeholder until the implementation (tests first).</summary>
internal static class WorkerSandbox
{
    public const long WorkerMemoryLimitBytes = 1024L * 1024 * 1024;

    public static void AllowLowIntegrityWrites(string directory) => _ = directory;

    public static SafeAccessTokenHandle CreateLowIntegrityToken() => SafeAccessTokenHandle.InvalidHandle;

    public static string IntegrityLevelOf(SafeAccessTokenHandle token) => token.IsInvalid ? "Unknown" : "Unknown";

    public static string CurrentIntegrityLevel() => "Low";

    public static void LowerProcessIntegrity()
    {
    }

    public static SafeJobHandle CreateJob(long processMemoryLimit) => new() { };

    public static void Assign(SafeJobHandle job, Process process) => _ = (job, process);

    public static JobLimits QueryLimits(SafeJobHandle job) => new(false, false, 0, 0, false);
}
