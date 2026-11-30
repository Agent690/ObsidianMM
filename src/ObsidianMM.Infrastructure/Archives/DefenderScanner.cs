using System.Diagnostics;
using ObsidianMM.Core.Archives;

namespace ObsidianMM.Infrastructure.Archives;

/// <summary>
/// Scans a file or folder with Microsoft Defender Antivirus (<c>MpCmdRun.exe -Scan -ScanType 3 -File &lt;path&gt; -DisableRemediation</c>).
/// Only exit code 0 counts as "no threats detected"; Defender also uses exit code 2 for failures, so anything else is
/// reported as a threat (when Defender's output says so) or as a failed scan. Never adds exclusions or changes settings.
/// </summary>
public sealed class DefenderScanner : IMalwareScanner
{
    private readonly Func<string?> _locate;
    private readonly TimeSpan _timeout;

    public DefenderScanner(TimeSpan? timeout = null, Func<string?>? locator = null)
    {
        _timeout = timeout ?? TimeSpan.FromMinutes(10);
        _locate = locator ?? LocateMpCmdRun;
    }

    public string Name => "Microsoft Defender";

    public async Task<ScanReport> ScanAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException("Scan path must be absolute.", nameof(path));
        }

        var tool = _locate();
        if (tool is null)
        {
            return new ScanReport(ScanVerdict.Unavailable, Name, "Microsoft Defender's command-line scanner was not found.", DateTimeOffset.UtcNow);
        }

        var psi = new ProcessStartInfo(tool)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in new[] { "-Scan", "-ScanType", "3", "-File", path, "-DisableRemediation" })
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi };
        try
        {
            if (!process.Start())
            {
                return Failed("Defender could not be started.");
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return new ScanReport(ScanVerdict.Unavailable, Name, $"Defender could not be started ({ex.Message}).", DateTimeOffset.UtcNow);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);

        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            var output = await stdout.ConfigureAwait(false) + "\n" + await stderr.ConfigureAwait(false);
            return Interpret(process.ExitCode, output);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            return Failed($"The scan did not finish within {_timeout.TotalMinutes:0} minutes.");
        }
    }

    /// <summary>Maps Defender's exit code and output to a verdict. Exit 2 is ambiguous, so only explicit output means "threat".</summary>
    internal static ScanReport Interpret(int exitCode, string output)
    {
        var text = output ?? string.Empty;
        if (exitCode == 0)
        {
            return new ScanReport(ScanVerdict.NoThreatsDetected, "Microsoft Defender", "No threats detected. This does not prove the files are safe.", DateTimeOffset.UtcNow);
        }

        var saysThreat = text.Contains("threat", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("no threats", StringComparison.OrdinalIgnoreCase)
            && (text.Contains("found", StringComparison.OrdinalIgnoreCase) || text.Contains("detected", StringComparison.OrdinalIgnoreCase));

        return saysThreat
            ? new ScanReport(ScanVerdict.ThreatDetected, "Microsoft Defender", "Defender reported a threat.", DateTimeOffset.UtcNow)
            : Failed($"Defender did not complete the scan (exit code {exitCode}). Another antivirus may be active.");
    }

    private static ScanReport Failed(string detail) => new(ScanVerdict.Failed, "Microsoft Defender", detail, DateTimeOffset.UtcNow);

    /// <summary>Prefers the newest Defender platform build, then the in-box copy. Returns null when Defender is absent.</summary>
    internal static string? LocateMpCmdRun()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var platform = Path.Combine(programData, "Microsoft", "Windows Defender", "Platform");
        try
        {
            if (Directory.Exists(platform))
            {
                var newest = new DirectoryInfo(platform).EnumerateDirectories()
                    .Where(d => !d.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    .Select(d => (Dir: d, Version: Version.TryParse(d.Name.Split('-')[0], out var v) ? v : null))
                    .Where(x => x.Version is not null && File.Exists(Path.Combine(x.Dir.FullName, "MpCmdRun.exe")))
                    .OrderByDescending(x => x.Version)
                    .Select(x => Path.Combine(x.Dir.FullName, "MpCmdRun.exe"))
                    .FirstOrDefault();
                if (newest is not null)
                {
                    return newest;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Fall through to the in-box location.
        }

        var inbox = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender", "MpCmdRun.exe");
        return File.Exists(inbox) ? inbox : null;
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Already gone.
        }
    }
}

/// <summary>Used where scanning must not run (CI self-check, tests). Always reports "not checked".</summary>
public sealed class NoOpScanner(string reason = "Scanning is turned off for this run.") : IMalwareScanner
{
    public string Name => "none";

    public Task<ScanReport> ScanAsync(string path, CancellationToken cancellationToken) =>
        Task.FromResult(ScanReport.NotChecked(reason));
}
