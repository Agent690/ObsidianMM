using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ObsidianMM.Providers.Nexus;

public sealed record NexusUser(long UserId, string Name, bool IsPremium, bool IsSupporter);

public sealed record NexusModInfo(long ModId, string GameDomain, string Name, string? Version, string? Author, bool Available, bool ContainsAdultContent);

public sealed record NexusFileInfo(long FileId, string Name, string FileName, string? Version, string? Category, long? SizeBytes)
{
    public DateTimeOffset? UploadedUtc { get; init; }
}

/// <summary>"This file was replaced by that one", as listed by the mod author on Nexus Mods.</summary>
public sealed record NexusFileUpdate(long OldFileId, long NewFileId);

/// <summary>A mod file Nexus Mods has on record for an MD5 hash (<c>md5_search</c>).</summary>
public sealed record NexusMd5Match(long ModId, long FileId, long? SizeBytes);

public sealed record NexusFileList(IReadOnlyList<NexusFileInfo> Files, IReadOnlyList<NexusFileUpdate> Updates);

public sealed record NexusDownloadLink(string Name, string ShortName, Uri Uri);

/// <summary>Rate-limit state from the last response (Nexus: 20,000 requests per day, then 500 per hour).</summary>
public sealed record NexusRateLimit(int? DailyRemaining, DateTimeOffset? DailyReset, int? HourlyRemaining, DateTimeOffset? HourlyReset)
{
    public bool IsExhausted(DateTimeOffset now) =>
        DailyRemaining <= 0 && HourlyRemaining <= 0 && HourlyReset is { } reset && now < reset;
}

public class NexusApiException(string message, HttpStatusCode? status = null, Exception? inner = null) : Exception(message, inner)
{
    public HttpStatusCode? Status { get; } = status;
}

/// <summary>The API key was rejected: invalid, revoked, or the account is restricted.</summary>
public sealed class NexusAuthException(string message) : NexusApiException(message, HttpStatusCode.Unauthorized);

public sealed class NexusRateLimitedException(string message, DateTimeOffset? retryAfter) : NexusApiException(message, HttpStatusCode.TooManyRequests)
{
    public DateTimeOffset? RetryAfter { get; } = retryAfter;
}

/// <summary>
/// Nexus Mods public API v1 client (https://api.nexusmods.com/v1). Only these fixed endpoints are called; responses are
/// size-limited and parsed defensively. Redirects are never followed, so the API key cannot leak to another host.
/// Every request identifies ObsidianMM with Application-Name and Application-Version as the API Acceptable Use Policy
/// requires. Mod and file metadata is cached briefly; download links are never cached.
/// </summary>
public sealed class NexusApiClient(HttpMessageInvoker http, string applicationVersion, TimeProvider? time = null)
{
    public const string ApplicationName = "ObsidianMM";
    public const int MaxResponseBytes = 4 * 1024 * 1024;
    public static readonly Uri BaseUri = new("https://api.nexusmods.com/v1/");
    public static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(10);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Dictionary<string, CacheEntry> _cache = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    public NexusRateLimit? LastRateLimit { get; private set; }

    public async Task<NexusUser> ValidateAsync(string apiKey, CancellationToken cancellationToken)
    {
        using var doc = await GetAsync(apiKey, "users/validate.json", cache: false, cancellationToken).ConfigureAwait(false);
        var root = doc.RootElement;
        return new NexusUser(Long(root, "user_id") ?? 0, Text(root, "name") ?? "Nexus Mods user", Bool(root, "is_premium"), Bool(root, "is_supporter"));
    }

    public async Task<NexusModInfo> GetModAsync(string apiKey, string game, long modId, CancellationToken cancellationToken)
    {
        using var doc = await GetAsync(apiKey, GamePath(game, string.Create(CultureInfo.InvariantCulture, $"mods/{modId}.json")), cache: true, cancellationToken).ConfigureAwait(false);
        var root = doc.RootElement;
        return new NexusModInfo(modId, game, Text(root, "name") ?? string.Create(CultureInfo.InvariantCulture, $"Mod {modId}"), Text(root, "version"), Text(root, "author"),
            Bool(root, "available", fallback: true), Bool(root, "contains_adult_content"));
    }

