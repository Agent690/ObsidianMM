using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using ObsidianMM.Desktop.Platform;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// The archive worker's sandbox on Windows: a low-integrity token that can read but can write only into folders labelled
/// for it (the staging folder), and a job object that ends the worker with ObsidianMM, lets it start no other program and
/// caps its memory. The worker applies the same token change to itself; here it is exercised by impersonation so the test
/// process itself is not restricted.
/// </summary>
public sealed class WorkerSandboxTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ObsidianMM.Tests", "sandbox-" + Guid.NewGuid().ToString("N"));

    public WorkerSandboxTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void A_low_integrity_token_writes_only_where_low_writes_are_allowed_and_can_still_read()
    {
        var staging = Directory.CreateDirectory(Path.Combine(_root, "staging")).FullName;
        var library = Directory.CreateDirectory(Path.Combine(_root, "library")).FullName;
        File.WriteAllText(Path.Combine(library, "archive.zip"), "archive");

        WorkerSandbox.AllowLowIntegrityWrites(staging);
        using var token = WorkerSandbox.CreateLowIntegrityToken();

        Assert.Equal("Low", WorkerSandbox.IntegrityLevelOf(token));
        WindowsIdentity.RunImpersonated(token, () =>
        {
            Assert.Equal("archive", File.ReadAllText(Path.Combine(library, "archive.zip")));
            File.WriteAllText(Path.Combine(staging, "Cool_P.pak"), "pak");
            Directory.CreateDirectory(Path.Combine(staging, "sub"));
            File.WriteAllText(Path.Combine(staging, "sub", "Nested_P.pak"), "pak");
            Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(Path.Combine(library, "escaped.txt"), "no"));
            Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(Path.Combine(_root, "escaped.txt"), "no"));
        });

        Assert.True(File.Exists(Path.Combine(staging, "sub", "Nested_P.pak")));
        Assert.False(File.Exists(Path.Combine(library, "escaped.txt")));
    }

    [Fact]
    public void ObsidianMM_itself_is_not_low_integrity()
    {
        Assert.NotEqual("Low", WorkerSandbox.CurrentIntegrityLevel());
    }

    [Fact]
    public void The_worker_job_has_its_limits()
    {
        using var job = WorkerSandbox.CreateJob(WorkerSandbox.WorkerMemoryLimitBytes);

        var limits = WorkerSandbox.QueryLimits(job);

        Assert.True(limits.KillOnJobClose);
        Assert.True(limits.DieOnUnhandledException);
        Assert.Equal(1u, limits.ActiveProcessLimit);
        Assert.Equal((ulong)WorkerSandbox.WorkerMemoryLimitBytes, limits.ProcessMemoryLimit);
        Assert.True(limits.BlocksClipboard);
    }

    [Fact]
    public void Closing_the_job_ends_the_worker()
    {
        using var process = Process.Start(new ProcessStartInfo("ping.exe", "-n 60 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        var job = WorkerSandbox.CreateJob(WorkerSandbox.WorkerMemoryLimitBytes);
        WorkerSandbox.Assign(job, process);

        job.Dispose();

        Assert.True(process.WaitForExit(10_000), "The process outlived its job.");
    }

    [Fact]
    public void A_worker_in_the_job_cannot_start_another_program()
    {
        Assert.Equal(0, RunPing(inJob: false)); // Control: the same commands work outside the job.
        Assert.NotEqual(0, RunPing(inJob: true));
    }

    private static int RunPing(bool inJob)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", "/q /k")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        using var job = inJob ? WorkerSandbox.CreateJob(WorkerSandbox.WorkerMemoryLimitBytes) : null;
        if (job is not null)
        {
            WorkerSandbox.Assign(job, process);
        }

        process.StandardInput.WriteLine("ping.exe -n 1 127.0.0.1 >nul 2>nul");
        process.StandardInput.WriteLine("exit %errorlevel%");
        process.StandardInput.Close();
        Assert.True(process.WaitForExit(30_000));
        return process.ExitCode;
    }
}
