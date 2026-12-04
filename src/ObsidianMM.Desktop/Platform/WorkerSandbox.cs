using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ObsidianMM.Desktop.Platform;

/// <summary>What a worker job object enforces, as Windows reports it back.</summary>
internal sealed record JobLimits(bool KillOnJobClose, bool DieOnUnhandledException, uint ActiveProcessLimit, ulong ProcessMemoryLimit, bool BlocksClipboard);

/// <summary>A Windows job object handle.</summary>
internal sealed class SafeJobHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public SafeJobHandle()
        : base(true)
    {
    }

    protected override bool ReleaseHandle() => WorkerSandbox.CloseHandle(handle);
}

/// <summary>
/// The archive worker's sandbox (THREAT_MODEL "restricted parser worker"). The parent labels the staging folder so a
/// low-integrity process may write there, and puts the worker in a job object that ends it when ObsidianMM closes the job,
/// lets it start no other program, caps its memory and keeps it off the clipboard and the desktop settings. The worker
/// lowers its own token to low integrity after taking its staging lock and before it reads the archive: from then on it can
/// read files but can write only into folders labelled for low integrity, which is just its staging folder. It runs as the
/// same user, with network access and read access to that user's files: separate and restricted, not an AppContainer.
/// </summary>
internal static partial class WorkerSandbox
{
    /// <summary>The worker's decoders are limited to 64 MB each (S03); this leaves room for the .NET runtime.</summary>
    public const long WorkerMemoryLimitBytes = 1024L * 1024 * 1024;

    private const string LowIntegritySid = "S-1-16-4096";
    private const string LowWritesLabel = "S:(ML;OICI;NW;;;LW)";

    private const uint TokenQuery = 0x0008;
    private const uint TokenDuplicate = 0x0002;
    private const uint TokenAdjustDefault = 0x0080;
    private const uint MaximumAllowed = 0x02000000;
    private const int TokenIntegrityLevelClass = 25;
    private const uint SeGroupIntegrity = 0x20;
    private const int SecurityImpersonation = 2;
    private const int TokenImpersonation = 2;

    private const int SeFileObject = 1;
    private const uint LabelSecurityInformation = 0x10;
    private const uint SddlRevision1 = 1;

    private const int JobObjectBasicUiRestrictions = 4;
    private const int JobObjectExtendedLimitInformation = 9;
    private const uint LimitActiveProcess = 0x8;
    private const uint LimitProcessMemory = 0x100;
    private const uint LimitDieOnUnhandledException = 0x400;
    private const uint LimitKillOnJobClose = 0x2000;
    private const uint UiReadClipboard = 0x2;
    private const uint UiWriteClipboard = 0x4;
    private const uint UiSystemParameters = 0x8;
    private const uint UiDisplaySettings = 0x10;
    private const uint UiDesktop = 0x40;
    private const uint UiExitWindows = 0x80;

