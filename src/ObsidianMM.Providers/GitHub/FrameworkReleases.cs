using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Storage;
using ObsidianMM.Providers.Downloads;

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

/// <summary>
/// Framework releases from the framework's official GitHub repository, as the game profile names it. Lists stable releases
/// only (no drafts or pre-releases) and, in each, only the asset that is the framework itself and that is served from that
/// repository's own release-download address. A file is downloaded only if GitHub publishes a SHA-256 for it, through
/// <see cref="SafeDownloader"/> (HTTPS, allowlisted hosts, size limit), and kept only if it matches. No account or token is
/// used. The file then goes through My Mods' archive check, preview and code consent like any other archive.
/// </summary>
public sealed partial class GitHubFrameworkReleases(HttpMessageInvoker http, StoragePaths paths, long maxBytes = GitHubFrameworkReleases.DefaultMaxBytes)
    : IFrameworkReleases
{
    /// <summary>Framework archives are a few megabytes; this leaves ample room and stops anything unreasonable.</summary>
    public const long DefaultMaxBytes = 512L * 1024 * 1024;

    /// <summary>Release downloads start at github.com and are redirected to GitHub's asset host.</summary>
    public static IReadOnlyList<string> DownloadHosts { get; } = ["github.com", "release-assets.githubusercontent.com", "objects.githubusercontent.com", "github-releases.githubusercontent.com"];

    private const int MaxListed = 10;
    private const long MaxListBytes = 4L * 1024 * 1024;

    public async Task<IReadOnlyList<FrameworkRelease>> ListAsync(FrameworkProfile framework, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(framework);
        if (framework.ReleaseRepository is not { } repository || framework.ReleaseAssetPattern is not { } pattern)
        {
            return [];
        }

        if (!RepositoryName().IsMatch(repository))
        {
            throw new FrameworkReleaseException("The framework's repository name is not valid, so GitHub was not contacted.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"https://api.github.com/repos/{repository}/releases?per_page=30"));
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("ObsidianMM", "1"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");

        var client = http as HttpClient;
        using var requestBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (client is not null)
        {
            requestBudget.CancelAfter(client.Timeout);
        }

        string body;
        try
        {
            using var response = client is not null
                ? await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, requestBudget.Token).ConfigureAwait(false)
                : await http.SendAsync(request, requestBudget.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new FrameworkReleaseException(string.Create(CultureInfo.InvariantCulture,
                    $"GitHub didn't answer the release list ({(int)response.StatusCode}). Try again later, or use the Official page."));
            }

            if (response.Content.Headers.ContentLength > MaxListBytes)
            {
                throw new FrameworkReleaseException("GitHub's release list is larger than expected, so it was not read.");
            }

            await response.Content.LoadIntoBufferAsync(MaxListBytes, requestBudget.Token).ConfigureAwait(false);
            body = await response.Content.ReadAsStringAsync(requestBudget.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (!HttpCancellation.IsUserCancel(ex, cancellationToken))
        {
            throw new FrameworkReleaseException("GitHub didn't respond in time. Nothing was downloaded or changed. Try again later or open the official framework page.", ex);
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw new FrameworkReleaseException("GitHub's release list is larger than expected, so it was not read.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new FrameworkReleaseException("GitHub could not be reached. Check your connection and try again.", ex);
        }

        try
        {
            return Parse(body, repository, AssetRegex(pattern));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or KeyNotFoundException)
        {
            throw new FrameworkReleaseException("GitHub's release list could not be read.", ex);
        }
    }

    public async Task<string> DownloadAsync(FrameworkProfile framework, FrameworkRelease release, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(framework);
        ArgumentNullException.ThrowIfNull(release);
        if (release.Sha256 is not { } expected)
        {
            throw new DownloadVerificationException(
                "GitHub publishes no SHA-256 for this file, so ObsidianMM won't download it. Use the Official page and Check a framework archive instead.");
        }

        if (framework.ReleaseRepository is not { } repository || framework.ReleaseAssetPattern is not { } pattern
            || !IsReleaseAddress(release.DownloadUri.AbsoluteUri, repository) || !AssetRegex(pattern).IsMatch(release.AssetName)
            || release.AssetName.IndexOfAny(['\\', '/', ':']) >= 0)
        {
            throw new DownloadVerificationException("This isn't the framework's official release file, so it was not downloaded.");
        }

        var folder = Path.Combine(paths.LibraryTempDirectory, "downloads", "github-" + framework.Id, SafeSegment(release.Tag));
        Directory.CreateDirectory(folder);
        var final = Path.Combine(folder, release.AssetName);
        var partial = final + ".partial";

        await new SafeDownloader(http, DownloadHosts, maxBytes).DownloadAsync(release.DownloadUri, partial, release.Size, progress, cancellationToken).ConfigureAwait(false);

        string actual;
        var stream = File.OpenRead(partial);
        await using (stream.ConfigureAwait(false))
        {
            actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        }

        if (!string.Equals(actual, expected, StringComparison.Ordinal))
        {
            SafeDownloader.Discard(partial);
            throw new DownloadVerificationException(
                "The downloaded file doesn't match the SHA-256 that GitHub publishes for it, so it was deleted. Nothing was installed.");
        }

        File.Move(partial, final, overwrite: true);
        SafeDownloader.Discard(partial); // Removes the resume record that belonged to the partial file.
        return final;
    }

    private static List<FrameworkRelease> Parse(string body, string repository, Regex asset)
    {
        using var document = JsonDocument.Parse(body);
        var list = new List<FrameworkRelease>();
        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (Bool(release, "draft") || Bool(release, "prerelease") || !release.TryGetProperty("assets", out var assets))
            {
                continue;
            }

            var tag = release.GetProperty("tag_name").GetString() ?? string.Empty;
            foreach (var item in assets.EnumerateArray())
            {
                var name = item.GetProperty("name").GetString() ?? string.Empty;
                var url = item.GetProperty("browser_download_url").GetString() ?? string.Empty;
                var size = item.GetProperty("size").GetInt64();
                if (!asset.IsMatch(name) || size <= 0 || !IsReleaseAddress(url, repository) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
                {
                    continue;
                }

                list.Add(new FrameworkRelease(tag, release.TryGetProperty("name", out var title) && title.GetString() is { Length: > 0 } t ? t : tag,
                    release.TryGetProperty("published_at", out var published) && published.ValueKind == JsonValueKind.String ? published.GetDateTimeOffset() : DateTimeOffset.MinValue,
                    name, size, uri, Digest(item)));
                break;
            }

            if (list.Count == MaxListed)
            {
                break;
            }
        }

        return list;
    }

    // GitHub publishes asset checksums as "sha256:<64 hex>"; anything else counts as no checksum.
    private static string? Digest(JsonElement asset) =>
        asset.TryGetProperty("digest", out var digest) && digest.ValueKind == JsonValueKind.String
            && digest.GetString() is { } value && Sha256Digest().Match(value) is { Success: true } match
            ? Convert.ToHexStringLower(Convert.FromHexString(match.Groups[1].Value))
            : null;

    private static bool Bool(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static bool IsReleaseAddress(string url, string repository) =>
        url.StartsWith($"https://github.com/{repository}/releases/download/", StringComparison.OrdinalIgnoreCase);

    private static Regex AssetRegex(string pattern) =>
        new(pattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));

    private static string SafeSegment(string tag)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string(tag.Select(c => invalid.Contains(c) || c is '.' or ' ' ? '_' : c).ToArray());
        return clean.Length is > 0 and <= 64 ? clean : "release";
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9._-]{1,100}\z", RegexOptions.CultureInvariant)]
    private static partial Regex RepositoryName();

    [GeneratedRegex(@"^sha256:([0-9a-fA-F]{64})\z", RegexOptions.CultureInvariant)]
    private static partial Regex Sha256Digest();
}
