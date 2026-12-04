using ObsidianMM.Core.Games;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Providers.GitHub;

/// <summary>One stable release of a framework on its official GitHub repository, with the framework's own asset.</summary>
/// <param name="Sha256">The SHA-256 GitHub publishes for the asset (lower-case hex), or null if it publishes none.</param>
public sealed record FrameworkRelease(string Tag, string Title, DateTimeOffset Published, string AssetName, long Size, Uri DownloadUri, string? Sha256)
{
    /// <summary>Only files with a published checksum are downloaded.</summary>
    public bool CanDownload => Sha256 is not null;
}

/// <summary>The release list could not be read.</summary>
public sealed class FrameworkReleaseException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Lists and downloads framework releases. Downloading never installs anything.</summary>
public interface IFrameworkReleases
{
    Task<IReadOnlyList<FrameworkRelease>> ListAsync(FrameworkProfile framework, CancellationToken cancellationToken);

    /// <summary>Downloads the asset and checks it against GitHub's SHA-256. Returns the verified file's path.</summary>
    Task<string> DownloadAsync(FrameworkProfile framework, FrameworkRelease release, IProgress<long>? progress, CancellationToken cancellationToken);
}

/// <summary>Placeholder until the implementation (tests first).</summary>
public sealed class GitHubFrameworkReleases(HttpMessageInvoker http, StoragePaths paths, long maxBytes) : IFrameworkReleases
{
    public Task<IReadOnlyList<FrameworkRelease>> ListAsync(FrameworkProfile framework, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<FrameworkRelease>>(http is null || paths is null || maxBytes < 0 ? [] : []);

    public Task<string> DownloadAsync(FrameworkProfile framework, FrameworkRelease release, IProgress<long>? progress, CancellationToken cancellationToken) =>
        Task.FromResult(string.Empty);
}