    /// <summary>Lets a low-integrity process create files and folders in <paramref name="directory"/> and below.</summary>
    public static void AllowLowIntegrityWrites(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(LowWritesLabel, SddlRevision1, out var descriptor, IntPtr.Zero))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        try
        {
            if (!GetSecurityDescriptorSacl(descriptor, out _, out var sacl, out _))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            var error = SetNamedSecurityInfoW(directory, SeFileObject, LabelSecurityInformation, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, sacl);
            if (error != 0)
            {
                throw new Win32Exception((int)error);
            }
        }
        finally
        {
            _ = LocalFree(descriptor);
        }
    }

    /// <summary>An impersonation copy of this process's token at low integrity (for tests and checks; the worker uses <see cref="LowerProcessIntegrity"/>).</summary>
    public static SafeAccessTokenHandle CreateLowIntegrityToken()
    {
        using var process = OpenOwnToken(TokenDuplicate | TokenQuery);
        if (!DuplicateTokenEx(process, MaximumAllowed, IntPtr.Zero, SecurityImpersonation, TokenImpersonation, out var duplicate))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        var token = new SafeAccessTokenHandle(duplicate);
        try
        {
            SetIntegrity(token, LowIntegritySid);
            return token;
        }
        catch
        {
            token.Dispose();
            throw;
        }
    }

    /// <summary>Lowers this process to low integrity for the rest of its life. Throws if Windows doesn't confirm it.</summary>
    public static void LowerProcessIntegrity()
    {
        using (var token = OpenOwnToken(TokenAdjustDefault | TokenQuery))
        {
            SetIntegrity(token, LowIntegritySid);
        }

        if (CurrentIntegrityLevel() != "Low")
        {
            throw new InvalidOperationException("Windows did not lower the archive checker's integrity level.");
        }
    }

    public static string CurrentIntegrityLevel()
    {
        using var token = OpenOwnToken(TokenQuery);
        return IntegrityLevelOf(token);
    }

    /// <summary>"Untrusted", "Low", "Medium", "MediumPlus", "High" or "System" (or the SID when it is none of these).</summary>
    public static string IntegrityLevelOf(SafeHandle token)
    {
        ArgumentNullException.ThrowIfNull(token);
        _ = GetTokenInformation(token, TokenIntegrityLevelClass, IntPtr.Zero, 0, out var needed); // Asks for the size; fails by design.
        var buffer = Marshal.AllocHGlobal((int)needed);
        try
        {
            if (!GetTokenInformation(token, TokenIntegrityLevelClass, buffer, needed, out _))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            var label = Marshal.PtrToStructure<TokenMandatoryLabel>(buffer);
            if (!ConvertSidToStringSidW(label.Sid, out var text))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            try
            {
                return Marshal.PtrToStringUni(text) switch
                {
                    "S-1-16-0" => "Untrusted",
                    LowIntegritySid => "Low",
                    "S-1-16-8192" => "Medium",
                    "S-1-16-8448" => "MediumPlus",
                    "S-1-16-12288" => "High",
                    "S-1-16-16384" => "System",
                    var other => other ?? "Unknown",
                };
            }
            finally
            {
                _ = LocalFree(text);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>A job that ends its process when the handle closes, allows no other process, and caps memory.</summary>
    public static SafeJobHandle CreateJob(long processMemoryLimit)
    {
        var job = CreateJobObjectW(IntPtr.Zero, null);
        if (job.IsInvalid)
        {
            var error = Marshal.GetLastPInvokeError();
            job.Dispose();
            throw new Win32Exception(error);
        }

        try
        {
            var limits = new JobObjectExtendedLimitInformation
            {
                BasicLimitInformation = new JobObjectBasicLimitInformation
                {
                    LimitFlags = LimitActiveProcess | LimitProcessMemory | LimitDieOnUnhandledException | LimitKillOnJobClose,
                    ActiveProcessLimit = 1,
                },
                ProcessMemoryLimit = (nuint)processMemoryLimit,
            };
            if (!SetInformationJobObject(job, JobObjectExtendedLimitInformation, ref limits, (uint)Marshal.SizeOf<JobObjectExtendedLimitInformation>()))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            var ui = new JobObjectBasicUiRestrictions
            {
                UiRestrictionsClass = UiReadClipboard | UiWriteClipboard | UiSystemParameters | UiDisplaySettings | UiDesktop | UiExitWindows,
            };
            if (!SetInformationJobObject(job, JobObjectBasicUiRestrictions, ref ui, (uint)Marshal.SizeOf<JobObjectBasicUiRestrictions>()))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            return job;
        }
        catch
        {
            job.Dispose();
            throw;
        }
    }

    public static void Assign(SafeJobHandle job, Process process)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(process);
        if (!AssignProcessToJobObject(job, process.SafeHandle))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    public static JobLimits QueryLimits(SafeJobHandle job)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (!QueryInformationJobObject(job, JobObjectExtendedLimitInformation, out JobObjectExtendedLimitInformation limits,
                (uint)Marshal.SizeOf<JobObjectExtendedLimitInformation>(), IntPtr.Zero)
            || !QueryInformationJobObject(job, JobObjectBasicUiRestrictions, out JobObjectBasicUiRestrictions ui,
                (uint)Marshal.SizeOf<JobObjectBasicUiRestrictions>(), IntPtr.Zero))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        var flags = limits.BasicLimitInformation.LimitFlags;
        return new JobLimits(
            (flags & LimitKillOnJobClose) != 0,
            (flags & LimitDieOnUnhandledException) != 0,
            (flags & LimitActiveProcess) != 0 ? limits.BasicLimitInformation.ActiveProcessLimit : 0,
            (flags & LimitProcessMemory) != 0 ? limits.ProcessMemoryLimit : 0,
            (ui.UiRestrictionsClass & (UiReadClipboard | UiWriteClipboard)) == (UiReadClipboard | UiWriteClipboard));
    }

    private static SafeAccessTokenHandle OpenOwnToken(uint access)
    {
        if (!OpenProcessToken(GetCurrentProcess(), access, out var handle))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        return new SafeAccessTokenHandle(handle);
    }

    private static void SetIntegrity(SafeHandle token, string sidText)
    {
        if (!ConvertStringSidToSidW(sidText, out var sid))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        try
        {
            var label = new TokenMandatoryLabel { Sid = sid, Attributes = SeGroupIntegrity };
            var size = (uint)(Marshal.SizeOf<TokenMandatoryLabel>() + GetLengthSid(sid));
            if (!SetTokenInformation(token, TokenIntegrityLevelClass, ref label, size))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
        }
        finally
        {
            _ = LocalFree(sid);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TokenMandatoryLabel
    {
        public IntPtr Sid;
        public uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicLimitInformation
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize;
        public nuint MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectExtendedLimitInformation
    {
        public JobObjectBasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public nuint ProcessMemoryLimit;
        public nuint JobMemoryLimit;
        public nuint PeakProcessMemoryUsed;
        public nuint PeakJobMemoryUsed;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicUiRestrictions
    {
        public uint UiRestrictionsClass;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(IntPtr handle);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr LocalFree(IntPtr memory);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DuplicateTokenEx(SafeHandle existing, uint access, IntPtr attributes, int impersonationLevel, int tokenType, out IntPtr duplicate);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetTokenInformation(SafeHandle token, int informationClass, ref TokenMandatoryLabel information, uint length);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetTokenInformation(SafeHandle token, int informationClass, IntPtr information, uint length, out uint returned);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertStringSidToSidW(string text, out IntPtr sid);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertSidToStringSidW(IntPtr sid, out IntPtr text);

    [LibraryImport("advapi32.dll")]
    private static partial int GetLengthSid(IntPtr sid);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string text, uint revision, out IntPtr descriptor, IntPtr size);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSecurityDescriptorSacl(IntPtr descriptor, [MarshalAs(UnmanagedType.Bool)] out bool present, out IntPtr sacl,
        [MarshalAs(UnmanagedType.Bool)] out bool defaulted);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint SetNamedSecurityInfoW(string name, int objectType, uint securityInformation, IntPtr owner, IntPtr group, IntPtr dacl, IntPtr sacl);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeJobHandle CreateJobObjectW(IntPtr attributes, string? name);

    [LibraryImport("kernel32.dll", EntryPoint = "SetInformationJobObject", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(SafeJobHandle job, int informationClass, ref JobObjectExtendedLimitInformation information, uint length);

    [LibraryImport("kernel32.dll", EntryPoint = "SetInformationJobObject", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(SafeJobHandle job, int informationClass, ref JobObjectBasicUiRestrictions information, uint length);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryInformationJobObject", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryInformationJobObject(SafeJobHandle job, int informationClass, out JobObjectExtendedLimitInformation information, uint length, IntPtr returned);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryInformationJobObject", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryInformationJobObject(SafeJobHandle job, int informationClass, out JobObjectBasicUiRestrictions information, uint length, IntPtr returned);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AssignProcessToJobObject(SafeJobHandle job, SafeProcessHandle process);
}
