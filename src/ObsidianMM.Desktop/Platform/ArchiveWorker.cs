using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Storage;
using ObsidianMM.Infrastructure.Archives;

namespace ObsidianMM.Desktop.Platform;

/// <summary>Runs archive parsing in a process the app can stop even if a decoder never returns.</summary>
internal static class ArchiveWorker
{
    public const string Argument = "--archive-worker";

    private sealed record Result(ArchiveExtraction? Extraction, RejectReason? Reason = null, string? Message = null, string? Entry = null);

    public static async Task<ArchiveExtraction> ExtractAsync(ArchiveExtractionRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException("ObsidianMM's path is unavailable."))
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(Argument);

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
        try
        {
            await JsonSerializer.SerializeAsync(process.StandardInput.BaseStream, request, cancellationToken: cancellationToken).ConfigureAwait(false);
            await process.StandardInput.BaseStream.FlushAsync(cancellationToken).ConfigureAwait(false);
            process.StandardInput.Close();

            var result = await JsonSerializer.DeserializeAsync<Result>(process.StandardOutput.BaseStream, cancellationToken: cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            if (result?.Reason is { } reason)
            {
                throw new ArchiveRejectedException(reason, result.Message ?? "The archive was refused.", result.Entry);
            }

            if (process.ExitCode != 0 || result?.Extraction is null)
            {
                throw new ArchiveRejectedException(RejectReason.Unreadable, "The archive worker stopped before unpacking finished.");
            }

            return result.Extraction;
        }
        catch (JsonException)
        {
            throw new ArchiveRejectedException(RejectReason.Unreadable, "The archive worker returned an invalid result.");
        }
        finally
        {
            await StopAsync(() => process.HasExited, () => process.Kill(), process.WaitForExitAsync).ConfigureAwait(false);
        }
    }

    internal static async Task StopAsync(Func<bool> hasExited, Action kill, Func<CancellationToken, Task> waitForExit)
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
            // Windows refused to stop it (it may be exiting). Waiting below still keeps cleanup after its exit.
        }

        await waitForExit(CancellationToken.None).ConfigureAwait(false);
    }

    public static int Run()
    {
        Result result;
        try
        {
            using var input = Console.OpenStandardInput();
            var request = JsonSerializer.Deserialize<ArchiveExtractionRequest>(input) ?? throw new IOException("The archive request is missing.");
            var paths = StoragePaths.Create(request.StateRoot, request.LibraryRoot);
            var stager = new ArchiveStager(paths, new NoOpScanner("Scanning runs in the parent process."), request.Limits);
            result = new Result(stager.Extract(request, CancellationToken.None));
        }
        catch (ArchiveRejectedException ex)
        {
            result = new Result(null, ex.Reason, ex.Message, ex.Entry);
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
