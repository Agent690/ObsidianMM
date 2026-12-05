using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ObsidianMM.Providers.Downloads;

public class DownloadException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Nexus Mods did not confirm that the downloaded bytes are the requested file. The download was deleted (S04).</summary>
public sealed class DownloadVerificationException(string message) : DownloadException(message);

/// <summary>The signed link is no longer valid (expired or already used).</summary>
public sealed class DownloadLinkExpiredException(string message) : DownloadException(message);

/// <summary>What was recorded about a partial download, so a resume only continues the same file.</summary>
public sealed record PartialInfo(long? ExpectedSize, string? ETag, DateTimeOffset? LastModified, string? Resource = null);

/// <summary>
/// Downloads one file over HTTPS from an allowlisted host into a partial file, resuming with a validated Range request
/// (If-Range with the recorded ETag or Last-Modified) when a partial file from the same download exists. Redirects are followed manually (at most 3) and only to allowlisted HTTPS hosts. No
/// credentials or API keys are ever sent. Sizes are enforced while streaming, not just from headers.
/// </summary>
public sealed class SafeDownloader(HttpMessageInvoker http, IReadOnlyList<string> allowedHosts, long maxBytes, TimeSpan? readTimeout = null)
{
    /// <summary>How long a download may go without receiving any data before it stops (S04).</summary>
    public static readonly TimeSpan DefaultReadTimeout = TimeSpan.FromSeconds(60);

    public TimeSpan ReadTimeout { get; } = readTimeout ?? DefaultReadTimeout;

    public const int MaxRedirects = 3;

    /// <summary>Exact host names used by supported Nexus Mods download endpoints.</summary>
    public static IReadOnlyList<string> NexusHosts { get; } = ["cf-files.nexus-cdn.com", "supporter-files.nexus-cdn.com", "files.nexusmods.com"];