    public async Task<IReadOnlyList<NexusFileInfo>> GetFilesAsync(string apiKey, string game, long modId, CancellationToken cancellationToken) =>
        (await GetFileListAsync(apiKey, game, modId, cancellationToken).ConfigureAwait(false)).Files;

    /// <summary>The mod's files and the author's "replaced by" chain (file_updates).</summary>
    public async Task<NexusFileList> GetFileListAsync(string apiKey, string game, long modId, CancellationToken cancellationToken)
    {
        using var doc = await GetAsync(apiKey, GamePath(game, string.Create(CultureInfo.InvariantCulture, $"mods/{modId}/files.json")), cache: true, cancellationToken).ConfigureAwait(false);
        var list = new List<NexusFileInfo>();
        var updates = new List<NexusFileUpdate>();
        if (doc.RootElement.ValueKind == JsonValueKind.Object
            && doc.RootElement.TryGetProperty("files", out var files) && files.ValueKind == JsonValueKind.Array)
        {
            foreach (var f in files.EnumerateArray().Take(2000))
            {
                if (Long(f, "file_id") is not { } id)
                {
                    continue;
                }

                var size = Long(f, "size_in_bytes") ?? (Long(f, "size_kb") is { } kb ? kb * 1024 : null);
                list.Add(new NexusFileInfo(id, Text(f, "name") ?? string.Create(CultureInfo.InvariantCulture, $"File {id}"), Text(f, "file_name") ?? string.Empty,
                    Text(f, "version"), Text(f, "category_name"), size)
                {
                    UploadedUtc = Long(f, "uploaded_timestamp") is { } ts and > 0 and < 32503680000 ? DateTimeOffset.FromUnixTimeSeconds(ts) : null,
                });
            }

            if (doc.RootElement.TryGetProperty("file_updates", out var chain) && chain.ValueKind == JsonValueKind.Array)
            {
                foreach (var u in chain.EnumerateArray().Take(5000))
                {
                    if (Long(u, "old_file_id") is { } oldId && Long(u, "new_file_id") is { } newId && oldId != newId)
                    {
                        updates.Add(new NexusFileUpdate(oldId, newId));
                    }
                }
            }
        }

        return new NexusFileList(list, updates);
    }

    /// <summary>
    /// The mod files Nexus Mods has on record with this MD5 (v1 <c>md5_search</c>; the file lists carry no hash). Empty when
    /// Nexus has none. Several matches are possible (the same file uploaded twice), so callers check mod and file id.
    /// Never cached.
    /// </summary>
    public async Task<IReadOnlyList<NexusMd5Match>> FindFilesByMd5Async(string apiKey, string game, string md5, CancellationToken cancellationToken)
    {
        if (md5 is not { Length: 32 } || !md5.All(char.IsAsciiHexDigitLower))
        {
            throw new ArgumentException("Expected a lowercase hexadecimal MD5.", nameof(md5));
        }

        JsonDocument doc;
        try
        {
            doc = await GetAsync(apiKey, GamePath(game, $"mods/md5_search/{md5}.json"), cache: false, cancellationToken).ConfigureAwait(false);
        }
        catch (NexusApiException ex) when (ex.Status == HttpStatusCode.NotFound)
        {
            return []; // Nexus Mods answers 404 when no file has this hash.
        }

        using (doc)
        {
            var matches = new List<NexusMd5Match>();
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var result in doc.RootElement.EnumerateArray().Take(100))
                {
                    if (result.ValueKind == JsonValueKind.Object
                        && result.TryGetProperty("mod", out var mod) && mod.ValueKind == JsonValueKind.Object && Long(mod, "mod_id") is { } modId
                        && result.TryGetProperty("file_details", out var file) && file.ValueKind == JsonValueKind.Object && Long(file, "file_id") is { } fileId)
                    {
                        matches.Add(new NexusMd5Match(modId, fileId, Long(file, "size_in_bytes")));
                    }
                }
            }

