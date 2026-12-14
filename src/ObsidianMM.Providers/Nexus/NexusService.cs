using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Storage;
using ObsidianMM.Providers.Downloads;

namespace ObsidianMM.Providers.Nexus;

/// <summary>A finished Nexus download, imported into the immutable library and ready to be checked.</summary>
public sealed record NexusDownloadResult(long JobId, StoredArchive Archive, string LibraryPath, string FileName, string ModName, NxmLink Link)
{
    /// <summary>True when Nexus Mods confirmed by MD5 that the downloaded bytes are this mod file (S04, RISK-005).</summary>
    public bool VerifiedByNexus { get; init; }
}

/// <summary>Nexus Mods integration as the UI sees it. See <see cref="NexusService"/>.</summary>
public interface INexus
{
    bool IsConnected { get; }

    string? AccountSummary { get; }

    NexusRateLimit? RateLimit { get; }

    Task<NexusUser> ConnectAsync(string apiKey, CancellationToken cancellationToken);

    Task<NexusUser> RecheckAsync(CancellationToken cancellationToken);

    void Disconnect();

    /// <summary>
    /// Downloads into the library. With <paramref name="jobId"/> the caller (the download queue) owns the job's state;
    /// without it a job is created and its final state recorded here.
    /// </summary>
    Task<NexusDownloadResult> DownloadAsync(NxmLink link, long? jobId, IProgress<long>? progress, CancellationToken cancellationToken);
}

