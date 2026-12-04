using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Storage;
using ObsidianMM.Infrastructure.Archives;

namespace ObsidianMM.Desktop.Platform;

/// <summary>Runs archive parsing in a process the app can stop even if a decoder never returns.</summary>
internal static class ArchiveWorker
{
    public const string Argument = "--archive-worker";

    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);

    private const string NotRestricted = "ObsidianMM could not restrict its archive checker, so nothing was unpacked.";

    private sealed record Result(ArchiveExtraction? Extraction, RejectReason? Reason = null, string? Message = null, string? Entry = null, bool StagingInUse = false)
    {
        /// <summary>The worker's integrity level when it finished; only a "Low" worker's extraction is used.</summary>
        public string? Integrity { get; init; }
    }

    public static async Task<ArchiveExtraction> ExtractAsync(ArchiveExtractionRequest request, CancellationToken cancellationToken, IAppLog log)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var stagingDirectory = Path.Combine(StoragePaths.Create(request.StateRoot, request.LibraryRoot).StagingDirectory, request.StagingId);
        var start = new ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException("ObsidianMM's path is unavailable."))
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(Argument);

        // The worker can write only where low integrity may write: this staging folder (WorkerSandbox).
        try
        {
            WorkerSandbox.AllowLowIntegrityWrites(stagingDirectory);
        }
        catch (Win32Exception ex)
        {
            log.Warn("archive", NotRestricted + " " + ex.Message);
            throw new ArchiveRejectedException(RejectReason.Unreadable, NotRestricted);
        }

        Process? started;
        try
        {
            started = Process.Start(start);
        }
        catch (Win32Exception ex)
        {
            // For example security software that blocks child processes. Callers handle refusals, not Win32Exception.
            throw new ArchiveRejectedException(RejectReason.Unreadable,
                "ObsidianMM could not start its archive checker, so nothing was unpacked. Security software may be blocking it: " + ex.Message);
        }

        using var process = started ?? throw new IOException("The archive worker could not be started.");
        SafeJobHandle? job = null;
        try
        {
            // Before the worker gets its request: it ends with this job, starts nothing else and has a memory cap.
            try
            {
                job = WorkerSandbox.CreateJob(WorkerSandbox.WorkerMemoryLimitBytes);
                WorkerSandbox.Assign(job, process);
            }
            catch (Win32Exception ex)
            {
                log.Warn("archive", NotRestricted + " " + ex.Message);
                throw new ArchiveRejectedException(RejectReason.Unreadable, NotRestricted);
            }

            await JsonSerializer.SerializeAsync(process.StandardInput.BaseStream, request, cancellationToken: cancellationToken).ConfigureAwait(false);
            await process.StandardInput.BaseStream.FlushAsync(cancellationToken).ConfigureAwait(false);
            process.StandardInput.Close();

            var result = await JsonSerializer.DeserializeAsync<Result>(process.StandardOutput.BaseStream, cancellationToken: cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            if (result?.Reason is { } reason)
            {
                throw new ArchiveRejectedException(reason, result.Message ?? "The archive was refused.", result.Entry)
                {
                    StagingInUse = result.StagingInUse,
                };
            }

            if (process.ExitCode != 0 || result?.Extraction is null)
            {
                throw new ArchiveRejectedException(RejectReason.Unreadable, "The archive worker stopped before unpacking finished.");
            }

            if (result.Integrity != "Low")
            {
                log.Warn("archive", $"The archive checker finished at integrity level {result.Integrity ?? "unknown"}, so its result was not used.");
                throw new ArchiveRejectedException(RejectReason.Unreadable, NotRestricted);
            }

            return result.Extraction;
        }
        catch (JsonException)
        {
            throw new ArchiveRejectedException(RejectReason.Unreadable, "The archive worker returned an invalid result.");
        }
        finally
        {
            try
            {
                await StopAsync(() => process.HasExited, () => process.Kill(), process.WaitForExitAsync, stagingDirectory, log).ConfigureAwait(false);
            }
            finally
            {
                job?.Dispose(); // Ends the worker if it is somehow still running.
            }
        }
    }

    internal static async Task StopAsync(Func<bool> hasExited, Action kill, Func<CancellationToken, Task> waitForExit,
        string stagingDirectory, IAppLog log)
    {
        try
        {
            if (!hasExited())
            {
                kill();
            }
        }
        catch (InvalidOperationException) when (hasExited())
        {
        }
        catch (Win32Exception)
        {
            // The worker may be exiting already. Give Windows a short grace period to confirm its exit.
        }

        // This deadline is independent of the extraction token, which may already be cancelled.
        using var deadline = new CancellationTokenSource(StopTimeout);
        try
        {
            await waitForExit(deadline.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            if (hasExited())
            {
                // The process exited as the wait expired; staging can be cleaned up.
                return;
            }

            var message = $"The archive checker did not stop within 10 seconds. It may still be using the temporary folder {stagingDirectory}.";
            log.Warn("archive", message);
            throw new ArchiveRejectedException(RejectReason.TimedOut, message) { StagingInUse = true };
        }
    }

    // In the worker, after its staging lock and lease and before the archive is read: from here on it can write only into
    // its staging folder. If Windows refuses, nothing is unpacked.
    private static void Restrict()
    {
        try
        {
            WorkerSandbox.LowerProcessIntegrity();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            throw new ArchiveRejectedException(RejectReason.Unreadable, NotRestricted);
        }
    }

    public static int Run()
    {
        Result result;
        try
        {
            using var input = Console.OpenStandardInput();
            var request = JsonSerializer.Deserialize<ArchiveExtractionRequest>(input) ?? throw new IOException("The archive request is missing.");
            var paths = StoragePaths.Create(request.StateRoot, request.LibraryRoot);
            var stager = new ArchiveStager(paths, new NoOpScanner("Scanning runs in the parent process."), request.Limits)
            {
                BeforeDecoding = _ => Restrict(),
            };
            var extraction = stager.Extract(request, CancellationToken.None);
            result = new Result(extraction) { Integrity = WorkerSandbox.CurrentIntegrityLevel() };
        }
        catch (ArchiveRejectedException ex)
        {
            result = new Result(null, ex.Reason, ex.Message, ex.Entry, ex.StagingInUse);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or JsonException)
        {
            result = new Result(null, RejectReason.Unreadable, "The archive worker could not read or unpack the file.");
        }

        using var output = Console.OpenStandardOutput();
        JsonSerializer.Serialize(output, result);
        output.Flush();
        return result.Extraction is null ? 1 : 0;
    }
}