            return matches;
        }
    }

    /// <summary>
    /// Download links for one file. Non-premium accounts need the key and expiry from a "Mod Manager Download" (nxm) link;
    /// premium accounts may omit them. Never cached: links are short-lived and personal.
    /// </summary>
    public async Task<IReadOnlyList<NexusDownloadLink>> GetDownloadLinksAsync(
        string apiKey, string game, long modId, long fileId, string? key, long? expires, CancellationToken cancellationToken)
    {
        var path = GamePath(game, string.Create(CultureInfo.InvariantCulture, $"mods/{modId}/files/{fileId}/download_link.json"));
        if (key is not null && expires is not null)
        {
            path += string.Create(CultureInfo.InvariantCulture, $"?key={Uri.EscapeDataString(key)}&expires={expires}");
        }

        using var doc = await GetAsync(apiKey, path, cache: false, cancellationToken).ConfigureAwait(false);
        var links = new List<NexusDownloadLink>();
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var l in doc.RootElement.EnumerateArray().Take(50))
            {
                if (Text(l, "URI") is { } uri && Uri.TryCreate(uri, UriKind.Absolute, out var parsed))
                {
                    links.Add(new NexusDownloadLink(Text(l, "name") ?? "CDN", Text(l, "short_name") ?? string.Empty, parsed));
                }
            }
        }

        return links;
    }

    public void ClearCache()
    {
        lock (_gate)
        {
            _cache.Clear();
        }
    }

    // ───────────────────────────── Transport ─────────────────────────────

    private static string GamePath(string game, string rest)
    {
        if (string.IsNullOrEmpty(game) || game.Length > 64 || !game.All(char.IsAsciiLetterOrDigit))
        {
            throw new ArgumentException("Invalid Nexus game domain.", nameof(game));
        }

        return $"games/{game.ToLowerInvariant()}/{rest}";
    }

    private async Task<JsonDocument> GetAsync(string apiKey, string relative, bool cache, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        var now = _time.GetUtcNow();
        CacheEntry? cached = null;
        if (cache)
        {
            lock (_gate)
            {
                if (_cache.TryGetValue(relative, out cached) && cached.Expires > now)
                {
                    return JsonDocument.Parse(cached.Body);
                }
            }
        }

        if (LastRateLimit?.IsExhausted(now) == true)
        {
            throw new NexusRateLimitedException(
                "The Nexus Mods request limit for this hour and day is used up. Try again after " + Describe(LastRateLimit.HourlyReset) + ".",
                LastRateLimit.HourlyReset);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(BaseUri, relative));
        request.Headers.TryAddWithoutValidation("apikey", apiKey);
        request.Headers.TryAddWithoutValidation("Application-Name", ApplicationName);
        request.Headers.TryAddWithoutValidation("Application-Version", applicationVersion);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue(ApplicationName, applicationVersion));
        if (cached?.ETag is { } etag)
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new NexusApiException("Could not reach Nexus Mods: " + ex.Message, null, ex);
        }
        catch (OperationCanceledException ex) when (!HttpCancellation.IsUserCancel(ex, cancellationToken))
        {
            // BUG-030: HttpClient's time-out arrives as a cancellation nobody asked for.
            throw new NexusApiException("Nexus Mods didn't respond in time. Nothing was changed. Check your connection and try again.", null, ex);
        }

        using (response)
        {
            LastRateLimit = ReadRateLimit(response.Headers) ?? LastRateLimit;
            var status = response.StatusCode;

            if (status == HttpStatusCode.NotModified && cached is not null)
            {
                lock (_gate)
                {
                    _cache[relative] = cached with { Expires = now + CacheLifetime };
                }

                return JsonDocument.Parse(cached.Body);
            }

            if ((int)status is >= 300 and < 400)
            {
                throw new NexusApiException("Nexus Mods answered with an unexpected redirect. Nothing was sent elsewhere.", status);
            }

            var body = await ReadLimitedAsync(response.Content, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw Error(status, body, response);
            }

            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 32 });
            }
            catch (JsonException ex)
            {
                throw new NexusApiException("Nexus Mods returned data ObsidianMM could not read.", status, ex);
            }

            if (cache)
            {
                lock (_gate)
                {
                    _cache[relative] = new CacheEntry(body, response.Headers.ETag?.ToString(), now + CacheLifetime);
                }
            }

            return doc;
        }
    }

    private NexusApiException Error(HttpStatusCode status, byte[] body, HttpResponseMessage response)
    {
        var message = ServerMessage(body);
        return status switch
        {
            HttpStatusCode.Unauthorized => new NexusAuthException("Nexus Mods did not accept the API key. It may have been revoked. Connect again with a new key."),
            HttpStatusCode.TooManyRequests => new NexusRateLimitedException(
                "Nexus Mods request limit reached. Try again after " + Describe(RetryAfter(response) ?? LastRateLimit?.HourlyReset) + ".",
                RetryAfter(response) ?? LastRateLimit?.HourlyReset),
            HttpStatusCode.Forbidden => new NexusApiException(
                "Nexus Mods refused this request" + (message is null ? "." : ": " + message)
                + " Non-premium accounts must start downloads with the \"Mod Manager Download\" button on the website.", status),
            HttpStatusCode.Gone => new NexusApiException("This download link has expired. Click \"Mod Manager Download\" on the website again.", status),
            HttpStatusCode.NotFound => new NexusApiException("Nexus Mods could not find this mod or file. It may have been removed or hidden.", status),
            >= HttpStatusCode.InternalServerError => new NexusApiException("Nexus Mods is having problems right now. Try again later.", status),
            _ => new NexusApiException(string.Create(CultureInfo.InvariantCulture, $"Nexus Mods returned an error ({(int)status})."), status),
        };
    }

    private DateTimeOffset? RetryAfter(HttpResponseMessage response) => response.Headers.RetryAfter switch
    {
        { Date: { } date } => date,
        { Delta: { } delta } => _time.GetUtcNow() + delta,
        _ => null,
    };

    private static string? ServerMessage(byte[] body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object && Text(doc.RootElement, "message") is { } message)
            {
                // Remote text is data: shortened and stripped of control characters before display.
                var clean = new string(message.Where(c => !char.IsControl(c)).Take(200).ToArray());
                return clean.Length == 0 ? null : clean;
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static async Task<byte[]> ReadLimitedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > MaxResponseBytes)
        {
            throw new NexusApiException("Nexus Mods sent an unexpectedly large response.");
        }

        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
            {
                throw new NexusApiException("Nexus Mods sent an unexpectedly large response.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    internal static NexusRateLimit? ReadRateLimit(HttpResponseHeaders headers)
    {
        int? Int(string name) => headers.TryGetValues(name, out var v) && int.TryParse(v.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : null;
        DateTimeOffset? Date(string name) => headers.TryGetValues(name, out var v) ? ParseResetTime(v.FirstOrDefault()) : null;

        var daily = Int("x-rl-daily-remaining");
        var hourly = Int("x-rl-hourly-remaining");
        return daily is null && hourly is null
            ? null
            : new NexusRateLimit(daily, Date("x-rl-daily-reset"), hourly, Date("x-rl-hourly-reset"));
    }

    /// <summary>Reset times look like "2019-02-03 00:00:00 +0000"; the offset may lack a colon.</summary>
    internal static DateTimeOffset? ParseResetTime(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 64)
        {
            return null;
        }

        value = value.Trim();
        if (value.Length > 5 && (value[^5] is '+' or '-') && value[^4..].All(char.IsAsciiDigit))
        {
            value = value[..^2] + ":" + value[^2..];
        }

        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed) ? parsed : null;
    }

    private static string Describe(DateTimeOffset? when) =>
        when is { } w ? w.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) : "a while";

    private static string? Text(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? (v.GetString() is { Length: <= 1024 } s ? s : null)
            : null;

    private static long? Long(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var l) ? l : null;

    private static bool Bool(JsonElement e, string name, bool fallback = false)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var v))
        {
            return fallback;
        }

        return v.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => fallback,
        };
    }

    private sealed record CacheEntry(byte[] Body, string? ETag, DateTimeOffset Expires);
}