/// <summary>
/// Nexus Mods integration (Phase 12). Opt-in: nothing contacts Nexus until the user connects with their own personal API
/// key, which is kept only in the DPAPI-protected secret store. Downloads start only from a user action (a "Mod Manager
/// Download" link or a pasted link), go to a private temporary file, are resumable, and are then imported into the
/// library. Installing still needs the normal check, preview and approval.
/// </summary>
public sealed class NexusService(
    NexusApiClient api,
    SafeDownloader downloader,
    ISecretStore secrets,
    IContentLibrary library,
    IDownloadJobStore jobs,
    StoragePaths paths,
    Func<string, bool> isSupportedGame,
    TimeProvider? time = null) : INexus
{
    public const string ApiKeySecret = "nexus.apikey";
    public const string AccountSecret = "nexus.account";
    public const string Provider = "nexus";

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public bool IsConnected => secrets.TryGet(ApiKeySecret, out _);

    public NexusRateLimit? RateLimit => api.LastRateLimit;

    /// <summary>Name and premium state from the last successful check. Not secret, but kept with the key.</summary>
    public string? AccountSummary => secrets.TryGet(AccountSecret, out var summary) ? summary : null;

    /// <summary>Checks the key with Nexus Mods, then stores it. A rejected key is never stored.</summary>
    public async Task<NexusUser> ConnectAsync(string apiKey, CancellationToken cancellationToken)
    {
        apiKey = (apiKey ?? string.Empty).Trim();
        if (apiKey.Length is < 16 or > 1024 || apiKey.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            throw new ArgumentException("That does not look like a Nexus Mods API key. Copy it from your Nexus Mods account settings (API Keys).");
        }

        var user = await api.ValidateAsync(apiKey, cancellationToken).ConfigureAwait(false);
        secrets.Set(ApiKeySecret, apiKey);
        secrets.Set(AccountSecret, Summary(user));
        return user;
    }

    /// <summary>Checks the stored key again. A rejected (revoked) key is removed.</summary>
    public async Task<NexusUser> RecheckAsync(CancellationToken cancellationToken)
    {
        var key = RequireKey();
        try
        {
            var user = await api.ValidateAsync(key, cancellationToken).ConfigureAwait(false);
            secrets.Set(AccountSecret, Summary(user));
            return user;
        }
        catch (NexusAuthException)
        {
            Disconnect();
            throw;
        }
    }

    /// <summary>Forgets the key and cached data on this PC. (Revoke the key itself on the Nexus Mods website.)</summary>
    public void Disconnect()
    {
        secrets.Remove(ApiKeySecret);
        secrets.Remove(AccountSecret);
        api.ClearCache();
    }

    /// <summary>The mod's files page on Nexus Mods, for downloading manually in the browser.</summary>
    public static Uri BrowserFallback(string gameDomain, long modId) =>
        new(string.Create(CultureInfo.InvariantCulture, $"https://www.nexusmods.com/{Uri.EscapeDataString(gameDomain)}/mods/{modId}?tab=files"));

    /// <summary>
    /// Downloads the file a "Mod Manager Download" link points to and imports it into the library.
    /// A partial file from an earlier attempt of the same file is resumed.
    /// </summary>
    /// <summary>Identity of a Nexus file in the download queue: the same file is never queued twice.</summary>
    public static string TargetKey(NxmLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return string.Create(CultureInfo.InvariantCulture, $"nexus:{link.GameDomain}:{link.ModId}:{link.FileId}");
    }

    /// <summary>Where the partial download of a Nexus file is kept between attempts.</summary>
    public string PartialPath(NxmLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return Path.Combine(paths.LibraryTempDirectory, "downloads",
            string.Create(CultureInfo.InvariantCulture, $"nexus-{link.GameDomain}-{link.ModId}-{link.FileId}.part"));
    }

    public async Task<NexusDownloadResult> DownloadAsync(NxmLink link, long? jobId, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(link);
        if (!isSupportedGame(link.GameDomain))
        {
            throw new NotSupportedException($"ObsidianMM does not support \"{link.GameDomain}\" yet, so this link was not opened.");
        }

        if (link.IsExpired(_time.GetUtcNow()))
        {
            throw new DownloadLinkExpiredException("This download link has expired. Click \"Mod Manager Download\" on Nexus Mods again.");
        }

        var key = RequireKey();
        var mod = await api.GetModAsync(key, link.GameDomain, link.ModId, cancellationToken).ConfigureAwait(false);
        var files = await api.GetFilesAsync(key, link.GameDomain, link.ModId, cancellationToken).ConfigureAwait(false);
        var file = files.FirstOrDefault(f => f.FileId == link.FileId)
            ?? throw new NexusApiException("This file is not listed on the mod's page. It may have been removed.");
        var fileName = SafeFileName(file.FileName, link);

        var ownsJob = jobId is null;
        var id = jobId ?? jobs.Create(Provider, link.Redacted, fileName, file.SizeBytes, TargetKey(link)).Id;
        var partial = PartialPath(link);
        long done = File.Exists(partial) ? new FileInfo(partial).Length : 0;
        try
        {
            var links = await api.GetDownloadLinksAsync(key, link.GameDomain, link.ModId, link.FileId, link.Key, link.Expires, cancellationToken)
                .ConfigureAwait(false);
            if (links.Count == 0)
            {
                throw new NexusApiException("Nexus Mods did not return a download location for this file.");
            }

            jobs.Update(id, DownloadState.Running, done, fileName: fileName, bytesTotal: file.SizeBytes, versionLabel: file.Version);
            var tracker = new Progress<long>(bytes =>
            {
                done = bytes;
                progress?.Report(bytes);
            });

            Exception? last = null;
            var finished = false;
            foreach (var cdn in links.Where(l => downloader.IsAllowed(l.Uri)).Take(3))
            {
                try
                {
                    done = await downloader.DownloadAsync(cdn.Uri, partial, file.SizeBytes, tracker, cancellationToken).ConfigureAwait(false);
                    finished = true;
                    break;
                }
                catch (DownloadException ex) when (ex is not DownloadLinkExpiredException)
                {
                    last = ex; // Try the next mirror; the partial file is resumed.
                }
            }

            if (!finished)
            {
                throw last ?? new DownloadException("None of the download locations is an allowed Nexus Mods address.");
            }

            var (verified, note) = await VerifyAsync(key, link, partial, cancellationToken).ConfigureAwait(false);

            // Import under the real file name so the library keeps the right extension.
            var named = Path.Combine(paths.LibraryTempDirectory, "downloads", string.Create(CultureInfo.InvariantCulture, $"nexus-{id}"), fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(named)!);
            File.Move(partial, named, overwrite: true);
            StoredArchive stored;
            try
            {
                stored = library.Import(named, cancellationToken);
            }
            finally
            {
                File.Delete(named);
                Directory.Delete(Path.GetDirectoryName(named)!);
            }

            jobs.Update(id, DownloadState.Completed, done, stored.Sha256, error: note);
            var libraryPath = Path.Combine(paths.LibraryRoot, stored.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            return new NexusDownloadResult(id, stored, libraryPath, fileName, mod.Name, link) { VerifiedByNexus = verified };
        }
        catch (OperationCanceledException) when (ownsJob)
        {
            jobs.Update(id, DownloadState.Cancelled, done, error: "Cancelled. Start it again to resume.");
            throw;
        }
        catch (DownloadVerificationException ex) when (ownsJob)
        {
            jobs.Update(id, DownloadState.Failed, 0, error: ex.Message); // Retrying the same bytes cannot help.
            throw;
        }
        catch (Exception ex) when (ownsJob && ex is NexusApiException or DownloadException or IOException or UnauthorizedAccessException)
        {
            jobs.Update(id, DownloadState.Waiting, done, error: ex.Message);
            throw;
        }
    }

    /// <summary>
    /// Asks Nexus Mods which file has the downloaded bytes' MD5 (S04, RISK-005). Its file lists carry no hash, so this
    /// reverse lookup is the only provider check there is. If Nexus answers and does not list this mod file, the bytes are
    /// not what was uploaded: the download is deleted. If Nexus cannot be asked, the file is kept, checked by size only,
    /// and the job says so. MD5 is what Nexus records; ObsidianMM's own SHA-256 is kept for the library as before.
    /// </summary>
    [SuppressMessage("Security", "CA5351:Do Not Use Broken Cryptographic Algorithms", Justification = "Nexus Mods identifies files by MD5; it is used only to compare with Nexus's record.")]
    private async Task<(bool Verified, string? Note)> VerifyAsync(string key, NxmLink link, string partial, CancellationToken cancellationToken)
    {
        string md5;
        await using (var stream = new FileStream(partial, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
        {
            md5 = Convert.ToHexStringLower(await MD5.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        }

        IReadOnlyList<NexusMd5Match> matches;
        try
        {
            matches = await api.FindFilesByMd5Async(key, link.GameDomain, md5, cancellationToken).ConfigureAwait(false);
        }
        catch (NexusApiException ex)
        {
            return (false, "Downloaded, but not verified by Nexus Mods: it could not be asked to confirm the file (" + ex.Message + "). The size was checked.");
        }

        if (!matches.Any(m => m.ModId == link.ModId && m.FileId == link.FileId))
        {
            SafeDownloader.Discard(partial);
            throw new DownloadVerificationException(
                "The downloaded file is not the one Nexus Mods has on record for this mod file (its MD5 does not match), so it was deleted and not added to the library. Start the download again; if it happens again, report it to Nexus Mods.");
        }

        return (true, null);
    }

    private string RequireKey() =>
        secrets.TryGet(ApiKeySecret, out var key) ? key : throw new NexusAuthException("Connect your Nexus Mods account first.");

    private static string Summary(NexusUser user) =>
        user.Name + (user.IsPremium ? " (Premium)" : user.IsSupporter ? " (Supporter)" : string.Empty);

    /// <summary>A plain file name: no folders, no characters Windows rejects, never empty, never a device name.</summary>
    public static string SafeFileName(string? name, NxmLink link)
    {
        var candidate = Path.GetFileName((name ?? string.Empty).Replace('\\', '/').Split('/').Last());
        candidate = new string(candidate.Where(c => !char.IsControl(c) && !Path.GetInvalidFileNameChars().Contains(c) && c is not ':' and not '*' and not '?' and not '"' and not '<' and not '>' and not '|').ToArray());

        // BUG-046: trim after removing characters, so no trailing dot or space is left for Windows to drop silently.
        candidate = candidate.Trim().TrimEnd('.', ' ');

        // BUG-046: the same rules as archive entries. Windows reads the part before the first dot, so CON.tar.gz and
        // CONIN$.zip are devices; ArchivePathRules knows every device name.
        if (candidate.Length is 0 or > 150 || ArchivePathRules.Normalize(candidate, out _) is null)
        {
            var ext = Path.GetExtension(candidate);
            candidate = string.Create(CultureInfo.InvariantCulture, $"nexus-{link.ModId}-{link.FileId}{(ext.Length is > 0 and <= 8 ? ext : ".bin")}");
        }

        return candidate;
    }
}