    public bool IsAllowed(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) || !uri.IsDefaultPort)
        {
            return false;
        }

        var host = uri.IdnHost.TrimEnd('.').ToLowerInvariant();
        return allowedHosts.Contains(host, StringComparer.Ordinal);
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
        var recorded = ReadInfo(partialPath);
        var validator = StrongETag(recorded?.ETag);
        if (existing > 0 && (recorded?.Resource is null || (validator is null && recorded.LastModified is null)
            || recorded.ExpectedSize is not long size || size > maxBytes || existing >= size
            || (expectedSize is long requestedSize && requestedSize != size)))
        {
            Discard(partialPath);
            existing = 0;
        }

        var current = uri;
        for (var hop = 0; ; hop++)
        {
            if (!IsAllowed(current))
            {
                throw new DownloadException("The download address is not an allowed HTTPS address for this download, so it was not contacted.");
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("ObsidianMM", "1"));
            var resource = ResourceIdentity(current);
            var ranged = existing > 0 && recorded?.Resource == resource;
            if (ranged)
            {
                request.Headers.Range = new RangeHeaderValue(existing, null);
                if (validator is not null)
                {
                    request.Headers.IfRange = new RangeConditionHeaderValue(validator);
                }
                else if (recorded?.LastModified is { } modified)
                {
                    request.Headers.IfRange = new RangeConditionHeaderValue(modified);
                }
            }

            HttpResponseMessage response;
            try
            {
                // An HttpClient would otherwise read the whole body into memory before returning (S04): stream it, so the
                // size limit applies as bytes arrive and a partial file is written for resuming.
                response = http is HttpClient client
                    ? await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false)
                    : await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException ex)
            {
                throw new DownloadException("The download could not connect: " + ex.Message, ex);
            }
            catch (OperationCanceledException ex) when (!HttpCancellation.IsUserCancel(ex, cancellationToken))
            {
                // BUG-030: the server sent no response within HttpClient's time-out.
                throw new DownloadException("The download server didn't respond in time. Check your connection and try again.", ex);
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
                    case HttpStatusCode.RequestedRangeNotSatisfiable when ranged:
                        Discard(partialPath);
                        existing = 0;
                        continue;
                    case HttpStatusCode.RequestedRangeNotSatisfiable:
                        Discard(partialPath);
                        throw new DownloadException("The partial download did not match the server's file and was discarded. Try again.");
                }

                if (!response.IsSuccessStatusCode)
                {
                    throw new DownloadException(string.Create(CultureInfo.InvariantCulture,
                        $"The download server returned an error ({status})."));
                }

                var append = response.StatusCode == HttpStatusCode.PartialContent;
                var range = response.Content.Headers.ContentRange;
                var responseValidatorMatches = validator is not null
                    ? validator.Equals(response.Headers.ETag)
                    : recorded?.LastModified is { } modified && modified == response.Content.Headers.LastModified;
                if (append && (!ranged || !responseValidatorMatches || range is null || !string.Equals(range.Unit, "bytes", StringComparison.OrdinalIgnoreCase)
                    || range.From != existing || range.Length != recorded?.ExpectedSize || range.To != range.Length - 1
                    || (response.Content.Headers.ContentLength is long bodySize && bodySize != range.Length - existing)))
                {
                    if (!ranged)
                    {
                        throw new DownloadException("The server returned a partial file without a range request.");
                    }

                    Discard(partialPath);
                    existing = 0;
                    continue;
                }

                if (!append)
                {
                    Discard(partialPath);
                    existing = 0;
                }

                var expectedTotal = expectedSize ?? (append ? range!.Length : response.Content.Headers.ContentLength);
                if (expectedTotal > maxBytes)
                {
                    throw new DownloadException("This file is larger than the download size limit.");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(partialPath))!);
                var total = existing;
                await using (var output = new FileStream(partialPath, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
                {
                    if (!append)
                    {
                        WriteInfo(partialPath, new PartialInfo(expectedTotal, response.Headers.ETag?.ToString(), response.Content.Headers.LastModified, resource));
                    }

                    var buffer = new byte[81920];
                    using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    while (true)
                    {
                        // A stall is judged per read, not by a total time limit, so a large file on a slow line still finishes.
                        idle.CancelAfter(ReadTimeout);
                        int read;
                        try
                        {
                            read = await input.ReadAsync(buffer, idle.Token).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                        {
                            await output.FlushAsync(CancellationToken.None).ConfigureAwait(false);
                            throw new DownloadException(string.Create(CultureInfo.InvariantCulture,
                                $"The download stalled: no data arrived for {ReadTimeout.TotalSeconds:0} seconds. The partial download is kept and can resume if the server confirms its identity."));
                        }

                        if (read == 0)
                        {
                            break;
                        }

                        total += read;
                        if (total > maxBytes || (expectedTotal is { } limit && total > limit))
                        {
                            await output.DisposeAsync().ConfigureAwait(false);
                            Discard(partialPath);
                            throw new DownloadException("The server sent more data than expected. The download was discarded.");
                        }

                        await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                        progress?.Report(total);
                    }

                    await output.FlushAsync(cancellationToken).ConfigureAwait(false);
                }

                if (expectedTotal is { } finalSize && total != finalSize)
                {
                    throw new DownloadException("The download ended early. Retry to continue if the server confirms its identity.");
                }

                File.Delete(InfoPath(partialPath));
                return total;
            }
        }
    }

    /// <summary>Deletes a partial file and its record.</summary>
    public static void Discard(string partialPath)
    {
        if (Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(partialPath))))
        {
            File.Delete(partialPath);
            File.Delete(InfoPath(partialPath));
        }
    }

    public static PartialInfo? ReadInfo(string partialPath)
    {
        try
        {
            var path = InfoPath(partialPath);
            return File.Exists(path) && new FileInfo(path).Length < 4096
                ? JsonSerializer.Deserialize<PartialInfo>(File.ReadAllText(path))
                : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string ResourceIdentity(Uri uri) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(uri.GetLeftPart(UriPartial.Path))));

    private static EntityTagHeaderValue? StrongETag(string? value) =>
        EntityTagHeaderValue.TryParse(value, out var tag) && !tag.IsWeak && tag != EntityTagHeaderValue.Any ? tag : null;

    private static void WriteInfo(string partialPath, PartialInfo info) =>
        File.WriteAllText(InfoPath(partialPath), JsonSerializer.Serialize(info));

    private static string InfoPath(string partialPath) => partialPath + ".json";
}
