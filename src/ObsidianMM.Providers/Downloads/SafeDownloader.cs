using System.Net;
using System.Net.Http.Headers;

namespace ObsidianMM.Providers.Downloads;

public class DownloadException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The signed link is no longer valid (expired or already used).</summary>
public sealed class DownloadLinkExpiredException(string message) : DownloadException(message);

/// <summary>
/// Downloads one file over HTTPS from an allowlisted host into a partial file, resuming with a Range request when a
/// partial file already exists. Redirects are followed manually (at most 3) and only to allowlisted HTTPS hosts. No
/// credentials or API keys are ever sent. Sizes are enforced while streaming, not just from headers.
/// </summary>
public sealed class SafeDownloader(HttpMessageInvoker http, IReadOnlyList<string> allowedHosts, long maxBytes)
{
    public const int MaxRedirects = 3;

    /// <summary>Hosts Nexus Mods serves downloads from (observed CDN domains). Subdomains are allowed.</summary>
    public static IReadOnlyList<string> NexusHosts { get; } = ["nexus-cdn.com", "nexusmods.com"];

    public bool IsAllowed(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) || !uri.IsDefaultPort)
        {
            return false;
        }

        var host = uri.IdnHost.TrimEnd('.').ToLowerInvariant();
        return allowedHosts.Any(h => host == h || host.EndsWith("." + h, StringComparison.Ordinal));
    }

    /// <summary>
    /// Downloads to <paramref name="partialPath"/>. Returns the final length. On a size problem the partial file is
    /// deleted; on network errors it is kept so the next attempt can resume.
    /// </summary>
    public async Task<long> DownloadAsync(Uri uri, string partialPath, long? expectedSize, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(uri);
        ArgumentException.ThrowIfNullOrWhiteSpace(partialPath);
        if (expectedSize > maxBytes)
        {
            throw new DownloadException("This file is larger than the download size limit.");
        }

        var existing = File.Exists(partialPath) ? new FileInfo(partialPath).Length : 0;
        if (expectedSize is { } size && existing > size)
        {
            File.Delete(partialPath);
            existing = 0;
        }

        if (expectedSize is { } complete && existing == complete && complete > 0)
        {
            return existing; // Already fully downloaded by an earlier attempt.
        }

        var current = uri;
        for (var hop = 0; ; hop++)
        {
            if (!IsAllowed(current))
            {
                throw new DownloadException("The download address is not an allowed HTTPS Nexus Mods address, so it was not contacted.");
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("ObsidianMM", "1"));
            if (existing > 0)
            {
                request.Headers.Range = new RangeHeaderValue(existing, null);
            }

            HttpResponseMessage response;
            try
            {
                response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException ex)
            {
                throw new DownloadException("The download could not connect: " + ex.Message, ex);
            }

            using (response)
            {
                var status = (int)response.StatusCode;
                if (status is >= 300 and < 400)
                {
                    if (hop >= MaxRedirects || response.Headers.Location is not { } location)
                    {
                        throw new DownloadException("The download was redirected too many times.");
                    }

                    current = location.IsAbsoluteUri ? location : new Uri(current, location);
                    continue;
                }

                switch (response.StatusCode)
                {
                    case HttpStatusCode.Forbidden or HttpStatusCode.Gone or HttpStatusCode.Unauthorized:
                        throw new DownloadLinkExpiredException("The download link has expired. Start the download again from Nexus Mods.");
                    case HttpStatusCode.RequestedRangeNotSatisfiable when expectedSize == existing:
                        return existing;
                    case HttpStatusCode.RequestedRangeNotSatisfiable:
                        File.Delete(partialPath);
                        throw new DownloadException("The partial download did not match the server's file and was discarded. Try again.");
                }

                if (!response.IsSuccessStatusCode)
                {
                    throw new DownloadException(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                        $"The download server returned an error ({status})."));
                }

                var append = response.StatusCode == HttpStatusCode.PartialContent && existing > 0
                    && response.Content.Headers.ContentRange?.From == existing;
                if (!append)
                {
                    existing = 0; // Server ignored the range: start over.
                }

                var expectedTotal = expectedSize
                    ?? (response.Content.Headers.ContentRange?.Length)
                    ?? (response.Content.Headers.ContentLength is { } length ? length + existing : null);
                if (expectedTotal > maxBytes)
                {
                    throw new DownloadException("This file is larger than the download size limit.");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(partialPath))!);
                var total = existing;
                await using (var output = new FileStream(partialPath, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                    {
                        total += read;
                        if (total > maxBytes || (expectedTotal is { } limit && total > limit))
                        {
                            await output.DisposeAsync().ConfigureAwait(false);
                            File.Delete(partialPath);
                            throw new DownloadException("The server sent more data than expected. The download was discarded.");
                        }

                        await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                        progress?.Report(total);
                    }

                    await output.FlushAsync(cancellationToken).ConfigureAwait(false);
                }

                if (expectedTotal is { } finalSize && total != finalSize)
                {
                    throw new DownloadException("The download ended early. It will resume from where it stopped next time.");
                }

                return total;
            }
        }
    }
}
